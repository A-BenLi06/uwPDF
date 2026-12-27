using System;
using System.Collections.Generic;
using System.Globalization;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private const double ThumbnailRowHeight = 156;
        private const double ThumbnailButtonHeight = 148;
        private const double ThumbnailPreviewHeightLimit = 112;
        private const int ThumbnailRowBuffer = 2;
        private double? nextThumbnailOffset;
        private DateTime thumbnailWheelQuietAt;
        private bool thumbnailGestureActive;

        private void InitializeThumbnailInput()
        {
            ThumbnailScroller.AddHandler(PointerWheelChangedEvent, new PointerEventHandler((sender, args) =>
            {
                thumbnailWheelQuietAt = DateTime.UtcNow.AddMilliseconds(120);
            }), true);
            ThumbnailScroller.DirectManipulationStarted += (sender, args) => thumbnailGestureActive = true;
            ThumbnailScroller.DirectManipulationCompleted += (sender, args) =>
            {
                thumbnailGestureActive = false;
                WakeRenderer();
            };
        }

        private void ResetThumbnails()
        {
            foreach (var item in thumbnailItems.Values) ReleaseThumbnail(item);
            thumbnailItems.Clear();
            selectedThumbIndex = -1;
            nextThumbnailOffset = null;
            thumbnailSettledAt = thumbnailWheelQuietAt = DateTime.MinValue;
            ThumbnailPanel.Children.Clear();
            ThumbnailBackdrops.Children.Clear();
            ThumbnailExtent.Height = 0;
            ThumbnailScroller.ChangeView(null, 0, null, true);
        }

        private void UpdateThumbnailWindow()
        {
            if (document == null || pageViews.Count == 0) return;
            var extent = document.PageCount * ThumbnailRowHeight;
            // Both canvases share the same arrangement, including when the
            // native scroller centers a short list in a taller viewport.
            if (ThumbnailExtent.Height != extent) ThumbnailExtent.Height = extent;
            if (!thumbsRequested)
            {
                nextThumbnailOffset = null;
                if (thumbnailItems.Count == 0) return;
                foreach (var item in thumbnailItems.Values) ReleaseThumbnail(item);
                thumbnailItems.Clear();
                ThumbnailPanel.Children.Clear();
                return;
            }
            EnsureThumbnailBackdrops();
            int first, last, nextFirst, nextLast;
            GetThumbnailRows(ThumbnailScroller.VerticalOffset, ThumbnailRowBuffer, out first, out last);
            nextFirst = first;
            nextLast = last;
            if (nextThumbnailOffset.HasValue)
                GetThumbnailRows(nextThumbnailOffset.Value, ThumbnailRowBuffer, out nextFirst, out nextLast);

            // Keep the current and upcoming row ranges resident through the
            // native view change. A long jump needs only its two endpoints.
            EnsureThumbnailRows(first, last);
            if (nextFirst != first || nextLast != last) EnsureThumbnailRows(nextFirst, nextLast);
            List<int> remove = null;
            foreach (var pair in thumbnailItems)
            {
                if ((pair.Key >= first && pair.Key <= last) || (pair.Key >= nextFirst && pair.Key <= nextLast)) continue;
                if (remove == null) remove = new List<int>();
                remove.Add(pair.Key);
            }
            if (remove != null)
                foreach (var index in remove)
                {
                    var item = thumbnailItems[index];
                    ThumbnailPanel.Children.Remove(item.Button);
                    thumbnailItems.Remove(index);
                    var raster = item.Raster;
                    item.Raster = null;
                    ReleaseThumbnail(item);
                    RetireRaster(raster, true);
                }
            if (selectedThumbIndex < 0) selectedThumbIndex = (int)pageIndex;
            WakeRenderer();
        }

        private void GetThumbnailRows(double offset, int buffer, out int first, out int last)
        {
            var top = offset - ThumbnailExtent.Margin.Top;
            var bottom = top + Math.Max(1, ThumbnailScroller.ViewportHeight);
            var finalRow = pageViews.Count - 1;
            first = Math.Min(finalRow, Math.Max(0, (int)Math.Floor(top / ThumbnailRowHeight) - buffer));
            last = Math.Min(finalRow, Math.Max(first, (int)Math.Floor(bottom / ThumbnailRowHeight) + buffer));
        }

        private void EnsureThumbnailRows(int first, int last)
        {
            for (var i = first; i <= last; i++)
                if (!thumbnailItems.ContainsKey(i)) AddThumbnailPlaceholder(i);
        }

        private void AddThumbnailPlaceholder(int index)
        {
            var image = new Image { Width = ThumbWidth, Height = ThumbnailPreviewHeight(index), Stretch = Stretch.Uniform };
            var card = new Border { Child = image, Background = PageFillBrush,
                BorderBrush = index == (int)pageIndex ? ThumbSelectedBorderBrush : ThumbIdleBorderBrush,
                BorderThickness = new Thickness(1) };
            var number = new TextBlock { Text = (index + 1).ToString(CultureInfo.InvariantCulture),
                FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0),
                Foreground = index == (int)pageIndex ? ThumbSelectedTextBrush : ThumbIdleTextBrush };
            var stack = new StackPanel();
            stack.Children.Add(card);
            stack.Children.Add(number);
            var button = new Button { Content = stack, Tag = (uint)index, Style = (Style)Resources["ThumbCardStyle"],
                Width = ThumbnailExtent.Width, Height = ThumbnailButtonHeight };
            button.Click += ThumbnailButton_Click;
            AutomationProperties.SetName(button, L.Format("ThumbnailAccessible", index + 1));
            Canvas.SetTop(button, index * ThumbnailRowHeight);
            thumbnailItems.Add(index, new ThumbnailItem { Button = button, Card = card, Number = number, Image = image });
            ThumbnailPanel.Children.Add(button);
        }

        private double ThumbnailPreviewHeight(int index)
        {
            return Math.Min(ThumbnailPreviewHeightLimit, ThumbWidth * pageViews[index].Aspect);
        }

        private void EnsureThumbnailBackdrops()
        {
            // These card silhouettes scroll with the extent even when native
            // motion gets ahead of the XAML callbacks that realize numbered rows.
            if (ThumbnailBackdrops.Children.Count == 0)
                UpdatePaperBackdrops(ThumbnailBackdrops, pageViews.Count, ThumbnailBackdropBounds);
        }

        private Rect ThumbnailBackdropBounds(int index)
        {
            var height = ThumbnailPreviewHeight(index);
            var left = (ThumbnailExtent.Width - ThumbWidth) / 2;
            // The card starts inside the button padding and its one-pixel border.
            var top = index * ThumbnailRowHeight + 7;
            return new Rect(left, top, ThumbWidth, height);
        }

        private static void ReleaseThumbnail(ThumbnailItem item)
        {
            item.Image.Source = null;
            if (item.Raster != null) { item.Raster.Dispose(); item.Raster = null; }
            item.IsRendered = false;
        }

        private int FindNextThumbnailIndex()
        {
            if (memoryConstrained || !thumbsRequested) return -1;
            if (thumbnailItems.Count == 0) UpdateThumbnailWindow();
            int first, last;
            GetThumbnailRows(ThumbnailScroller.VerticalOffset, 0, out first, out last);
            var center = first + (last - first) / 2;
            var best = -1; var distance = int.MaxValue;
            foreach (var pair in thumbnailItems)
            {
                if (pair.Value.IsRendered || pair.Value.RenderFailed || !CanRenderThumbnailRow(pair.Key)) continue;
                var d = Math.Abs(pair.Key - center);
                if (d < distance) { best = pair.Key; distance = d; }
            }
            return best;
        }

        private bool IsBrowsingThumbnails()
        {
            return thumbnailGestureActive || DateTime.UtcNow < thumbnailWheelQuietAt ||
                (thumbnailScrollIndicator != null && thumbnailScrollIndicator.IsDragging);
        }

        private bool CanRenderThumbnailRow(int index)
        {
            if (!IsBrowsingThumbnails() && DateTime.UtcNow >= thumbnailSettledAt) return true;
            int first, last;
            GetThumbnailRows(ThumbnailScroller.VerticalOffset, 0, out first, out last);
            return index >= first && index <= last;
        }

        private void ThumbnailScroller_ViewChanging(object sender, ScrollViewerViewChangingEventArgs e)
        {
            if (!thumbsRequested || document == null) return;
            nextThumbnailOffset = e.NextView.VerticalOffset;
            thumbnailSettledAt = DateTime.UtcNow.AddMilliseconds(120);
            UpdateThumbnailWindow();
        }

        private void ThumbnailScroller_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            thumbnailSettledAt = e.IsIntermediate ? DateTime.UtcNow.AddMilliseconds(120) : DateTime.MinValue;
            if (!e.IsIntermediate) nextThumbnailOffset = null;
            UpdateThumbnailWindow();
        }

        private void ThumbnailScroller_SizeChanged(object sender, SizeChangedEventArgs e) { UpdateThumbnailWindow(); }

        private void ThumbnailButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button == null || button.Tag == null) return;
            if (compactLayout && thumbsRequested) CloseThumbnails_Click(sender, e);
            GoToPage((uint)button.Tag);
            if (App.IsXbox) FocusXboxReader();
        }

        private void UpdateThumbnailSelection()
        {
            var target = (int)pageIndex;
            if (target == selectedThumbIndex) return;
            ThumbnailItem previous, current;
            if (thumbnailItems.TryGetValue(selectedThumbIndex, out previous))
            {
                previous.Card.BorderBrush = ThumbIdleBorderBrush;
                previous.Number.Foreground = ThumbIdleTextBrush;
            }
            selectedThumbIndex = target;
            if (thumbnailItems.TryGetValue(target, out current))
            {
                current.Card.BorderBrush = ThumbSelectedBorderBrush;
                current.Number.Foreground = ThumbSelectedTextBrush;
            }
            if (IsScrollSettled()) FollowCurrentThumbnail();
        }

        private void FollowCurrentThumbnail()
        {
            if (thumbsRequested && !IsBrowsingThumbnails())
            {
                var top = pageIndex * ThumbnailRowHeight;
                if (top < ThumbnailScroller.VerticalOffset || top + ThumbnailRowHeight > ThumbnailScroller.VerticalOffset + ThumbnailScroller.ViewportHeight)
                {
                    var target = Math.Min(top, ThumbnailScroller.ScrollableHeight);
                    nextThumbnailOffset = target;
                    UpdateThumbnailWindow();
                    if (!ThumbnailScroller.ChangeView(null, target, null, true))
                    {
                        nextThumbnailOffset = null;
                        UpdateThumbnailWindow();
                    }
                }
            }
        }
    }
}
