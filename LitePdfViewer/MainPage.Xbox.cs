using System;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private void ConfigureXboxLayout()
        {
            // Keep the default TV-safe visible bounds. Reserve a separate focus
            // row for zoom so the controls stay reachable without a pointer.
            MainCommandBar.Height = 56;
            ClosePages.Width = ClosePages.Height = 40;
            PresentCommand.Text = L.Get("XboxPresent");
            foreach (var control in new Control[] { FindPreviousButton, FindNextButton, CloseSearchButton })
                control.Width = control.Height = 44;
            SearchTextBox.Height = 44;
            MainChrome.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(HudBar, 2);
            Grid.SetRowSpan(HudBar, 1);
            XboxHints.Text = L.Get("XboxControls");
            XboxSlideHints.Text = L.Get("XboxSlides");
            XboxHints.Visibility = XboxSlideHints.Visibility = XboxLocalButton.Visibility = Visibility.Visible;
            MainChrome.SizeChanged += (s, e) => XboxHints.MaxWidth = Math.Max(100, e.NewSize.Width - 340);
            FileNameText.FontSize = PageCounterText.FontSize = ZoomLabel.FontSize = 17;
            foreach (var control in new Control[] { OpenButton, ThumbsToggle, PreviousButton, NextButton,
                SearchButton, ReaderMoreButton, ZoomInButton, ZoomOutButton, HudFit, SlidePrevious, SlideNext })
                control.Width = control.Height = 48;
            PageJumpButton.Height = SlideJump.Height = ZoomPercentButton.Height = 48;
            EmptyOpenButton.Height = XboxLocalButton.Height = 48;
            DocumentScroller.IsFocusEngagementEnabled = true;
            DocumentScroller.UseSystemFocusVisuals = true;
            PageScrubber.IsFocusEngagementEnabled = true;
        }

        private void ToggleXboxPages()
        {
            ThumbsToggle_Click(null, null);
            if (!PagesView.IsPaneOpen) { FocusXboxReader(); return; }
            FollowCurrentThumbnail();
            ThumbnailItem item;
            if (thumbnailItems.TryGetValue((int)pageIndex, out item))
                item.Button.Focus(FocusState.Keyboard);
            else ClosePages.Focus(FocusState.Keyboard);
        }

        internal bool XboxBack()
        {
            if (jumpOpen && PageScrubber.IsFocusEngaged) PageScrubber.RemoveFocusEngagement();
            else if (jumpOpen) PageNumberFlyout.Hide();
            else if (hudFlyoutOpen) ZoomInputFlyout.Hide();
            else if (show != null) StopPresentation();
            else if (DocumentScroller.IsFocusEngaged) DocumentScroller.RemoveFocusEngagement();
            else if (SearchPanel.Visibility == Visibility.Visible) { ResetSearch(); FocusXboxReader(); }
            else if (PagesView.IsPaneOpen) ToggleXboxPages();
            else if (document != null && FocusManager.GetFocusedElement() != DocumentScroller) FocusXboxReader();
            else return false;
            return true;
        }

        private bool XboxCommand(VirtualKey key)
        {
            if (key == VirtualKey.GamepadB || key == VirtualKey.NavigationCancel) return XboxBack();
            if (jumpOpen || hudFlyoutOpen || choosingWindowFile) return false;
            if (show != null)
            {
                switch (key)
                {
                    case VirtualKey.GamepadLeftShoulder:
                    case VirtualKey.GamepadDPadLeft:
                    case VirtualKey.NavigationLeft: MoveSlide((long)show.Index - 1); break;
                    case VirtualKey.GamepadRightShoulder:
                    case VirtualKey.GamepadDPadRight:
                    case VirtualKey.NavigationRight:
                    case VirtualKey.GamepadA:
                    case VirtualKey.NavigationAccept: MoveSlide(show.Index + 1L); break;
                    case VirtualKey.GamepadY: ShowPageJump(true); break;
                    case VirtualKey.GamepadMenu: RevealSlideControls(); break;
                    default: return false;
                }
                return true;
            }

            if (DocumentScroller.IsFocusEngaged && (key == VirtualKey.GamepadX || key == VirtualKey.GamepadY ||
                key == VirtualKey.GamepadView || key == VirtualKey.GamepadMenu))
                DocumentScroller.RemoveFocusEngagement();
            if (key == VirtualKey.GamepadMenu)
            {
                ReaderMoreFlyout.ShowAt(ReaderMoreButton);
                return true;
            }
            if (key == VirtualKey.GamepadView) { TabHost.CycleXboxTab(); return true; }
            if (document == null) return false;
            switch (key)
            {
                case VirtualKey.GamepadLeftShoulder: PreviousButton_Click(null, null); break;
                case VirtualKey.GamepadRightShoulder: NextButton_Click(null, null); break;
                case VirtualKey.GamepadLeftTrigger: ZoomOutButton_Click(null, null); break;
                case VirtualKey.GamepadRightTrigger: ZoomInButton_Click(null, null); break;
                case VirtualKey.GamepadX: ToggleXboxPages(); break;
                case VirtualKey.GamepadY: ShowPageJump(true); break;
                default: return false;
            }
            return true;
        }
    }
}
