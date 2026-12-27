using System;
using System.Threading.Tasks;
#if CPPWINRT_RENDERER
using PreviewDisplay = PdfNative.Rendering.PreviewDisplay;
#else
using PreviewDisplay = PdfNative.PreviewDisplay;
#endif
using Windows.ApplicationModel.Core;
using Windows.Data.Json;
using Windows.Foundation;
using Windows.UI.Core;
using Windows.UI;
using Windows.System;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private Size firstPageSize = new Size(600, 800);
        private bool userSized;
        private bool previewSizeInitialized;
        private bool applyingPreviewSize;
        private ulong applyingPreviewSizeToken;
        private Task<Size> pendingWorkAreaRead;
        private bool pageFitActive;
        private bool fitPageToViewport
        {
            get { return pageFitActive; }
            set
            {
                if (pageFitActive == value) return;
                pageFitActive = value;
                UpdateFitButton();
            }
        }

        private bool? thumbnailPreference;
        private DispatcherTimer hudIdleTimer;
        private Storyboard hudFade;
        private bool hudPointerOver;
        private bool hudFlyoutOpen;

        // Commit the native scroll extent once, then ease the paper from its
        // former screen position without changing the scrollbar layout again.
        private Storyboard fitTransition;
        private float? pendingFitZoom;
        private double previousFitScale;
        private Point previousFitOrigin;

        private void PrepareFitTransition(float target)
        {
            var zoom = DocumentScroller.ZoomFactor;
            previousFitOrigin = PageStack.TransformToVisual(DocumentScroller).TransformPoint(new Point());
            previousFitScale = zoom * FitTransform.ScaleX;
            CancelFitTransition();
            if (Math.Abs(target - zoom) >= .005 && new UISettings().AnimationsEnabled)
                pendingFitZoom = target;
        }

        private void CancelFitTransition()
        {
            pendingFitZoom = null;
            if (fitTransition != null) fitTransition.Stop();
            fitTransition = null;
        }

        private void StartFitTransition(object sender, ScrollViewerViewChangedEventArgs e)
        {
            if (!pendingFitZoom.HasValue || e.IsIntermediate) return;
            var zoom = DocumentScroller.ZoomFactor;
            var target = pendingFitZoom.Value;
            pendingFitZoom = null;
            if (Math.Abs(target - zoom) > .005) return;
            var origin = PageFrame.TransformToVisual(DocumentScroller).TransformPoint(new Point());
            var ratio = previousFitScale / zoom;
            var transition = new Storyboard { FillBehavior = FillBehavior.Stop };
            AddFitAnimation(transition, "ScaleX", ratio, 1);
            AddFitAnimation(transition, "ScaleY", ratio, 1);
            AddFitAnimation(transition, "TranslateX", (previousFitOrigin.X - origin.X) / zoom, 0);
            AddFitAnimation(transition, "TranslateY", (previousFitOrigin.Y - origin.Y) / zoom, 0);
            fitTransition = transition;
            transition.Completed += (s, args) => { if (fitTransition == transition) fitTransition = null; };
            transition.Begin();
        }

        private void AddFitAnimation(Storyboard transition, string property, double from, double to)
        {
            var animation = new DoubleAnimation
            {
                From = from, To = to, Duration = TimeSpan.FromMilliseconds(220),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(animation, FitTransform);
            Storyboard.SetTargetProperty(animation, property);
            transition.Children.Add(animation);
        }

        private void InitializeReaderChrome()
        {
            DocumentScroller.ViewChanged += StartFitTransition;
            DocumentScroller.DirectManipulationStarted += (s, e) => CancelFitTransition();
            DocumentScroller.AddHandler(PointerWheelChangedEvent,
                new PointerEventHandler((s, e) => CancelFitTransition()), true);
            Unloaded += (s, e) => CancelFitTransition();
            hudIdleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            hudIdleTimer.Tick += (s, e) =>
            {
                hudIdleTimer.Stop();
                if (hudPointerOver || hudFlyoutOpen || HasHudFocus()) return;
                HudBar.IsHitTestVisible = false;
                hudFade = new Storyboard();
                var fade = new DoubleAnimation { To = 0, Duration = new Duration(TimeSpan.FromMilliseconds(200)) };
                Storyboard.SetTarget(fade, HudBar);
                Storyboard.SetTargetProperty(fade, "Opacity");
                hudFade.Children.Add(fade);
                hudFade.Begin();
            };
            MainChrome.AddHandler(PointerMovedEvent, new PointerEventHandler((s, e) =>
            {
                var point = e.GetCurrentPoint(MainChrome);
                if (!point.IsInContact && point.Position.Y >= MainChrome.ActualHeight - 60 &&
                    Math.Abs(point.Position.X - MainChrome.ActualWidth / 2) <= HudBar.ActualWidth / 2 + 12)
                    RevealHud();
            }), true);
            MainChrome.AddHandler(TappedEvent, new TappedEventHandler((s, e) =>
            {
                if (e.PointerDeviceType == Windows.Devices.Input.PointerDeviceType.Touch &&
                    e.GetPosition(MainChrome).Y >= MainChrome.ActualHeight - 64) RevealHud();
            }), true);
            // A hovering pen switches the document before tip-down, so its first
            // stroke reaches InkPresenter instead of the text-selection overlay.
            DocumentScroller.AddHandler(PointerEnteredEvent, new PointerEventHandler(DocumentPenDetected), true);
            DocumentScroller.AddHandler(PointerMovedEvent, new PointerEventHandler(DocumentPenDetected), true);
            DocumentScroller.AddHandler(PointerPressedEvent, new PointerEventHandler(DocumentPenDetected), true);
            HudBar.PointerEntered += (s, e) => { hudPointerOver = true; RevealHud(); };
            HudBar.PointerExited += (s, e) => { hudPointerOver = false; RevealHud(); };
            HudBar.GotFocus += (s, e) => RevealHud();
            HudBar.LostFocus += (s, e) => RevealHud();
            ZoomInputFlyout.Opened += (s, e) => { hudFlyoutOpen = true; RevealHud(); };
            ZoomInputFlyout.Closed += (s, e) => { hudFlyoutOpen = false; RevealHud(); };
            Unloaded += (s, e) =>
            {
                hudIdleTimer.Stop();
                if (hudFade != null) hudFade.Stop();
                hudPointerOver = false;
                HudBar.IsHitTestVisible = false;
                HudBar.Opacity = 0;
            };
        }

        private bool HasHudFocus()
        {
            var focused = FocusManager.GetFocusedElement() as DependencyObject;
            if (!(focused is Control) || ((Control)focused).FocusState != FocusState.Keyboard) return false;
            while (focused != null)
            {
                if (focused == HudBar) return true;
                focused = VisualTreeHelper.GetParent(focused);
            }
            return false;
        }

        private void RevealHud()
        {
            if (hudFade != null) { hudFade.Stop(); hudFade = null; }
            HudBar.IsHitTestVisible = true;
            HudBar.Opacity = 1;
            hudIdleTimer.Stop();
            if (!App.IsXbox && HudBar.Visibility == Visibility.Visible) hudIdleTimer.Start();
        }

        private bool compactLayout;
        internal static bool UseCompactLayout(double width)
        {
            return (width > 0 && width < 500) ||
                (width < 820 && Windows.System.Profile.AnalyticsInfo.VersionInfo.DeviceFamily == "Windows.Mobile");
        }

        private void SetCompactLayout(bool compact)
        {
            if (compactLayout == compact) return;
            compactLayout = compact;
            ReaderToolbarDivider.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            TitleArea.Margin = compact ? new Thickness(0) : new Thickness(6, 0, 24, 0);
            TitleNavigation.Margin = compact ? new Thickness(0) : new Thickness(4, 0, 0, 0);
            TitleNavigation.HorizontalAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            foreach (var button in new Control[] { OpenButton, ThumbsToggle, SearchButton, AnnotationToolsButton,
                ReaderMoreButton, TopSelectButton, TopPenButton, TopHighlighterButton, InkSelectButton,
                TopEraserButton, TopUndoButton, InkMoreButton })
                button.Width = button.Height = compact ? 44 : 36;
            PageJumpButton.Height = compact ? 44 : 36;
            PenSettingsButton.Width = HighlighterSettingsButton.Width = compact ? 36 : 18;
            PenSettingsButton.Height = HighlighterSettingsButton.Height = compact ? 44 : 36;
            foreach (var button in new[] { FindPreviousButton, FindNextButton, CloseSearchButton })
                button.Width = button.Height = compact ? 44 : 32;
            SearchTextBox.Height = compact ? 44 : 32;
            SearchFields.Margin = compact ? new Thickness(7) : new Thickness(13);
            DocumentScroller.Margin = SearchFocusLayer.Margin = compact ? new Thickness(8) : new Thickness(16, 10, 16, 10);
            ClosePages.Width = ClosePages.Height = compact ? 40 : 36;
            PagesView.DisplayMode = compact ? SplitViewDisplayMode.Overlay : SplitViewDisplayMode.Inline;
            SetThumbsVisible(!compact && document != null && (thumbnailPreference ?? document.PageCount > 1));
            UpdateCompactActions(ReaderToolbar.ActualWidth);
            UpdateAnnotationToolbarLayout(ReaderToolbar.ActualWidth);
            ResizeFileTitle(TitleArea.ActualWidth);
        }

        internal bool DismissCompactPanel()
        {
            if (!compactLayout) return false;
            if (jumpOpen) PageNumberFlyout.Hide();
            else if (thumbsRequested) CloseThumbnails_Click(null, null);
            else if (AnnotationToolbar.Visibility == Visibility.Visible) AnnotationToolsButton_Click(null, null);
            else if (SearchPanel.Visibility == Visibility.Visible) ResetSearch();
            else return false;
            return true;
        }

        private void FocusXboxReader()
        {
            Control target = document != null && pageViews.Count > 0 ? (Control)DocumentScroller : OpenButton;
            target.Focus(FocusState.Keyboard);
        }

        private void ReaderToolbar_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateAnnotationToolbarLayout(e.NewSize.Width);
            UpdateCompactActions(e.NewSize.Width);
        }

        private void UpdateCompactActions(double width)
        {
            if (App.IsXbox || CompactSave == null || CompactShare == null) return;
            ConfigureCompactAction(SaveButton, CompactSave, compactLayout || width < 390);
            ConfigureCompactAction(ShareButton, CompactShare, compactLayout || width < 460);
        }

        private static void ConfigureCompactAction(Button button, MenuFlyoutItem item, bool compact)
        {
            button.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            item.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
            item.Text = Windows.UI.Xaml.Automation.AutomationProperties.GetName(button);
        }

        private void TitleText_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var width = e.NewSize.Width;
            PreviousButton.Visibility = NextButton.Visibility = !compactLayout && width >= 236 ? Visibility.Visible : Visibility.Collapsed;
            PageJumpButton.MaxWidth = Math.Max(56, width - 4);
            ResizeFileTitle(width);
        }

        private void TitleNavigation_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            ResizeFileTitle(((Grid)TitleNavigation.Parent).ActualWidth);
        }

        private void ResizeFileTitle(double width)
        {
            FileTitleRegion.MaxWidth = compactLayout && document != null ? 0 : Math.Max(0, width - (TitleNavigation.Visibility == Visibility.Visible ? TitleNavigation.ActualWidth + 4 : 0));
        }

        private void SearchPanel_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateAnnotationToolbarLayout(ReaderToolbar.ActualWidth);
        }

        private void UpdateAnnotationToolbarLayout(double width)
        {
            // Both tool/search cards overlay the unchanged document viewport.
            if (AnnotationToolbar == null || SearchPanel == null) return;
            var viewportWidth = DocumentScroller.ActualWidth > 0 ? DocumentScroller.ActualWidth : width;
            var wrap = viewportWidth < (compactLayout ? 460 : 370);
            InkControlsPanel.Orientation = wrap ? Orientation.Vertical : Orientation.Horizontal;
            AnnotationToolbar.Height = wrap ? (compactLayout ? 98 : 82) : (compactLayout ? 52 : 46);
            AnnotationToolbar.MaxWidth = Math.Max(1, viewportWidth - 24);
            var top = SearchPanel.Visibility == Visibility.Visible ? SearchPanel.ActualHeight + 24 : 12;
            AnnotationToolbar.Margin = new Thickness(12, top, 12, 0);
        }

        private void CloseThumbnails_Click(object sender, RoutedEventArgs e)
        {
            SetThumbsVisible(false);
            if (!compactLayout) thumbnailPreference = false;
            if (App.IsXbox) FocusXboxReader();
        }

        private void InitializePreviewWindow()
        {
            if (!App.IsXbox)
            {
                var appView = ApplicationView.GetForCurrentView();
                appView.SetPreferredMinSize(new Size(320, 320));
                RestoreSystemTitleBarColors();
            }
            DocumentScroller.DirectManipulationStarted += (s, e) =>
            {
                initialReadingViewPending = false;
                pendingLayoutAnchor = null;
                scrollActivity.BeginGesture();
            };
            DocumentScroller.DirectManipulationCompleted += (s, e) =>
            {
                scrollActivity.EndGesture();
                WakeRenderer();
            };
            DocumentScroller.AddHandler(PointerPressedEvent,
                new PointerEventHandler((s, e) => { initialReadingViewPending = false; pendingLayoutAnchor = null; }), true);
            DocumentScroller.AddHandler(PointerWheelChangedEvent, new PointerEventHandler((s, e) =>
            {
                initialReadingViewPending = false;
                pendingLayoutAnchor = null;
                scrollActivity.NoteWheel(DateTime.UtcNow);
                if ((e.KeyModifiers & VirtualKeyModifiers.Control) != 0) fitPageToViewport = false;
            }), true);

            Loaded += (s, e) => Window.Current.SizeChanged += ReaderWindowSizeChanged;
            Unloaded += (s, e) => Window.Current.SizeChanged -= ReaderWindowSizeChanged;
        }

        private void ReaderWindowSizeChanged(object sender, WindowSizeChangedEventArgs e)
        {
            if (PresentationWindowChanged()) return;
            if (previewSizeInitialized && !applyingPreviewSize) userSized = true;
            ScheduleRelayout();
        }

        private async Task ApplyPreviewWindowSizeAsync(ulong token, bool hasIntrinsicSize)
        {
            if (App.IsXbox || compactLayout || token != activeRenderToken || userSized || !documentTabActive || !TabAllowsWindowResize) return;
            // A manual resize while the work-area query is pending must win.
            previewSizeInitialized = true;
            try
            {
                var workArea = await ReadWorkAreaAsync();
                if (token != activeRenderToken || userSized || !documentTabActive || !TabAllowsWindowResize) return;
                var size = PreviewSizing.Calculate(hasIntrinsicSize ? firstPageSize.Width : 0,
                    hasIntrinsicSize ? firstPageSize.Height : 0, thumbsRequested, workArea.Width, workArea.Height);
                applyingPreviewSizeToken = token;
                applyingPreviewSize = true;
                try
                {
                    var appView = ApplicationView.GetForCurrentView();
                    // Respect system-managed layouts (snap, tablet, full screen); the
                    // OS may reject a resize. Page fit still uses the actual viewport.
                    appView.TryResizeView(new Size(Math.Max(500, size.Width), Math.Max(320, size.Height)));
                    // Size events are delivered asynchronously after TryResizeView.
                    await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => { });
                    await Task.Delay(150);
                }
                finally
                {
                    // An older file's delayed continuation cannot clear a newer
                    // request's suppression of automatic resize events.
                    if (applyingPreviewSizeToken == token) applyingPreviewSize = false;
                }
            }
            catch (Exception) { /* Window sizing failure must not reject a readable PDF. */ }
        }

        private async Task<Size> ReadWorkAreaAsync()
        {
            var nativeArea = PreviewDisplay.TryGetWorkArea(ApplicationView.GetForCurrentView());
            if (nativeArea.Width > 0 && nativeArea.Height > 0) return nativeArea;
            // Share only an in-flight query. Each later query reads the current
            // monitor again, including when monitors have the same resolution.
            if (pendingWorkAreaRead == null || pendingWorkAreaRead.IsCompleted)
                pendingWorkAreaRead = ProbeLegacyWorkAreaAsync();
            return await pendingWorkAreaRead;
        }

        private async Task<Size> ProbeLegacyWorkAreaAsync()
        {
            // EdgeHTML supplies taskbar-excluding logical dimensions on 14393,
            // where ApplicationView.GetDisplayRegions is not available.
            var host = (Grid)Content;
            var probe = new WebView(WebViewExecutionMode.SeparateThread)
                { Width = 1, Height = 1, Opacity = 0, IsHitTestVisible = false };
            var ready = new TaskCompletionSource<bool>();
            TypedEventHandler<WebView, WebViewNavigationCompletedEventArgs> navigationCompleted =
                (s, e) => ready.TrySetResult(e.IsSuccess);
            probe.NavigationCompleted += navigationCompleted;
            host.Children.Add(probe);
            try
            {
                probe.NavigateToString("<html><head><script>function workArea(){return JSON.stringify({w:screen.availWidth,h:screen.availHeight});}</script></head><body></body></html>");
                if (await Task.WhenAny(ready.Task, Task.Delay(2000)) == ready.Task && await ready.Task)
                {
                    var result = JsonObject.Parse(await probe.InvokeScriptAsync("workArea", new string[0]));
                    var width = result.GetNamedNumber("w"); var height = result.GetNamedNumber("h");
                    if (width > 0 && height > 0) return new Size(width, height);
                }
            }
            catch (Exception) { }
            finally
            {
                probe.NavigationCompleted -= navigationCompleted;
                try { probe.NavigateToString("<html></html>"); }
                catch (Exception) { }
                finally { host.Children.Remove(probe); }
            }
            // If screen probing is unavailable, stay inside the current view.
            var bounds = Window.Current.Bounds;
            return new Size(bounds.Width + PreviewSizing.ScreenMargin * 2, bounds.Height + PreviewSizing.ScreenMargin * 2);
        }

        private float FitZoom(PageView view, bool updateLimits = true)
        {
            var width = DocumentScroller.ViewportWidth;
            var height = DocumentScroller.ViewportHeight;
            if (width < 1) width = Math.Max(1, DocumentScroller.ActualWidth);
            if (height < 1) height = Math.Max(1, DocumentScroller.ActualHeight);
            var zoom = (float)Math.Max(0.01, Math.Min(1, Math.Min(width / (view.LayoutWidth + 2 * PageBorderThickness),
                height / (view.LayoutHeight + 2 * PageBorderThickness))));
            if (updateLimits)
            {
                DocumentScroller.MinZoomFactor = Math.Min(0.25f, zoom);
            }
            return zoom;
        }

        private void AnnotationToolsButton_Click(object sender, RoutedEventArgs e)
        {
            bool opening = AnnotationToolbar.Visibility != Visibility.Visible;
            SetAnnotationToolbarOpen(opening);
            if (!opening) SetInkTool(InkTool.None);
        }

        private InkTool lastPenTool = InkTool.Pen;
        private void DocumentPenDetected(object sender, PointerRoutedEventArgs e)
        {
            if (e.Pointer.PointerDeviceType == Windows.Devices.Input.PointerDeviceType.Pen) ActivatePenInput();
        }
        private void ActivatePenInput()
        {
            if (App.IsXbox || document == null || savingPdf) return;
            if (currentInkTool == InkTool.None) SetInkTool(lastPenTool);
            if (AnnotationToolbar.Visibility != Visibility.Visible) SetAnnotationToolbarOpen(true);
        }
        private void SetAnnotationToolbarOpen(bool opening)
        {
            if (opening && compactLayout && thumbsRequested) CloseThumbnails_Click(null, null);
            AnnotationToolbar.Visibility = opening ? Visibility.Visible : Visibility.Collapsed;
            UpdateAnnotationToolbarLayout(ReaderToolbar.ActualWidth);
            AnnotationToolsButton.IsChecked = opening;
            ToolTipService.SetToolTip(AnnotationToolsButton, opening ? L.Get("CollapseAnnotations") : L.Get("ExpandAnnotations"));
        }
    }
}
