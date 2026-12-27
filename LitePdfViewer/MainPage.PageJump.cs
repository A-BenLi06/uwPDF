using System;
using System.Globalization;
using Windows.Devices.Input;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private bool jumpOpen, jumpTouch, jumpPointerTouch, jumpSync, jumpScrubbing;
        private SlideShow jumpShow;
        private uint jumpCount;

        private void InitializePageJump()
        {
            JumpHeading.Text = L.Get("JumpHeading");
            AutomationProperties.SetName(PageNumberInput, L.Get("JumpNumberLabel"));
            AutomationProperties.SetName(PageScrubber, L.Get("JumpNumberLabel"));
            AutomationProperties.SetName(JumpPrevious, L.Get("PreviousPage"));
            AutomationProperties.SetName(JumpNext, L.Get("NextPage"));
            AutomationProperties.SetName(SlideJump, L.Get("JumpHeading"));
            AutomationProperties.SetName(KeypadToggle, L.Get("JumpKeypadLabel"));
            ToolTipService.SetToolTip(KeypadToggle, L.Get("JumpKeypadLabel"));
            foreach (var button in new[] { PageJumpButton, SlideJump })
                button.AddHandler(PointerPressedEvent, new PointerEventHandler((s, e) =>
                    jumpPointerTouch = e.Pointer.PointerDeviceType == PointerDeviceType.Touch), true);

            PageScrubber.AddHandler(PointerPressedEvent, new PointerEventHandler((s, e) =>
                jumpScrubbing = true), true);
            PageScrubber.AddHandler(PointerReleasedEvent, new PointerEventHandler((s, e) =>
                FinishScrub()), true);
            PageScrubber.AddHandler(PointerCanceledEvent, new PointerEventHandler((s, e) =>
                jumpScrubbing = false), true);
            JumpPanel.AddHandler(KeyDownEvent, new KeyEventHandler(JumpKeys), true);
            Unloaded += (s, e) => { if (jumpOpen) PageNumberFlyout.Hide(); };
        }

        private void OpenPageJump(object sender, RoutedEventArgs e)
        {
            ShowPageJump(jumpPointerTouch);
            jumpPointerTouch = false;
        }

        private void ShowPageJump(bool touch)
        {
            if (jumpOpen || savingPdf || document == null || document.PageCount == 0) return;
            if (compactLayout && thumbsRequested) CloseThumbnails_Click(null, null);
            jumpShow = show;
            jumpCount = document.PageCount;
            pageNumberDocumentToken = activeRenderToken;
            jumpOpen = true;
            if (jumpShow != null)
            {
                RevealSlideControls();
                SlideControls.UpdateLayout();
                slideTimer.Stop();
            }
            PageNumberFlyout.Placement = jumpShow == null ? FlyoutPlacementMode.Bottom : FlyoutPlacementMode.Top;
            PageScrubber.Maximum = jumpCount;
            PageScrubber.IsEnabled = jumpCount > 1;
            JumpMinimum.Text = 1.ToString(CultureInfo.CurrentCulture);
            JumpMaximum.Text = jumpCount.ToString(CultureInfo.CurrentCulture);
            JumpTotal.Text = "/ " + JumpMaximum.Text;
            ConfigureJumpInput(touch || App.IsXbox);
            SetJumpTarget((jumpShow == null ? pageIndex : jumpShow.Index) + 1);
            PageNumberFlyout.ShowAt(jumpShow == null ? PageJumpButton : SlideJump);
        }

        private void ConfigureJumpInput(bool touch)
        {
            jumpTouch = touch;
            if (touch && JumpKeypad.Children.Count == 0) BuildKeypad();
            JumpKeypad.Visibility = touch ? Visibility.Visible : Visibility.Collapsed;
            PageNumberInput.IsReadOnly = touch;
            PageNumberInput.FontSize = touch ? 22 : 16;
            JumpViewport.Width = Math.Min(touch ? 278 : 234, Math.Max(220, Window.Current.Bounds.Width - 48));
            JumpViewport.MaxHeight = Math.Max(160, Window.Current.Bounds.Height - 104);
            PageScrubber.Height = touch ? 48 : 36;
            JumpPrevious.Width = JumpNext.Width = KeypadToggle.Width = touch ? 44 : 36;
            JumpPrevious.Height = JumpNext.Height = KeypadToggle.Height =
                PageNumberInput.Height = JumpFirst.Height = JumpLast.Height = PageJumpGoButton.Height = touch ? 44 : 34;
        }

        private void BuildKeypad()
        {
            for (int i = 0; i < 3; i++) JumpKeypad.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 4; i++) JumpKeypad.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int i = 0; i < 12; i++)
            {
                int key = i == 9 ? -1 : i == 11 ? -2 : i == 10 ? 0 : i + 1;
                string label = key == -1 ? L.Get("JumpClear") : key == -2 ? L.Get("JumpBackspace") :
                    key.ToString(CultureInfo.CurrentCulture);
                var button = new Button { HorizontalAlignment = HorizontalAlignment.Stretch,
                    Height = 44, Margin = new Thickness(2), Padding = new Thickness(2),
                    AllowFocusOnInteraction = false, FontSize = key < 0 ? 14 : 18, Content = label };
                if (key == -2) button.Content = new FontIcon { Glyph = "\uE750" };
                AutomationProperties.SetName(button, label);
                button.Click += (sender, args) => EnterJumpDigit(key);
                Grid.SetRow(button, i / 3);
                Grid.SetColumn(button, i % 3);
                JumpKeypad.Children.Add(button);
            }
        }

        private void EnterJumpDigit(int key)
        {
            var text = PageNumberInput.Text;
            int start = PageNumberInput.SelectionStart, length = PageNumberInput.SelectionLength;
            if (key == -1) { start = 0; length = text.Length; }
            if (key == -2 && length == 0 && start > 0) { start--; length = 1; }
            var inserted = key < 0 ? string.Empty : key.ToString(CultureInfo.CurrentCulture);
            PageNumberInput.Text = text.Remove(start, length).Insert(start, inserted);
            PageNumberInput.Select(start + inserted.Length, 0);
        }

        private void ToggleJumpKeypad(object sender, RoutedEventArgs e)
        {
            ConfigureJumpInput(!jumpTouch);
            FocusJumpInput();
        }

        private void FocusJumpInput()
        {
            PageNumberInput.Focus(FocusState.Programmatic);
            PageNumberInput.SelectAll();
            if (App.IsXbox && jumpTouch) ((Button)JumpKeypad.Children[0]).Focus(FocusState.Keyboard);
        }

        private void PageNumberFlyout_Opened(object sender, object e) { FocusJumpInput(); }

        private void PageNumberFlyout_Closed(object sender, object e)
        {
            jumpOpen = jumpScrubbing = false;
            var previous = jumpShow;
            jumpShow = null;
            if (!documentTabActive || previous != show || pageNumberDocumentToken != activeRenderToken) return;
            if (show != null)
            {
                SlideSurface.Focus(FocusState.Programmatic);
                RevealSlideControls();
            }
            else if (App.IsXbox) FocusXboxReader();
            else DocumentScroller.Focus(FocusState.Programmatic);
        }

        private void JumpKeys(object sender, KeyRoutedEventArgs e)
        {
            if (App.IsXbox && IsXboxNavigationKey(e.OriginalKey))
            {
                if (!e.Handled && e.OriginalKey == VirtualKey.GamepadB && !PageScrubber.IsFocusEngaged)
                {
                    PageNumberFlyout.Hide();
                    e.Handled = true;
                }
                return;
            }
            if (e.OriginalSource is Slider && (e.Key == VirtualKey.Up || e.Key == VirtualKey.Down)) return;
            if (e.Key == VirtualKey.Escape) PageNumberFlyout.Hide();
            else if (e.Key == VirtualKey.Enter && !(e.OriginalSource is Button)) ApplyPageNumber();
            else if (e.Key == VirtualKey.Up || e.Key == VirtualKey.Down) AdjustJump(e.Key == VirtualKey.Up ? 1 : -1);
            else if (jumpTouch && e.Key == VirtualKey.Back) EnterJumpDigit(-2);
            else if (jumpTouch && e.Key >= VirtualKey.Number0 && e.Key <= VirtualKey.Number9)
                EnterJumpDigit((int)e.Key - (int)VirtualKey.Number0);
            else if (jumpTouch && e.Key >= VirtualKey.NumberPad0 && e.Key <= VirtualKey.NumberPad9)
                EnterJumpDigit((int)e.Key - (int)VirtualKey.NumberPad0);
            else return;
            e.Handled = true;
        }

        private void SetJumpTarget(uint number)
        {
            PageNumberInput.Text = number.ToString(CultureInfo.CurrentCulture);
            SyncJump(number);
        }

        private void SyncJump(uint number)
        {
            PageNumberError.Visibility = Visibility.Collapsed;
            JumpPrevious.IsEnabled = number > 1;
            JumpNext.IsEnabled = number < jumpCount;
            jumpSync = true;
            try { PageScrubber.Value = number; }
            finally { jumpSync = false; }
        }

        private void JumpTextChanged(object sender, TextChangedEventArgs e)
        {
            if (!jumpOpen) return;
            PageNumberError.Visibility = Visibility.Collapsed;
            uint value;
            if (TryReadPageNumber(PageNumberInput.Text, jumpCount, out value)) SyncJump(value);
        }

        private void StepJump(object sender, RoutedEventArgs e) { AdjustJump(sender == JumpNext ? 1 : -1); }

        private void AdjustJump(int delta)
        {
            SetJumpTarget((uint)Math.Max(1, Math.Min(jumpCount, PageScrubber.Value + delta)));
            FocusJumpInput();
        }

        private void ScrubberChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (jumpOpen && !jumpSync) SetJumpTarget((uint)Math.Round(e.NewValue));
        }

        private void FinishScrub()
        {
            if (!jumpScrubbing || !jumpOpen) return;
            jumpScrubbing = false;
            SetJumpTarget((uint)Math.Round(PageScrubber.Value));
            ApplyPageNumber();
        }

        private void JumpEdge(object sender, RoutedEventArgs e)
        {
            SetJumpTarget(sender == JumpFirst ? 1u : jumpCount);
            ApplyPageNumber();
        }

        private void PageJumpGoButton_Click(object sender, RoutedEventArgs e) { ApplyPageNumber(); }

        private void ApplyPageNumber()
        {
            if (!jumpOpen || document == null || jumpShow != show || pageNumberDocumentToken != activeRenderToken)
            {
                PageNumberFlyout.Hide();
                return;
            }
            uint number;
            if (!TryReadPageNumber(PageNumberInput.Text, jumpCount, out number))
            {
                PageNumberError.Text = L.Format("PageNumberOutOfRange", jumpCount);
                PageNumberError.Visibility = Visibility.Visible;
                FocusJumpInput();
                return;
            }
            PageNumberFlyout.Hide();
            if (show == null) GoToPage(number - 1, true);
            else MoveSlide(number - 1);
        }
    }
}
