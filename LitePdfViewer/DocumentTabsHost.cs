using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.ApplicationModel.Core;
using Windows.UI;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;

namespace LitePdfViewer
{
    internal sealed partial class DocumentTabsHost : Grid
    {
        private sealed class DocumentTab
        {
            public MainPage Reader;
            public StorageFile File;
            public string LeaseKey;
            public Border Header;
            public TextBlock Label;
            public Button Close;
            public bool Hover;
        }

        private readonly DocumentWindowRegistry documents;
        private readonly List<DocumentTab> tabs = new List<DocumentTab>();
        private readonly SemaphoreSlim sessionChanges = new SemaphoreSlim(1, 1);
        private readonly ContentControl readerArea = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        private readonly StackPanel strip = new StackPanel { Orientation = Orientation.Horizontal };
        private readonly TextBlock narrowTitle = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis,
            FontSize = 13, Margin = new Thickness(12, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        private readonly Grid caption = new Grid();
        private readonly Border dragRegion = new Border { Background = new SolidColorBrush(Colors.Transparent) };
        private readonly ScrollViewer rail;
        private readonly Button add;
        private sealed class ClosedTab
        {
            public StorageFile File;
            public MainPage.ReadingPosition Position;
        }

        private readonly List<ClosedTab> closed = new List<ClosedTab>();
        private readonly CoreApplicationViewTitleBar title = App.IsXbox ? null : CoreApplication.GetCurrentView().TitleBar;
        private DocumentTab activeTab;
        private bool presenting;
        internal bool CanPresent { get { return !windowClosed && sessionChanges.CurrentCount > 0; } }

        private bool windowClosed;

        internal DocumentTabsHost(DocumentWindowRegistry documents)
        {
            this.documents = documents;
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rail = new ScrollViewer
            {
                Content = strip,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                ZoomMode = ZoomMode.Disabled,
                Margin = new Thickness(6, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left
            };
            AutomationProperties.SetName(rail, L.Get("DocumentTabs"));
            if (title != null) title.ExtendViewIntoTitleBar = true;
            caption.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            caption.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            caption.Children.Add(dragRegion);
            caption.Children.Add(narrowTitle);
            caption.Children.Add(rail);
            add = IconButton("\uE710", L.Get("NewDocumentTab"));
            add.Click += async (sender, e) => await ActiveReader.PickTabAsync();
            Grid.SetColumn(add, 1);
            caption.Children.Add(add);
            Children.Add(caption);
            rail.SizeChanged += (sender, args) => EnsureSelectedVisible();
            strip.SizeChanged += (sender, args) => EnsureSelectedVisible();
            rail.PointerWheelChanged += (sender, e) =>
            {
                if (rail.ScrollableWidth <= 0) return;
                var delta = e.GetCurrentPoint(rail).Properties.MouseWheelDelta;
                rail.ChangeView(Math.Max(0, Math.Min(rail.ScrollableWidth, rail.HorizontalOffset - delta)), null, null, true);
                e.Handled = true;
            };
            if (title != null) title.LayoutMetricsChanged += (sender, args) => LayoutCaption();
            SizeChanged += (s, e) => LayoutCaption();
            AddHandler(KeyDownEvent, new KeyEventHandler(TabKey), true);
            if (!App.IsXbox)
            {
                AllowDrop = true;
                DragOver += OnDragOver;
                Drop += OnDrop;
            }

            Grid.SetRow(readerArea, 1);
            Children.Add(readerArea);
            SelectTab(AddTab(new DocumentTab()));
            Loaded += (sender, e) =>
            {
                LayoutCaption();
                Windows.UI.Core.SystemNavigationManager.GetForCurrentView().BackRequested += ReaderBackRequested;
            };
            Unloaded += (sender, e) => Windows.UI.Core.SystemNavigationManager.GetForCurrentView().BackRequested -= ReaderBackRequested;
        }

        private void ReaderBackRequested(object sender, Windows.UI.Core.BackRequestedEventArgs e)
        {
            if (e.Handled || ActiveReader == null) return;
            if (App.IsXbox) e.Handled = ActiveReader.XboxBack();
            else if (!presenting) e.Handled = ActiveReader.DismissCompactPanel();
        }

        internal MainPage ActiveReader { get { return activeTab?.Reader; } }
        internal event EventHandler ActiveReaderChanged;

        internal Task OpenAsync(StorageFile file) { return OpenAsync(file, null); }

        private async Task OpenAsync(StorageFile file, MainPage.ReadingPosition position)
        {
            await sessionChanges.WaitAsync();
            try
            {
                if (windowClosed) return;
                ActiveReader.EndTabPresentation();
                var key = MainPage.DocumentWindowKey(file);
                var destination = tabs.Find(tab => StringComparer.OrdinalIgnoreCase.Equals(tab.LeaseKey, key) ||
                    (tab.File != null && tab.File.IsEqual(file)));
                if (destination != null && destination.Reader.TabHasDocument)
                {
                    SelectTab(destination);
                    return;
                }

                destination = destination ?? (activeTab.File == null ? activeTab : new DocumentTab());
                if (!documents.TryOpen(key, destination))
                {
                    await ActiveReader.ReportWindowProblemAsync(L.Get("DocumentAlreadyOpen"));
                    return;
                }
                destination.LeaseKey = key;
                try
                {
                    destination.File = file;
                    if (destination.Reader == null) AddTab(destination);
                    UpdateHeader(destination);
                    SelectTab(destination);
                    await destination.Reader.LoadTabDocumentAsync(file);
                    if (destination.Reader.TabHasDocument)
                    {
                        closed.RemoveAll(entry => entry.File.IsEqual(file));
                        if (position != null) await destination.Reader.RestorePositionAsync(position);
                    }
                }
                catch (Exception ex)
                {
                    await ActiveReader.ReportWindowProblemAsync(ex.Message);
                }
                finally
                {
                    if (destination.Reader == null || !destination.Reader.TabHasDocument) ReleaseLease(destination);
                }
            }
            finally { sessionChanges.Release(); }
        }

        internal void RecoverRenderSurfaces()
        {
            foreach (var tab in tabs) tab.Reader.RecoverRenderSurfaces();
        }

        internal async Task<bool> CloseWindowAsync(bool keepHost)
        {
            await sessionChanges.WaitAsync();
            try
            {
                if (windowClosed) return true;
                // Check every draft first. A failed draft keeps all reader sessions owned.
                foreach (var tab in tabs)
                    if (!await tab.Reader.PrepareTabForWindowCloseAsync()) return false;
                foreach (var tab in tabs)
                {
                    await tab.Reader.ReleaseDocumentTabAsync();
                    ReleaseLease(tab);
                }
                readerArea.Content = null;
                closed.Clear();
                strip.Children.Clear();
                tabs.Clear();
                activeTab = null;
                windowClosed = !keepHost;
                if (keepHost) SelectTab(AddTab(new DocumentTab()));
                return true;
            }
            finally { sessionChanges.Release(); }
        }

        internal void ReleaseWindowLeases()
        {
            foreach (var tab in tabs) ReleaseLease(tab);
        }

        private void ReleaseLease(DocumentTab tab)
        {
            documents.Close(tab.LeaseKey, tab);
            tab.LeaseKey = null;
        }

        internal async Task FlushDraftsAsync()
        {
            var snapshot = tabs.ToArray();
            foreach (var tab in snapshot)
            {
                tab.Reader.ReleaseRetiredRenderSurfaces();
                await tab.Reader.FlushDraftAsync();
            }
        }

        private DocumentTab AddTab(DocumentTab tab)
        {
            tab.Reader = new MainPage { TabHost = this, TabAllowsWindowResize = tabs.Count == 0 };
            tab.Reader.TabDirtyChanged += (sender, args) => UpdateHeader(tab);
            tab.Label = new TextBlock { FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tab.Close = IconButton("\uE711", L.Get("CloseDocumentTab"));
            tab.Close.Click += async (s, e) => await CloseAsync(tab);
            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (App.IsXbox)
            {
                tab.Label.FontSize = 16;
                var select = new Button { Content = tab.Label, HorizontalAlignment = HorizontalAlignment.Stretch,
                    Background = new SolidColorBrush(Colors.Transparent), Padding = new Thickness(0),
                    Height = 44, MinWidth = 0, UseSystemFocusVisuals = true };
                select.Click += (s, e) => { if (CanPresent && tabs.Contains(tab)) SelectTab(tab); };
                tab.Close.Width = tab.Close.Height = 44;
                body.Children.Add(select);
            }
            else body.Children.Add(tab.Label);
            Grid.SetColumn(tab.Close, 1);
            body.Children.Add(tab.Close);
            tab.Header = new Border { Child = body, Height = App.IsXbox ? 44 : 32, CornerRadius = new CornerRadius(7,7,0,0),
                Margin = new Thickness(0, 0, 3, 0), VerticalAlignment = VerticalAlignment.Bottom };
            tab.Header.PointerEntered += (s, e) => { tab.Hover = true; PaintTab(tab); };
            tab.Header.PointerExited += (s, e) => { tab.Hover = false; PaintTab(tab); };
            tab.Header.Tapped += (s, e) =>
            {
                if (!e.Handled && CanPresent && tabs.Contains(tab) && e.GetPosition(tab.Header).X < tab.Header.ActualWidth - tab.Close.ActualWidth)
                    SelectTab(tab);
            };
            tab.Header.AddHandler(PointerPressedEvent, new PointerEventHandler(async (s, e) =>
            {
                if (!e.GetCurrentPoint(tab.Header).Properties.IsMiddleButtonPressed) return;
                e.Handled = true;
                await CloseAsync(tab);
            }), true);
            if (!App.IsXbox)
            {
                EnableDrag(tab.Header, tab);
                EnableDrag(tab.Reader.FileDragHandle, tab);
                tab.Header.RightTapped += (s, e) =>
                {
                    var menu = new MenuFlyout();
                    var move = new MenuFlyoutItem { Text = L.Get("MoveDocumentTab") };
                    move.Click += async (sender, args) => await MoveAsync(tab, null);
                    menu.Items.Add(move);
                    menu.ShowAt(tab.Header);
                    e.Handled = true;
                };
            }
            tabs.Add(tab);
            strip.Children.Add(tab.Header);
            UpdateHeader(tab);
            return tab;
        }

        private void UpdateHeader(DocumentTab tab)
        {
            var title = tab.File == null ? L.Get("EmptyDocumentTab") : tab.File.Name;
            tab.Label.Text = tab.Reader.TabHasUnsavedChanges ? "• " + title : title;
            if (tab == activeTab) narrowTitle.Text = tab.Label.Text;
            ToolTipService.SetToolTip(tab.Header, title);
        }

        private void SelectTab(DocumentTab tab)
        {
            if (activeTab == tab)
            {
                if (App.IsXbox) tab.Reader.ResumeDocumentTab();
                else ApplicationView.GetForCurrentView().Title = tab.File == null ? string.Empty : tab.File.Name;
                return;
            }
            if (activeTab != null)
            {
                activeTab.Reader.SuspendDocumentTab();
                readerArea.Content = null;
            }
            activeTab = tab;

            readerArea.Content = tab.Reader;
            LayoutCaption();
            tab.Reader.ResumeDocumentTab();
            ActiveReaderChanged?.Invoke(this, EventArgs.Empty);
            if (!App.IsXbox) ApplicationView.GetForCurrentView().Title = tab.File == null ? string.Empty : tab.File.Name;
        }

        private async Task CloseAsync(DocumentTab tab)
        {
            await sessionChanges.WaitAsync();
            try
            {
                var index = tabs.IndexOf(tab);
                if (index < 0 || (tabs.Count == 1 && tab.File == null)) return;
                if (tab.Reader.TabHasUnsavedChanges) SelectTab(tab);
                var position = tab.Reader.TabHasDocument ? tab.Reader.CapturePosition() : null;
                if (!await tab.Reader.CloseDocumentTabAsync()) return;

                if (activeTab == tab)
                {
                    readerArea.Content = null;
                    activeTab = null;
                }
                if (tab.File != null && position != null)
                {
                    closed.Add(new ClosedTab { File = tab.File, Position = position });
                    if (closed.Count > 16) closed.RemoveAt(0);
                }
                ReleaseLease(tab);
                tabs.RemoveAt(index);
                strip.Children.Remove(tab.Header);
                if (activeTab == null)
                    SelectTab(tabs.Count == 0 ? AddTab(new DocumentTab()) : tabs[Math.Min(index, tabs.Count - 1)]);
                else LayoutCaption();
            }
            finally { sessionChanges.Release(); }
        }
    }
}
