namespace LitePdfViewer
{
    using System;
    using System.Threading.Tasks;
    using Windows.Storage;
    using Windows.System;
    using Windows.UI;
    using Windows.UI.ViewManagement;
    using Windows.UI.Xaml;
    using Windows.UI.Xaml.Media;
    using Windows.UI.Xaml.Media.Imaging;

    public sealed partial class MainPage
    {
        private static void CheckSlide(bool condition, string test)
        {
            if (!condition) throw new InvalidOperationException(test);
        }

        internal async void RunPresentationQa()
        {
            var folder = ApplicationData.Current.LocalFolder;
            string report = "";
            try
            {
                await Task.Delay(500);
                await OpenDocumentRequestAsync(await folder.GetFileAsync("navigation.pdf"));
                await Task.Delay(900);
                CheckSlide(document != null && document.PageCount == 3, "fixture");
                DocumentScroller.ChangeView(75, 420, 1.35f, true);
                await Task.Delay(800);
                double x = DocumentScroller.HorizontalOffset, y = DocumentScroller.VerticalOffset;
                float zoom = DocumentScroller.ZoomFactor;
                uint page = pageIndex;
                CheckSlide(y > 0 && zoom > 1 && page == 0, "nontrivial reader position");
                report += "Reader " + page + " at " + x + ", " + y + " zoom " + zoom;
                CheckSlide(!HandlePresentationKey(VirtualKey.F5, true) && show == null, "control-owned key");
                CheckSlide(HandlePresentationKey(VirtualKey.F5, false), "F5");
                await Task.Delay(1500);
                CheckSlide(show != null && ApplicationView.GetForCurrentView().IsFullScreenMode, "full screen");
                CheckSlide(SlideSurface.FocusState != FocusState.Unfocused, "keyboard focus");
                CheckSlide(SlideImage.Source != null && SlideControls.Visibility == Visibility.Collapsed, "initial slide");
                HandleSlideKey(VirtualKey.PageUp);
                CheckSlide(show.Index == 0, "lower bound");
                HandleSlideKey(VirtualKey.End);
                HandleSlideKey(VirtualKey.Space);
                CheckSlide(show.Index == 2, "upper bound");
                HandleSlideKey(VirtualKey.Left);
                await Task.Delay(1000);
                var image = (BitmapImage)SlideImage.Source;
                CheckSlide(show.Index == 1 && image.PixelWidth > image.PixelHeight, "latest slide is landscape");
                HandleSlideKey(VirtualKey.B);
                CheckSlide(SlideCover.Visibility == Visibility.Visible && ((SolidColorBrush)SlideCover.Background).Color == Colors.Black, "black");
                HandleSlideKey(VirtualKey.W);
                CheckSlide(((SolidColorBrush)SlideCover.Background).Color == Colors.White, "white");
                HandleSlideKey(VirtualKey.W);
                CheckSlide(SlideCover.Visibility == Visibility.Collapsed, "unblank");
                HandleSlideKey(VirtualKey.G);
                await Task.Delay(450);
                PageNumberInput.Text = "4";
                ApplyPageNumber();
                CheckSlide(show.Index == 1 && PageNumberError.Visibility == Visibility.Visible, "reject invalid jump");
                PageNumberInput.Text = "3";
                ApplyPageNumber();
                CheckSlide(show.Index == 2, "jump");
                await Task.Delay(300);
                CheckSlide(!jumpOpen, "flyout dismissed");
                CheckSlide(HandlePresentationKey(VirtualKey.Escape, false), "Esc");
                await Task.Delay(1000);
                report += " returned to " + pageIndex + " at " + DocumentScroller.HorizontalOffset + ", " +
                    DocumentScroller.VerticalOffset + " zoom " + DocumentScroller.ZoomFactor;
                CheckSlide(!ApplicationView.GetForCurrentView().IsFullScreenMode && !restoringReaderSize &&
                    SlideImage.Source == null && show == null, "exit during render");
                CheckSlide(page == pageIndex && Math.Abs(x - DocumentScroller.HorizontalOffset) < 1 &&
                    Math.Abs(y - DocumentScroller.VerticalOffset) < 1 && zoom == DocumentScroller.ZoomFactor, "reader restoration");
                GoToPage(1, true);
                FitToWindow(false);
                await Task.Delay(1000);
                y = DocumentScroller.VerticalOffset;
                zoom = DocumentScroller.ZoomFactor;
                CheckSlide(pageIndex == 1 && fitPageToViewport, "fit page two");
                HandlePresentationKey(VirtualKey.F5, false);
                await Task.Delay(1200);
                CheckSlide(show.Index == 1 && SlideImage.Source != null, "start on current page");
                StepSwipe(-9, 13);
                CheckSlide(show.Index == 1, "ignore short swipe");
                StepSwipe(-95, 21);
                CheckSlide(show.Index == 2, "swipe left");
                StepSwipe(10, 90);
                CheckSlide(show.Index == 1, "swipe down");
                var now = DateTime.UtcNow;
                StepWheel(-120, now);
                StepWheel(120, now.AddMilliseconds(25));
                CheckSlide(show.Index == 2, "wheel burst");
                StepWheel(120, now.AddMilliseconds(250));
                CheckSlide(show.Index == 1, "reverse wheel");
                HandlePresentationKey(VirtualKey.Home, false);
                RevealSlideControls();
                await Task.Delay(3000);
                CheckSlide(show.Index == 0 && SlideControls.Visibility == Visibility.Collapsed, "hide controls");
                HandlePresentationKey(VirtualKey.Escape, false);
                await Task.Delay(900);
                report += " fit " + pageIndex + " at " + DocumentScroller.VerticalOffset + " zoom " + DocumentScroller.ZoomFactor;
                CheckSlide(fitPageToViewport && pageIndex == 1 && Math.Abs(y - DocumentScroller.VerticalOffset) < 1 &&
                    zoom == DocumentScroller.ZoomFactor, "fit restoration");
                report += " PASS";
            }
            catch (Exception ex) { report += " FAIL " + ex; }
            await FileIO.WriteTextAsync(await folder.CreateFileAsync("report.txt", CreationCollisionOption.ReplaceExisting), report);
            Application.Current.Exit();
        }
    }
}
