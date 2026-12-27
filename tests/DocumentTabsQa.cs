using System;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media.Imaging;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        internal async void RunTabsQa()
        {
            var folder = ApplicationData.Current.LocalFolder;
            string report;
            try
            {
                await Task.Delay(500);
                await TabHost.CheckTabsAsync(folder);
                report = "Single and multi-tab chrome, switch, close, reopen, tear-off and merge PASS";
            }
            catch (Exception ex) { report = "FAIL " + ex; }
            await FileIO.WriteTextAsync(await folder.CreateFileAsync("report.txt", CreationCollisionOption.ReplaceExisting), report);
            Application.Current.Exit();
        }

        internal async Task CheckJumpAsync(StorageFolder folder)
        {
            ShowPageJump(false);
            await Task.Delay(450);
            if (!jumpOpen || PageNumberInput.SelectionLength != 1 || JumpKeypad.Visibility != Visibility.Collapsed)
                throw new Exception("Initial keyboard focus/selection");
            await TabHost.CaptureAsync(folder, "keyboard.png", JumpPanel);
            PageNumberInput.Text = "4";
            await Task.Delay(100);
            ApplyPageNumber();
            if (pageIndex != 0 || PageNumberError.Visibility != Visibility.Visible) throw new Exception("Invalid entry");
            ToggleJumpKeypad(null, null);
            await Task.Delay(350);
            if (JumpKeypad.Children.Count != 12 || !PageNumberInput.IsReadOnly) throw new Exception("Touch layout");
            EnterJumpDigit(2);
            EnterJumpDigit(1);
            EnterJumpDigit(-2);
            if (PageNumberInput.Text != "2") throw new Exception("Keypad edits: " + PageNumberInput.Text);
            EnterJumpDigit(-1);
            EnterJumpDigit(2);
            await Task.Delay(250);
            await TabHost.CaptureAsync(folder, "touch.png", JumpPanel);
            ApplyPageNumber();
            await Task.Delay(500);
            if (pageIndex != 1 || jumpOpen) throw new Exception("Touch jump");
            ShowPageJump(true);
            await Task.Delay(400);
            jumpScrubbing = true;
            PageScrubber.Value = 3;
            await Task.Delay(150);
            if (pageIndex != 1 || PageNumberInput.Text != "3") throw new Exception("Premature slider jump");
            FinishScrub();
            await Task.Delay(450);
            if (pageIndex != 2 || jumpOpen) throw new Exception("Slider release");
            ShowPageJump(false);
            await Task.Delay(400);
            JumpEdge(JumpFirst, null);
            await Task.Delay(450);
            if (pageIndex != 0 || jumpOpen) throw new Exception("First page");
        }

        internal async Task CheckFitButtonAsync(StorageFolder folder)
        {
            RevealHud();
            HudFit_Click(HudFit, null);
            await Task.Delay(700);
            if (!fitPageToViewport || Math.Abs(DocumentScroller.ZoomFactor - FitZoom(GetCurrentPageView(), false)) > .005 ||
                HudFit.ActualWidth < 44 || FitWidthIcon.Visibility != Visibility.Visible ||
                Windows.UI.Xaml.Automation.AutomationProperties.GetName(HudFit) != (string)FitWidthCommand.Content)
                throw new Exception("Fit page or toolbar geometry");
            RevealHud();
            await TabHost.CaptureAsync(folder, "fit.png", HudBar);
            var beforeWidth = DocumentScroller.ZoomFactor;
            HudFit_Click(HudFit, null);
            await Task.Delay(110);
            if (new Windows.UI.ViewManagement.UISettings().AnimationsEnabled &&
                Math.Abs(beforeWidth - DocumentScroller.ZoomFactor) > .005 &&
                (fitTransition == null || Math.Abs(FitTransform.ScaleX - 1) < .0001))
                throw new Exception("Missing intermediate fit animation");
            await Task.Delay(590);
            if (fitTransition != null || FitTransform.ScaleX != 1 || FitTransform.TranslateY != 0)
                throw new Exception("Fit transform did not settle");
            if (fitPageToViewport || FitPageIcon.Visibility != Visibility.Visible ||
                Windows.UI.Xaml.Automation.AutomationProperties.GetName(HudFit) != L.Get("FitPage") ||
                Math.Abs(DocumentScroller.ZoomFactor * (lastColumnWidth + 2 * PageBorderThickness)
                - DocumentScroller.ViewportWidth) > 1) throw new Exception("Fit width");
            RevealHud();
            await TabHost.CaptureAsync(folder, "width.png", HudBar);
            HudFit_Click(HudFit, null);
            await Task.Delay(700);
            if (!fitPageToViewport) throw new Exception("Return to page fit");
        }

        internal async Task CheckCompactAsync(StorageFolder folder, int width)
        {
            if (!compactLayout || thumbsRequested || DocumentScroller.ActualWidth < width - 18 ||
                PageJumpButton.ActualWidth < 55 || ReaderMoreButton.ActualHeight < 44 ||
                AnnotationToolsButton.TransformToVisual(this).TransformPoint(new Windows.Foundation.Point()).X + 44 > ActualWidth)
                throw new Exception("Compact controls " + ActualWidth + " viewport " + DocumentScroller.ActualWidth);
            await TabHost.CaptureAsync(folder, "phone-" + width + ".png");
            if (Math.Abs(DocumentScroller.ZoomFactor * (lastColumnWidth + 2 * PageBorderThickness)
                - DocumentScroller.ViewportWidth) > 1) throw new Exception("Compact reading width " + DocumentScroller.ZoomFactor);
            var viewport = DocumentScroller.ActualWidth;
            ThumbsToggle_Click(null, null);
            await Task.Delay(85);
            if (new Windows.UI.ViewManagement.UISettings().AnimationsEnabled &&
                (PagesSlide.X >= 0 || PagesSlide.X <= -PreviewSizing.ThumbnailRail ||
                PagesDismiss.Opacity <= 0 || PagesDismiss.Opacity >= 1)) throw new Exception("Drawer intermediate frame");
            await Task.Delay(315);
            if (PagesSlide.X != 0 || ThumbnailPane.ActualWidth < 100 || PagesDismiss.Visibility != Visibility.Visible ||
                Math.Abs(viewport - DocumentScroller.ActualWidth) > 1) throw new Exception("Compact drawer");
            await TabHost.CaptureAsync(folder, "drawer-" + width + ".png");
            if (!DismissCompactPanel() || thumbsRequested) throw new Exception("Dismiss drawer");
            await Task.Delay(65);
            ThumbsToggle_Click(null, null);
            await Task.Delay(300);
            if (PagesSlide.X != 0 || !thumbsRequested) throw new Exception("Reverse drawer");
            DismissCompactPanel();
            await Task.Delay(300);
            if (ThumbnailPane.Visibility != Visibility.Collapsed || PagesDismiss.Visibility != Visibility.Collapsed ||
                PagesDismiss.IsHitTestVisible) throw new Exception("Drawer dismissal");
            SetAnnotationToolbarOpen(true);
            ShowSearch();
            await Task.Delay(450);
            if (SearchTextBox.ActualWidth < 80 || AnnotationToolbar.ActualHeight < 88 ||
                InkMoreButton.TransformToVisual(this).TransformPoint(new Windows.Foundation.Point()).X + 44 > ActualWidth)
                throw new Exception("Compact tools");
            await TabHost.CaptureAsync(folder, "tools-" + width + ".png");
            ResetSearch();
            SetAnnotationToolbarOpen(false);
        }

        internal async Task CheckDesktopPagesAsync()
        {
            var width = DocumentScroller.ActualWidth;
            ThumbsToggle_Click(null, null);
            await Task.Delay(350);
            if (Math.Abs(DocumentScroller.ActualWidth - width - PreviewSizing.ThumbnailRail) > 1)
                throw new Exception("Desktop rail did not free space");
            ThumbsToggle_Click(null, null);
            await Task.Delay(90);
            if (new Windows.UI.ViewManagement.UISettings().AnimationsEnabled &&
                (ThumbnailSlot.Width <= 0 || ThumbnailSlot.Width >= PreviewSizing.ThumbnailRail))
                throw new Exception("Desktop rail intermediate frame");
            await Task.Delay(300);
            if (Math.Abs(DocumentScroller.ActualWidth - width) > 1 || PagesSlide.X != 0)
                throw new Exception("Desktop rail restore");
        }

        internal void CheckGeometry(bool multiple)
        {
            if ((FileNameText.Visibility == Visibility.Visible) == multiple ||
                ThumbnailPane.TransformToVisual(this).TransformPoint(new Windows.Foundation.Point()).X > 1 ||
                ThumbnailExtent.TransformToVisual(ThumbnailScroller).TransformPoint(new Windows.Foundation.Point()).Y > 5 ||
                TitleNavigation.Visibility != Visibility.Visible || PageJumpButton.ActualWidth < 50 || string.IsNullOrEmpty(TitleCurrent.Text) || HudBar.IsHitTestVisible)
                throw new Exception("Reader layout: " + TitleCurrent.Text + TitleTotal.Text);
        }
    }

    internal sealed partial class DocumentTabsHost
    {
        internal async Task CaptureAsync(StorageFolder folder, string name, UIElement element = null)
        {
            var bitmap = new RenderTargetBitmap();
            await bitmap.RenderAsync(element ?? this);
            var pixels = await bitmap.GetPixelsAsync();
            var file = await folder.CreateFileAsync(name, CreationCollisionOption.ReplaceExisting);
            using (var stream = await file.OpenAsync(FileAccessMode.ReadWrite))
            {
                var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
                encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth,
                    (uint)bitmap.PixelHeight, 96, 96, System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.ToArray(pixels));
                await encoder.FlushAsync();
            }
        }

        internal async Task CheckTabsAsync(StorageFolder folder)
        {
            var first = await folder.GetFileAsync("navigation.pdf");
            var second = await folder.GetFileAsync("source.pdf");
            var third = await first.CopyAsync(folder, "Third document.pdf", NameCollisionOption.ReplaceExisting);
            await OpenAsync(first);
            await Task.Delay(900);
            if (caption.Visibility != Visibility.Collapsed) throw new Exception("Single caption");
            ActiveReader.CheckGeometry(false);
            await CaptureAsync(folder, "single.png");
            await ActiveReader.CheckDesktopPagesAsync();
            await ActiveReader.CheckJumpAsync(folder);
            var view = Windows.UI.ViewManagement.ApplicationView.GetForCurrentView();
            var original = Window.Current.Bounds;
            if (view.TryResizeView(new Windows.Foundation.Size(500, 520)))
            {
                await Task.Delay(600);
                ActiveReader.CheckGeometry(false);
                await CaptureAsync(folder, "narrow.png");
                foreach (int width in new[] { 320, 390 })
                {
                    if (!view.TryResizeView(new Windows.Foundation.Size(width, 640))) throw new Exception("Phone resize");
                    await Task.Delay(800);
                    await ActiveReader.CheckCompactAsync(folder, width);
                }
                view.TryResizeView(new Windows.Foundation.Size(original.Width, original.Height));
                await Task.Delay(600);
            }
            await ActiveReader.CheckFitButtonAsync(folder);
            var position = new MainPage.ReadingPosition { Page = 0, Zoom = 1.35f, X = 50, Y = 390, Thumbnails = true };
            if (!await ActiveReader.RestorePositionAsync(position)) throw new Exception("Initial view not applied");
            await Task.Delay(500);
            await OpenAsync(second);
            await Task.Delay(300);
            if (ActiveReader.CapturePosition().Thumbnails) throw new Exception("Single-page sidebar preference");
            await OpenAsync(third);
            await OpenAsync(first);
            await Task.Delay(750);
            ActiveReader.CheckGeometry(true);
            if (tabs.Count != 3 || caption.Visibility != Visibility.Visible || caption.ActualHeight > 40)
                throw new Exception("Tab strip size");
            var actual = ActiveReader.CapturePosition();
            if (actual.Fit || !actual.Thumbnails || Math.Abs(actual.Y - position.Y) > 1 || actual.Zoom != position.Zoom)
                throw new Exception("Switch " + actual.Y + " " + actual.Zoom);
            await CaptureAsync(folder, "tabs.png");
            await CloseAsync(tabs[1]);
            if (tabs.Count != 2 || activeTab.File != first || closed.Count != 1) throw new Exception("Close");
            await ReopenAsync();
            if (tabs.Count != 3 || activeTab.File != second || ActiveReader.CapturePosition().Thumbnails || closed.Count != 0) throw new Exception("Reopen");
            SelectTab(tabs[0]);
            await Task.Delay(500);
            actual = ActiveReader.CapturePosition();
            if (actual.Zoom != 1.35f || Math.Abs(actual.Y - 390) > 1) throw new Exception("Pre-move position " + actual.Zoom + " " + actual.Y);
            await MoveAsync(activeTab, null);
            if (tabs.Count != 2) throw new Exception("Detach");
            await ((App)Application.Current).MergeQaAsync(this);
            await Task.Delay(800);
            actual = ActiveReader.CapturePosition();
            if (tabs.Count != 3 || !activeTab.File.IsEqual(first) || !actual.Thumbnails ||
                Math.Abs(actual.Y - position.Y) > 1 || actual.Zoom != position.Zoom)
                throw new Exception("Merge " + tabs.Count + " " + actual.Y + " " + actual.Zoom);
        }

        internal async Task MergeBackAsync(DocumentTabsHost destination)
        {
            var state = ActiveReader.CapturePosition();
            if (state.Zoom != 1.35f || Math.Abs(state.Y - 390) > 1) throw new Exception("Detached view lost position " + state.Zoom + " " + state.Y);
            await MoveAsync(activeTab, destination);
        }
    }

    sealed partial class App
    {
        internal async Task MergeQaAsync(DocumentTabsHost destination)
        {
            ReaderWindow other;
            lock (readerWindows) other = readerWindows.Find(r => !ReferenceEquals(r.Host, destination));
            if (other == null) throw new Exception("Missing secondary window");
            await RunOnReaderAsync(other, host => host.MergeBackAsync(destination));
        }
    }
}
