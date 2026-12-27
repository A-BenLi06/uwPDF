using System;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Controls;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private static void CheckTv(bool ok, string stage)
        {
            if (!ok) throw new InvalidOperationException(stage);
        }

        internal async void RunXboxQa()
        {
            var folder = ApplicationData.Current.LocalFolder;
            string report;
            try
            {
                await Task.Delay(700);
                CheckTv(App.IsXbox && FocusManager.GetFocusedElement() == OpenButton, "startup focus");
                CheckTv(XboxLocalButton.Visibility == Visibility.Visible && SaveButton.Visibility == Visibility.Collapsed &&
                    CompactSave.Visibility == Visibility.Collapsed && AnnotationToolsButton.Visibility == Visibility.Collapsed &&
                    !IsPrintingSupported() && OcrCommand.Visibility == Visibility.Collapsed && shareManager == null, "read-only commands");
                await TabHost.OpenAsync(await folder.GetFileAsync("navigation.pdf"));
                await Task.Delay(1200);
                CheckTv(document != null && pageViews.Count == 3 && pageViews[0].IsRendered &&
                    pageViews[0].InkLayer == null && readingCopy == null, "read original PDF");
                CheckTv(DocumentScroller.IsFocusEngagementEnabled && HudBar.Opacity == 1 &&
                    HudBar.IsHitTestVisible && Grid.GetRow(HudBar) == 2, "TV controls");
                await TabHost.CaptureAsync(folder, "xbox.png");
                ShowSearch();
                SearchTextBox.Text = "small text";
                for (var i = 0; i < 50 && !searchIndexComplete; ++i) await Task.Delay(100);
                CheckTv(searchHits.Count > 0 && XboxBack() && SearchPanel.Visibility == Visibility.Collapsed, "native text search");
                await Task.Delay(500);
                XboxCommand(VirtualKey.GamepadRightShoulder);
                await Task.Delay(600);
                CheckTv(pageIndex == 1, "page forward");
                XboxCommand(VirtualKey.GamepadLeftShoulder);
                await Task.Delay(500);
                XboxCommand(VirtualKey.GamepadRightTrigger);
                await Task.Delay(600);
                CheckTv(pageIndex == 0 && DocumentScroller.ZoomFactor > 1, "zoom in");
                XboxCommand(VirtualKey.GamepadLeftTrigger);
                await Task.Delay(600);
                CheckTv(Math.Abs(DocumentScroller.ZoomFactor - 1) < .01, "zoom out");
                XboxCommand(VirtualKey.GamepadX);
                await Task.Delay(500);
                CheckTv(!PagesView.IsPaneOpen, "hide thumbnails");
                XboxCommand(VirtualKey.GamepadX);
                await Task.Delay(500);
                CheckTv(PagesView.IsPaneOpen, "show thumbnails");
                XboxCommand(VirtualKey.GamepadY);
                await Task.Delay(500);
                CheckTv(jumpOpen && jumpTouch && JumpKeypad.Children.Count == 12, "keypad");
                CheckTv(FocusManager.GetFocusedElement() == JumpKeypad.Children[0], "controller keypad focus");
                EnterJumpDigit(2);
                ApplyPageNumber();
                await Task.Delay(600);
                CheckTv(!jumpOpen && pageIndex == 1, "page entry");
                StartPresentation(null, null);
                await Task.Delay(900);
                CheckTv(show != null && SlideImage.Source != null, "presentation");
                XboxCommand(VirtualKey.GamepadRightShoulder);
                CheckTv(show.Index == 2 && XboxBack(), "slide and back");
                await Task.Delay(600);
                CheckTv(show == null && pageIndex == 1, "restore document");
                await TabHost.OpenAsync(await folder.GetFileAsync("source.pdf"));
                await Task.Delay(600);
                CheckTv(TabHost.ActiveReader != this, "second document");
                TabHost.ActiveReader.XboxCommand(VirtualKey.GamepadView);
                await Task.Delay(700);
                CheckTv(TabHost.ActiveReader == this && pageIndex == 1 && HudBar.Opacity == 1, "tab switch");
                await TabHost.CaptureAsync(folder, "xbox-tabs.png");
                await TabHost.CheckXboxReopenAsync();
                report = "Xbox policy on desktop x64, controller handlers, rendering, zoom, jump, presentation and tabs PASS";
            }
            catch (Exception ex) { report = "FAIL " + ex; }
            await FileIO.WriteTextAsync(await folder.CreateFileAsync("report.txt", CreationCollisionOption.ReplaceExisting), report);
            Application.Current.Exit();
        }
    }

    internal sealed partial class DocumentTabsHost
    {
        internal async Task CheckXboxReopenAsync()
        {
            var file = activeTab.File;
            await CloseAsync(activeTab);
            if (!CanReopen || tabs.Count != 1) throw new Exception("Close tab");
            await ReopenAsync();
            await Task.Delay(650);
            if (tabs.Count != 2 || !file.IsEqual(activeTab.File) || activeTab.Reader.CapturePosition().Page != 1)
                throw new Exception("Reopen tab");
        }
    }
}
