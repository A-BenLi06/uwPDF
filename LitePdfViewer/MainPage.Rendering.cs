using System;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        internal void RecoverRenderSurfaces()
        {
            rasterBackend.ResetDevice();
            ClearLostRenderSurfaces();
        }

        private void ClearLostRenderSurfaces()
        {
            ReleaseRetiredRenderSurfaces();
            foreach (var index in new System.Collections.Generic.List<int>(cachedPages))
            {
                var view = pageViews[index];
                if (view.Source is SurfaceImageSource) ReleasePageBitmap(view);
                else if (view.DetailRaster != null && view.DetailRaster.Source is SurfaceImageSource)
                    ReleasePageDetail(view);
            }
            foreach (var item in thumbnailItems.Values)
            {
                ReleaseThumbnail(item);
                item.IsRendered = false;
            }
            ResetRenderFailures();
            WakeRenderer();
        }

        private void ResetRenderFailures()
        {
            // First-draw failures never entered cachedPages. They must also get
            // another attempt after device/memory recovery, rather than stay blank.
            foreach (var view in pageViews)
            {
                view.RenderFailed = false;
                view.DetailFailed = false;
                view.DetailUsesSoftware = false;
            }
            foreach (var item in thumbnailItems.Values) item.RenderFailed = false;
        }
        private void AttachDetailLayer(PageView view)
        {
            // These coordinates describe a physical pixel grid after ScrollViewer zoom.
            // Rounding before the zoom magnifies fractions into multiple screen pixels.
            view.DetailLayer = new Canvas { IsHitTestVisible = false, UseLayoutRounding = false };
            view.DetailImage = new Image
            {
                Stretch = Stretch.Fill,
                IsHitTestVisible = false,
                UseLayoutRounding = false
            };
            view.DetailLayer.Children.Add(view.DetailImage);
            // Keep PDF detail below highlights, ink, and the selection overlay.
            view.Host.Children.Insert(1, view.DetailLayer);
            UpdateDetailLayer(view);
        }

        private static void UpdateDetailLayer(PageView view)
        {
            if (view.DetailLayer == null) return;
            view.DetailLayer.Width = view.LayoutWidth;
            view.DetailLayer.Height = view.LayoutHeight;
            var region = view.DetailPlan.Region;
            view.DetailImage.Width = region.Width;
            view.DetailImage.Height = region.Height;
            Canvas.SetLeft(view.DetailImage, region.X);
            Canvas.SetTop(view.DetailImage, region.Y);
            view.DetailImage.Source = view.DetailRaster == null ? null : view.DetailRaster.Source;
        }

        private PdfRasterRegion VisiblePageRegion(PageView view, double padding)
        {
            var zoom = Math.Max(0.01, DocumentScroller.ZoomFactor);
            var viewportWidth = DocumentScroller.ViewportWidth;
            var viewportHeight = DocumentScroller.ViewportHeight;
            var left = PdfRasterQuality.ViewportOrigin(DocumentScroller.HorizontalOffset, PageStack.Width,
                viewportWidth, zoom) - PageBorderThickness;
            var top = PdfRasterQuality.ViewportOrigin(DocumentScroller.VerticalOffset, PageStack.Height,
                viewportHeight, zoom) - pageTops[(int)view.Index] - PageBorderThickness;
            var right = Math.Min(view.LayoutWidth, left + viewportWidth / zoom + padding);
            var bottom = Math.Min(view.LayoutHeight, top + viewportHeight / zoom + padding);
            left = Math.Max(0, left - padding);
            top = Math.Max(0, top - padding);
            return new PdfRasterRegion(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        }

        private long DetailAllocationBudget(PageView view, PdfRasterRegion visible)
        {
            int first, last;
            GetVisiblePageRange(out first, out last);
            var area = 0.0;
            long overviewBytes = 0;
            for (var i = first; i <= last && i < pageViews.Count; i++)
            {
                var page = pageViews[i];
                var region = i == view.Index ? visible : VisiblePageRegion(page, 0);
                area += region.Width * region.Height;
                if (page.Raster != null) overviewBytes += page.Raster.Bytes;
            }

            if (area <= 0) return 0;
            // Keep room for both the displayed patch and its replacement. Split
            // that space by the area actually onscreen, including partial pages.
            return (long)(Math.Max(0, activeBitmapCacheBudget - overviewBytes) *
                0.5 * visible.Width * visible.Height / area);
        }

        private PdfRasterDetailPlan GetDetailPlan(PageView view, PdfRasterRegion visible, double density,
            long allocationBytes)
        {
            // Use more of the pixel budget on the native path, which retains only
            // a GPU surface. The software fallback is bounded independently.
            var bytesPerPixel = view.Source is SurfaceImageSource && !view.DetailUsesSoftware ? 4 : 8;
            var runway = Math.Min(256, Math.Max(96, DocumentScroller.ViewportHeight * 0.25));
            var padded = VisiblePageRegion(view, runway / DocumentScroller.ZoomFactor);
            return PdfRasterQuality.PlanDetail(visible, padded, view.LayoutWidth, view.LayoutHeight,
                density, allocationBytes / bytesPerPixel);
        }

        private Point PageDeviceOrigin(PageView view)
        {
            var origin = view.Host.TransformToVisual(null).TransformPoint(new Point());
            return new Point(origin.X * dpiScale, origin.Y * dpiScale);
        }

        private PdfRasterDetailPlan SelectDetailPlan(PageView view, PdfRasterRegion visible, double density,
            long budget, out bool screenAligned, out Point origin)
        {
            screenAligned = false;
            origin = new Point();
            var zoom = DocumentScroller.ZoomFactor;
            if (PdfRasterQuality.IsReadingZoom(zoom))
            {
                // At 100%, the ordinary layout-rounded overview already maps
                // display-sized pixels directly. No optically scaled crop is needed.
                if (Math.Abs(zoom - 1) < 0.0001 && !PdfRasterQuality.NeedsReadingRaster(
                    view.Raster.PixelWidth, view.Raster.PixelHeight, density * view.LayoutWidth, view.Aspect))
                    return default(PdfRasterDetailPlan);
                origin = PageDeviceOrigin(view);

                var bytesPerPixel = view.Source is SurfaceImageSource && !view.DetailUsesSoftware ? 4 : 8;
                var runway = Math.Min(256, Math.Max(96, DocumentScroller.ViewportHeight * 0.25));
                var preferred = VisiblePageRegion(view, runway / DocumentScroller.ZoomFactor);
                var plan = PdfRasterQuality.PlanReadingDetail(visible, preferred, view.LayoutWidth,
                    view.LayoutHeight, density, budget / bytesPerPixel, origin.X, origin.Y);
                if (!plan.IsEmpty)
                {
                    screenAligned = true;
                    return plan;
                }
            }

            return view.RenderedWidth >= density * view.LayoutWidth - 1
                ? default(PdfRasterDetailPlan)
                : GetDetailPlan(view, visible, density, budget);
        }

        private PageView FindNextDetailPage()
        {
            if (memoryConstrained || !IsScrollSettled() || !IsZoomSettled()) return null;
            var density = DocumentScroller.ZoomFactor * dpiScale;
            int first, last;
            GetVisiblePageRange(out first, out last);
            for (var i = first; i <= last && i < pageViews.Count; i++)
            {
                var view = pageViews[i];
                if (!view.IsRendered || !view.IsRealized) continue;
                var visible = VisiblePageRegion(view, 0);
                if (visible.IsEmpty) continue;
                var budget = DetailAllocationBudget(view, visible);
                bool screenAligned;
                Point origin;
                var plan = SelectDetailPlan(view, visible, density, budget, out screenAligned, out origin);
                if (plan.IsEmpty || (!screenAligned && plan.Density <= view.RenderedWidth / view.LayoutWidth))
                {
                    ReleasePageDetail(view);
                    continue;
                }

                var previous = view.DetailPlan;
                // Compare the actual scale of the cached crop with achievable
                // resolution. Budget recovery and modest DPI/zoom changes refine it.
                if (view.DetailFailed) continue;
                var matchesDensity = screenAligned
                    ? PdfRasterQuality.MatchesDeviceGrid(previous, density, origin.X, origin.Y, PdfRasterQuality.ReadingDetailSamples)
                    : previous.Density >= plan.Density * 0.98;
                if (view.DetailRaster == null || view.DetailRaster.Bytes > budget ||
                    !previous.Covers(visible, density) || !matchesDensity)
                    return view;
            }
            return null;
        }

        private async Task RenderPageDetailAsync(PageView view, ulong token)
        {
            PdfPageRaster pending = null;
            await renderGate.WaitAsync();
            try
            {
                if (memoryConstrained || !PageStillWanted(view.Index, token) || !view.IsRealized ||
                    !IsScrollSettled() || !IsZoomSettled()) return;
                var visible = VisiblePageRegion(view, 0);
                if (visible.IsEmpty) return;
                var density = DocumentScroller.ZoomFactor * dpiScale;
                var layoutWidth = view.LayoutWidth;
                var layoutHeight = view.LayoutHeight;
                var budget = DetailAllocationBudget(view, visible);
                if (!view.IsRendered || view.Raster == null) return;
                bool screenAligned;
                Point origin;
                var plan = SelectDetailPlan(view, visible, density, budget, out screenAligned, out origin);
                if (plan.IsEmpty || (!screenAligned && plan.Density <= view.RenderedWidth / layoutWidth)) return;
                var region = plan.Region;
                var reserve = Math.Min(budget, (long)plan.PixelWidth * plan.PixelHeight * 8);
                TrimBitmapCache(view, view.BitmapBytes + reserve);
                using (var page = document.GetPage(view.Index))
                {
                    var size = page.Size;
                    var xScale = size.Width / layoutWidth;
                    var yScale = size.Height / layoutHeight;
                    var source = new Rect(region.X * xScale, region.Y * yScale,
                        region.Width * xScale, region.Height * yScale);
                    pending = await rasterBackend.RenderAsync(page, plan.PixelWidth, plan.PixelHeight, source,
                        Math.Max(1, budget / 8));
                }
                if (memoryConstrained || !PageStillWanted(view.Index, token) || !view.IsRealized ||
                    !IsScrollSettled() || !IsZoomSettled() ||
                    Math.Abs(density - DocumentScroller.ZoomFactor * dpiScale) > 0.001 ||
                    layoutWidth != view.LayoutWidth || layoutHeight != view.LayoutHeight) return;

                var currentVisible = VisiblePageRegion(view, 0);
                if (!plan.Covers(currentVisible, density) ||
                    pending.Bytes > DetailAllocationBudget(view, currentVisible)) return;

                view.DetailUsesSoftware = !(pending.Source is SurfaceImageSource);
                var rendered = new PdfRasterDetailPlan(region, pending.PixelWidth, pending.PixelHeight);
                if (screenAligned)
                {
                    origin = PageDeviceOrigin(view);
                    if (!PdfRasterQuality.MatchesDeviceGrid(rendered, density, origin.X, origin.Y,
                        PdfRasterQuality.ReadingDetailSamples)) return;
                }
                else if (rendered.Density <= view.RenderedWidth / layoutWidth) return;
                var previousRaster = view.DetailRaster;
                var previousBytes = previousRaster == null ? 0 : previousRaster.Bytes;
                // The old crop counts until its presentation grace period ends.
                TrimBitmapCache(view, view.BitmapBytes + pending.Bytes);
                view.DetailRaster = pending;
                view.DetailPlan = rendered;
                view.BitmapBytes += pending.Bytes - previousBytes;
                cachedBitmapBytes += pending.Bytes - previousBytes;
                pending = null;
                UpdateDetailLayer(view);
                RetireRaster(previousRaster, true);
            }
            finally
            {
                if (pending != null) pending.Dispose();
                renderGate.Release();
            }
        }

        private void ReleasePageDetail(PageView view)
        {
            if (view.DetailImage != null) view.DetailImage.Source = null;
            if (view.DetailRaster == null) return;
            cachedBitmapBytes -= view.DetailRaster.Bytes;
            view.BitmapBytes -= view.DetailRaster.Bytes;
            view.DetailRaster.Dispose();
            view.DetailRaster = null;
            view.DetailPlan = new PdfRasterDetailPlan();
        }

        private void WakeRenderer()
        {
            if (renderWakeQueued) return;
            renderWakeQueued = true;
            // Run after the input/layout callback has finished. Completing a TCS
            // inline can otherwise re-enter the scheduler halfway through a jump.
            var ignored = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                renderWakeQueued = false;
                var previous = renderWake;
                renderWake = new TaskCompletionSource<bool>();
                previous.TrySetResult(true);
            });
        }

        private void RetireRaster(PdfPageRaster raster, bool wasAttached)
        {
            if (raster == null) return;
            if (!wasAttached || !Windows.UI.Xaml.Window.Current.Visible) { raster.Dispose(); return; }
            retiredRasters.Retire(raster, raster.Bytes);
            if (!retirementRenderingSubscribed && retiredRasters.HasPending)
            {
                retirementRenderingSubscribed = true;
                CompositionTarget.Rendering += RetiredRaster_Rendering;
            }
        }

        private void RetiredRaster_Rendering(object sender, object args)
        {
            var frame = args as RenderingEventArgs;
            if (frame != null) retiredRasters.AdvanceFrame(frame.RenderingTime);
            if (!retiredRasters.HasPending) ReleaseRetiredRenderSurfaces();
        }

        internal void ReleaseRetiredRenderSurfaces()
        {
            if (retirementRenderingSubscribed)
            {
                CompositionTarget.Rendering -= RetiredRaster_Rendering;
                retirementRenderingSubscribed = false;
            }
            retiredRasters.Clear();
        }

        private async Task WaitForRenderWorkAsync(int milliseconds = 0)
        {
            var wake = renderWake.Task;
            if (milliseconds > 0) await Task.WhenAny(wake, Task.Delay(milliseconds));
            else await wake;
        }

        private bool IsScrollSettled()
        {
            return (documentScrollIndicator == null || !documentScrollIndicator.IsDragging) &&
                scrollActivity.IsSettled(DateTime.UtcNow);
        }

        private void RestoreVisiblePages()
        {
            int first, last;
            GetVisiblePageRange(out first, out last);
            // A prefetched raster needs a presenter before native scrolling
            // exposes it. Keep one ready page on each side for short reversals.
            var margin = memoryConstrained ? 0 : PageRealizationMargin;
            for (var i = Math.Max(0, first - margin); i <= last + margin && i < pageViews.Count; i++)
            {
                var view = pageViews[i];
                if (view.Source == null) continue;
                if (!view.IsRealized) RealizePage(view);
                if (!App.IsXbox && i >= first && i <= last && !view.InkLoaded && !view.IsLoadingInk)
                {
                    var ignored = RestoreVisibleInkAsync(view, activeRenderToken);
                }
            }
        }

        private void AttachCachedPagesForNextView(ScrollViewerView next)
        {
            if (document == null || memoryConstrained || pageViews.Count == 0 || pageTops.Length != pageViews.Count ||
                Math.Abs(next.ZoomFactor - DocumentScroller.ZoomFactor) > 0.001f) return;

            // Attach cached content before the native viewport exposes it.
            // Cold pages keep their geometry's backdrop until their first raster.
            var zoom = Math.Max(0.01, next.ZoomFactor);
            var top = next.VerticalOffset / zoom;
            var bottom = top + Math.Max(1, DocumentScroller.ViewportHeight) / zoom;
            var first = PageAtOffset(top);
            var last = PageAtOffset(bottom);
            for (var i = first; i <= last; i++)
            {
                var view = pageViews[i];
                if (view.Source != null && !view.IsRealized) RealizePage(view);
            }
        }

        private async Task RestoreVisibleInkAsync(PageView view, ulong token)
        {
            try { await LoadInkAsync(view); }
            catch (Exception ex)
            {
                if (token == activeRenderToken)
                    System.Diagnostics.Debug.WriteLine("Annotation load failed: " + ex.Message);
            }
        }

        private int PageAtOffset(double offset)
        {
            int lo = 0, hi = pageViews.Count - 1;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (pageTops[mid] + pageViews[mid].LayoutHeight + 2 * PageBorderThickness < offset) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        private void GetVisiblePageRange(out int first, out int last)
        {
            first = last = 0;
            if (pageViews.Count == 0 || pageTops.Length != pageViews.Count) return;
            var zoom = Math.Max(0.01, DocumentScroller.ZoomFactor);
            var viewportHeight = Math.Max(1, DocumentScroller.ViewportHeight);
            var top = PdfRasterQuality.ViewportOrigin(DocumentScroller.VerticalOffset, PageStack.Height,
                viewportHeight, zoom);
            first = PageAtOffset(top);
            last = PageAtOffset(top + viewportHeight / zoom);
        }

        private bool PageStillWanted(uint index, ulong token)
        {
            if (token != activeRenderToken || document == null || index >= pageViews.Count) return false;
            int first, last;
            GetVisiblePageRange(out first, out last);
            return index >= Math.Max(0, first - RenderWindow) && index <= last + RenderWindow;
        }

        private PageView FindNextTextPage()
        {
            if (textWorkerBusy) return null;
            int first, last;
            GetVisiblePageRange(out first, out last);
            for (var i = first; i <= last && i < pageViews.Count; i++)
            {
                var view = pageViews[i];
                if (view.IsRealized && view.IsRendered && view.Glyphs == null && !view.TextFailed) return view;
            }
            return null;
        }

        private async Task RunTextWorkAsync(PageView view, ulong token)
        {
            textWorkerBusy = true;
            try { await EnsurePageTextAsync(view, token); }
            finally
            {
                if (token == activeRenderToken) { textWorkerBusy = false; WakeRenderer(); }
            }
        }

        private void TrimBitmapCache(PageView incoming, long bytes)
        {
            int first, last;
            GetVisiblePageRange(out first, out last);
            var replacedBytes = incoming == null ? 0 : incoming.BitmapBytes;
            while (cachedBitmapBytes + retiredRasters.Bytes - replacedBytes + bytes > activeBitmapCacheBudget)
            {
                PageView victim = null;
                var farthest = -1;
                foreach (var index in cachedPages)
                {
                    var view = pageViews[index];
                    if (view == incoming || view.Source == null || (index >= first && index <= last)) continue;
                    var distance = Math.Abs(index - (int)pageIndex);
                    if (distance > farthest) { farthest = distance; victim = view; }
                }
                if (victim == null) break;
                ReleasePageBitmap(victim);
            }
        }
    }
}
