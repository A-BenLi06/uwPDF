using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private const int PageBackdropBatchSize = 16;
        private static readonly SolidColorBrush PendingPageBrush = new SolidColorBrush(Color.FromArgb(255, 232, 232, 232));
        private PdfViewportAnchor? pendingLayoutAnchor;
        private ulong layoutAnchorToken;
        private uint fitReferencePage;

        private void UpdatePageBackdrops()
        {
            // The compositor can reveal a page before a ViewChanged callback.
            // Give the whole extent page-shaped placeholders without creating
            // a separate XAML control or a bitmap for each unvisited page.
            UpdatePaperBackdrops(PageBackdrops, pageViews.Count, PageBackdropBounds);
        }

        private Rect PageBackdropBounds(int index)
        {
            var page = pageViews[index];
            return new Rect(0, pageTops[index], page.LayoutWidth + 2 * PageBorderThickness,
                page.LayoutHeight + 2 * PageBorderThickness);
        }

        private static void UpdatePaperBackdrops(Canvas layer, int count, Func<int, Rect> bounds)
        {
            for (var start = 0; start < count; start += PageBackdropBatchSize)
            {
                var batchIndex = start / PageBackdropBatchSize;
                Path path;
                if (batchIndex == layer.Children.Count)
                {
                    path = new Path { Data = new GeometryGroup(), Fill = PendingPageBrush };
                    layer.Children.Add(path);
                }
                else path = (Path)layer.Children[batchIndex];

                var top = bounds(start).Y;
                if (Canvas.GetTop(path) != top) Canvas.SetTop(path, top);
                var shapes = ((GeometryGroup)path.Data).Children;
                var end = Math.Min(start + PageBackdropBatchSize, count);
                for (var index = start; index < end; index++)
                {
                    var rect = bounds(index);
                    rect.Y -= top;
                    var offset = index - start;
                    if (offset == shapes.Count) shapes.Add(new RectangleGeometry { Rect = rect });
                    else
                    {
                        var shape = (RectangleGeometry)shapes[offset];
                        if (!shape.Rect.Equals(rect)) shape.Rect = rect;
                    }
                }
            }
        }

        private void CaptureLayoutAnchor()
        {
            // ChangeView would interrupt an active fling or pinch. Geometry may
            // still be corrected, but never pull the user back into an old view.
            if (!IsScrollSettled() || !IsZoomSettled() || scrollActivity.IsDirectManipulationActive)
            {
                pendingLayoutAnchor = null;
                return;
            }
            if (pendingLayoutAnchor != null || pageViews.Count == 0) return;
            var top = DocumentScroller.VerticalOffset / Math.Max(0.01, DocumentScroller.ZoomFactor);
            var index = PageAtOffset(top);
            pendingLayoutAnchor = PdfViewportAnchor.Capture(index, top,
                pageTops[index], pageViews[index].LayoutHeight, PageBorderThickness);
            layoutAnchorToken = activeRenderToken;
        }

        private bool ConfirmPageAspect(PageView view, double aspect)
        {
            if (!(aspect > 0) || double.IsInfinity(aspect)) return false;
            view.AspectKnown = true;
            // Small per-page differences accumulate into a large offset in a
            // long document. The metadata is deterministic; keep its exact ratio.
            if (aspect == view.Aspect) return false;
            CaptureLayoutAnchor();
            view.Aspect = aspect;
            view.LayoutHeight = view.LayoutWidth * aspect;
            return true;
        }

        private void RefreshPageGeometry(PageView view)
        {
            UpdatePageSize(view);
            RebuildPageOffsets();
            WakeRenderer();
        }

        private async Task EnsurePageGeometryAsync(PageView view, ulong token,
            CancellationToken cancellation = default(CancellationToken))
        {
            if(!await TryEnsurePageGeometryAsync(view,token,cancellation)) throw new OperationCanceledException();
        }

        private async Task<bool> TryEnsurePageGeometryAsync(PageView view, ulong token,
            CancellationToken cancellation = default(CancellationToken))
        {
            if(token!=activeRenderToken || cancellation.IsCancellationRequested) return false;
            if(view.AspectKnown) return true;
            // Search cancellation is a normal result, including while waiting
            // for the native renderer. Do not throw from its async continuation.
            await renderGate.WaitAsync();
            try
            {
                if(token!=activeRenderToken || cancellation.IsCancellationRequested || document==null) return false;
                if(view.AspectKnown) return true;
                using(var page=document.GetPage(view.Index))
                {
                    var size=page.Size;
                    if(ConfirmPageAspect(view,size.Width>0 ? size.Height/size.Width : double.NaN)) RefreshPageGeometry(view);
                    if(!view.AspectKnown) throw new InvalidOperationException(L.Get("PageSizeError"));
                }
                return true;
            }
            finally { renderGate.Release(); }
        }

        private void RestoreLayoutAnchor()
        {
            if (pendingLayoutAnchor == null) return;
            if (layoutAnchorToken != activeRenderToken || !IsScrollSettled() ||
                !IsZoomSettled() || scrollActivity.IsDirectManipulationActive)
            {
                pendingLayoutAnchor = null;
                return;
            }
            // Wait for the changed Canvas to finish layout before supplying an
            // offset to ChangeView, which is constrained by ScrollableHeight.
            if (Math.Abs(PageStack.ActualHeight - PageStack.Height) > 0.5) return;
            var anchor = pendingLayoutAnchor.Value;
            pendingLayoutAnchor = null;
            if (anchor.Page >= pageViews.Count) return;
            var top = anchor.Restore(pageTops[anchor.Page], pageViews[anchor.Page].LayoutHeight, PageBorderThickness);
            var offset = Math.Min(DocumentScroller.ScrollableHeight, top * DocumentScroller.ZoomFactor);
            if (Math.Abs(offset - DocumentScroller.VerticalOffset) > 0.5)
                DocumentScroller.ChangeView(null, offset, null, true);
        }

        private PageView GetFitReferencePage()
        {
            return fitReferencePage < pageViews.Count ? pageViews[(int)fitReferencePage] : null;
        }

        private void RefitPreservingPosition()
        {
            var view = GetFitReferencePage();
            if (view == null || scrollActivity.IsDirectManipulationActive || !IsScrollSettled()) return;
            if (!IsZoomSettled())
            {
                ScheduleRelayout();
                return;
            }
            var zoom = FitZoom(view);
            if (Math.Abs(DocumentScroller.ZoomFactor - zoom) <= 0.005f) return;
            var top = DocumentScroller.VerticalOffset / Math.Max(0.01, DocumentScroller.ZoomFactor);
            if (pendingLayoutAnchor != null)
            {
                var anchor = pendingLayoutAnchor.Value;
                top = anchor.Restore(pageTops[anchor.Page], pageViews[anchor.Page].LayoutHeight, PageBorderThickness);
                pendingLayoutAnchor = null;
            }
            UpdatePageCentering();
            MarkZoomChanging();
            RequestZoomChange(0, top * zoom, zoom, true);
        }
    }
}
