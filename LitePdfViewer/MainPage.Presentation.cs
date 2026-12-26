using System;
using System.Globalization;
using Windows.Data.Pdf;
using Windows.Graphics.Display;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private sealed class SlideShow
        {
            public uint Index, Count;
            public int Revision;
            public bool Rendering, OwnsFullScreen;
            public PdfPrintSession Snapshot;
            public PdfDocument Pdf;
            public DateTime LastWheel;
        }

        private SlideShow show;
        private bool restoringReaderSize;
        private readonly DispatcherTimer slideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };

        private void InitializePresentation()
        {
            AutomationProperties.SetName(SlidePrevious, L.Get("PreviousPage"));
            AutomationProperties.SetName(SlideNext, L.Get("NextPage"));
            AutomationProperties.SetName(SlideNumber, L.Get("PageNumberInput.Header"));
            Unloaded += (s, e) => StopPresentation();
            slideTimer.Tick += (s, e) =>
            {
                slideTimer.Stop();
                if (SlideNumber.FocusState == FocusState.Unfocused)
                    SlideControls.Visibility = Visibility.Collapsed;
            };
        }

        private async void StartPresentation(object sender, RoutedEventArgs e)
        {
            if (show != null || restoringReaderSize || document == null || pageViews.Count == 0 || savingPdf ||
                preparingPrint || printSession != null || !documentTabActive || !TabHost.CanPresent) return;

            var view = ApplicationView.GetForCurrentView();
            var session = new SlideShow { Index = pageIndex, Count = document.PageCount,
                OwnsFullScreen = !view.IsFullScreenMode };
            // Keep the actual ScrollViewer viewport fixed, including fractional offsets
            // and fit mode. Only the sibling presentation surface follows the display.
            MainChrome.Width = MainChrome.ActualWidth;
            MainChrome.Height = MainChrome.ActualHeight;
            show = session;
            TabHost.SetPresenting(true);
            try
            {
                if (session.OwnsFullScreen && !view.TryEnterFullScreenMode())
                {
                    session.OwnsFullScreen = false;
                    StopPresentation();
                    await ReportWindowProblemAsync(L.Get("PresentationUnavailable"));
                    return;
                }
                MainChrome.IsHitTestVisible = false;
                Presentation.Visibility = Visibility.Visible;
                SlideLoading.IsActive = true;
                SlideSurface.Focus(FocusState.Programmatic);
                SlideCount.Text = "/ " + session.Count.ToString(CultureInfo.CurrentCulture);
                UpdateSlideNumber();
                if (readingCopy != null || HasUnsavedChanges())
                {
                    // The reader strips editable annotations from its base layer.
                    // Reuse the isolated print export to include ink without saving.
                    var snapshot = await PreparePrintSessionAsync();
                    if (show != session) { await ClosePrintSessionAsync(snapshot); return; }
                    session.Snapshot = snapshot;
                    session.Pdf = snapshot.Pdf;
                }
                else session.Pdf = document;
                RequestSlide();
            }
            catch (Exception ex)
            {
                if (show != session) return;
                StopPresentation();
                await ReportWindowProblemAsync(ex.Message);
            }
        }

        private bool PresentationWindowChanged()
        {
            if (restoringReaderSize)
            {
                restoringReaderSize = false;
                MainChrome.Width = MainChrome.Height = double.NaN;
                return true;
            }
            if (show == null) return false;
            if (!ApplicationView.GetForCurrentView().IsFullScreenMode) StopPresentation();
            return true;
        }

        private async void StopPresentation()
        {
            var session = show;
            if (session == null) return;
            show = null;
            TabHost.SetPresenting(false);
            slideTimer.Stop();
            var view = ApplicationView.GetForCurrentView();
            // ExitFullScreenMode can return before the window returns to its
            // previous bounds. Avoid a one-frame resize of the hidden reader.
            if (session.OwnsFullScreen && view.IsFullScreenMode)
            {
                restoringReaderSize = Math.Abs(ActualWidth - MainChrome.Width) > 0.5 ||
                    Math.Abs(ActualHeight - MainChrome.Height) > 0.5;
                view.ExitFullScreenMode();
            }
            Presentation.Visibility = SlideControls.Visibility = SlideCover.Visibility = Visibility.Collapsed;
            SlideLoading.IsActive = false;
            SlideImage.Source = null;
            SlideError.Text = "";
            MainChrome.IsHitTestVisible = true;
            if (!restoringReaderSize) MainChrome.Width = MainChrome.Height = double.NaN;
            if (documentTabActive) DocumentScroller.Focus(FocusState.Programmatic);
            if (session.Snapshot != null) await ClosePrintSessionAsync(session.Snapshot);
        }

        private void SlideSizeChanged(object sender, SizeChangedEventArgs e) { RequestSlide(); }

        // Coalesce rapid input to the last requested page. An older decode cannot
        // replace the current slide, even after switching files or pressing Esc.
        private async void RequestSlide()
        {
            var session = show;
            if (session == null || session.Pdf == null) return;
            session.Revision++;
            if (session.Rendering) return;
            session.Rendering = true;
            if (session.Snapshot != null) await session.Snapshot.RenderGate.WaitAsync();
            try
            {
                while (show == session && Presentation.ActualWidth > 0 && Presentation.ActualHeight > 0)
                {
                    int revision = session.Revision;
                    try
                    {
                        using (var page = session.Pdf.GetPage(session.Index))
                        using (var stream = new InMemoryRandomAccessStream())
                        {
                            var size = page.Size;
                            double density = DisplayInformation.GetForCurrentView().RawPixelsPerViewPixel;
                            double scale = density * Math.Min(Presentation.ActualWidth / size.Width,
                                Presentation.ActualHeight / size.Height);
                            // Limit a slide to a 4K frame's pixel budget on large displays.
                            scale = Math.Min(scale, Math.Sqrt(8294400.0 / (size.Width * size.Height)));
                            await page.RenderToStreamAsync(stream, new PdfPageRenderOptions {
                                DestinationWidth = (uint)Math.Max(1, Math.Round(size.Width * scale)),
                                DestinationHeight = (uint)Math.Max(1, Math.Round(size.Height * scale)),
                                BitmapEncoderId = BitmapEncoder.BmpEncoderId });
                            if (show != session || revision != session.Revision) continue;
                            stream.Seek(0);
                            var image = new BitmapImage();
                            await image.SetSourceAsync(stream);
                            if (show != session || revision != session.Revision) continue;
                            SlideImage.Source = image;
                            SlideError.Text = "";
                            AutomationProperties.SetName(SlideImage, L.Format("PageAccessible", session.Index + 1));
                        }
                    }
                    catch (Exception ex)
                    {
                        if (show != session || revision != session.Revision) continue;
                        System.Diagnostics.Debug.WriteLine(ex.Message);
                        SlideImage.Source = null;
                        SlideError.Text = L.Get("SlideUnavailable");
                    }
                    SlideLoading.IsActive = false;
                    break;
                }
            }
            finally
            {
                session.Rendering = false;
                if (session.Snapshot != null) session.Snapshot.RenderGate.Release();
            }
        }

        private void UpdateSlideNumber()
        {
            SlideNumber.Text = (show.Index + 1).ToString(CultureInfo.CurrentCulture);
            SlidePrevious.IsEnabled = show.Index > 0;
            SlideNext.IsEnabled = show.Index + 1 < show.Count;
        }

        private void MoveSlide(long target)
        {
            if (show == null) return;
            SlideSurface.Focus(FocusState.Programmatic);
            SlideCover.Visibility = Visibility.Collapsed;
            if (target < 0 || target >= show.Count) return;
            if (target == show.Index && SlideImage.Source != null) return;
            show.Index = (uint)target;
            UpdateSlideNumber();
            RequestSlide();
        }

        private void SlidePreviousClick(object sender, RoutedEventArgs e) { if (show != null) MoveSlide(show.Index - 1L); }
        private void SlideNextClick(object sender, RoutedEventArgs e) { if (show != null) MoveSlide(show.Index + 1L); }
        private void EndPresentationClick(object sender, RoutedEventArgs e) { StopPresentation(); }

        private void PresentationKey(object sender, KeyRoutedEventArgs e)
        {
            if (HandlePresentationKey(e.Key, e.Handled)) e.Handled = true;
            else if (show == null) Page_KeyDown(sender, e);
        }

        private bool HandlePresentationKey(VirtualKey key, bool handled)
        {
            if (show == null)
            {
                if (handled || key != VirtualKey.F5 || document == null ||
                    Window.Current.CoreWindow.GetKeyState(VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down) ||
                    Window.Current.CoreWindow.GetKeyState(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down))
                    return false;
                StartPresentation(this, null);
                return true;
            }
            if (key == VirtualKey.Escape) { StopPresentation(); return true; }
            if (handled) return false;
            if (SlideNumber.FocusState != FocusState.Unfocused)
            {
                if (key != VirtualKey.Tab) return false;
                SlideSurface.Focus(FocusState.Programmatic);
                return true;
            }
            HandleSlideKey(key);
            return true;
        }

        private void HandleSlideKey(VirtualKey key)
        {
            switch (key)
            {
                case VirtualKey.B:
                case VirtualKey.W:
                    var color = key == VirtualKey.B ? Colors.Black : Colors.White;
                    var brush = SlideCover.Background as SolidColorBrush;
                    var visible = SlideCover.Visibility == Visibility.Visible && brush != null && brush.Color == color;
                    SlideCover.Background = new SolidColorBrush(color);
                    SlideCover.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
                    SlideControls.Visibility = Visibility.Collapsed;
                    break;
                case VirtualKey.G:
                    RevealSlideControls();
                    SlideNumber.Focus(FocusState.Programmatic);
                    break;
                case VirtualKey.Home: MoveSlide(0); break;
                case VirtualKey.End: MoveSlide(show.Count - 1L); break;
                case VirtualKey.PageDown: case VirtualKey.Down: case VirtualKey.Right:
                case VirtualKey.Space: case VirtualKey.Enter: MoveSlide(show.Index + 1L); break;
                case VirtualKey.PageUp: case VirtualKey.Up: case VirtualKey.Left:
                case VirtualKey.Back: MoveSlide(show.Index - 1L); break;
            }
        }

        private void RevealSlideControls()
        {
            if (show == null) return;
            SlideControls.Visibility = Visibility.Visible;
            slideTimer.Stop();
            slideTimer.Start();
        }

        private void SlidePointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (SlideCover.Visibility != Visibility.Visible &&
                e.Pointer.PointerDeviceType == Windows.Devices.Input.PointerDeviceType.Mouse)
                RevealSlideControls();
        }

        private void SlideNumberFocused(object sender, RoutedEventArgs e) { SlideNumber.SelectAll(); }
        private void SlideNumberBlurred(object sender, RoutedEventArgs e)
        {
            SlideNumberError.Visibility = Visibility.Collapsed;
            if (show != null) { UpdateSlideNumber(); RevealSlideControls(); }
        }

        private void SlideNumberKey(object sender, KeyRoutedEventArgs e)
        {
            if (show == null || e.Key != VirtualKey.Enter) return;
            e.Handled = true;
            SubmitSlideNumber();
        }

        private void SubmitSlideNumber()
        {
            uint number;
            if (TryReadPageNumber(SlideNumber.Text, show.Count, out number)) MoveSlide(number - 1);
            else
            {
                SlideNumberError.Text = L.Format("PageNumberOutOfRange", show.Count);
                SlideNumberError.Visibility = Visibility.Visible;
                SlideNumber.SelectAll();
            }
        }

        private void SlideWheel(object sender, PointerRoutedEventArgs e)
        {
            if (show == null) return;
            e.Handled = true;
            var wheel = e.GetCurrentPoint(Presentation).Properties;
            if (wheel.IsHorizontalMouseWheel || wheel.MouseWheelDelta == 0) return;
            StepWheel(wheel.MouseWheelDelta, DateTime.UtcNow);
        }

        private void StepWheel(int delta, DateTime now)
        {
            if ((now - show.LastWheel).TotalMilliseconds < 160) return;
            show.LastWheel = now;
            MoveSlide(show.Index + (delta < 0 ? 1L : -1L));
        }

        private void SlideTap(object sender, TappedRoutedEventArgs e)
        {
            if (show == null) return;
            e.Handled = true;
            if (e.PointerDeviceType == Windows.Devices.Input.PointerDeviceType.Touch) RevealSlideControls();
            else MoveSlide(show.Index + 1L);
        }

        private void SlideBack(object sender, RightTappedRoutedEventArgs e)
        {
            e.Handled = true;
            if (show != null) MoveSlide(show.Index - 1L);
        }

        private void SlideSwipe(object sender, ManipulationCompletedRoutedEventArgs e)
        {
            if (show == null) return;
            var delta = e.Cumulative.Translation;
            StepSwipe(delta.X, delta.Y);
        }

        private void StepSwipe(double x, double y)
        {
            var distance = Math.Abs(x) > Math.Abs(y) ? x : y;
            if (Math.Abs(distance) >= 48) MoveSlide(show.Index + (distance < 0 ? 1L : -1L));
        }
    }
}
