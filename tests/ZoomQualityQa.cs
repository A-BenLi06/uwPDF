using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        public async void RunZoomQualityQa(bool runHeavy)
        {
            var folder=await ApplicationData.Current.LocalFolder.GetFolderAsync("zoom-quality-qa");
            var report=new System.Text.StringBuilder();
            try
            {
                await LoadDocumentAsync(await folder.GetFileAsync("source.pdf"));
                await Task.Delay(1200);
                QaZoomAssert(!fitPageToViewport && Math.Abs(DocumentScroller.ZoomFactor-1)<.005 && ZoomLabel.Text=="100%",
                    "Opening inherited whole-page fit instead of the readable 100% default");
                var view=pageViews[0];
                await QaWaitForReadingRasterAsync(view);
                var expected=QaRenderTargetWidth(view);
                report.AppendLine("Default: zoom="+DocumentScroller.ZoomFactor+", DPI="+dpiScale+", raster="+view.RenderedWidth+", target="+expected+", pixels="+view.RenderedWidth*view.RenderedWidth*view.Aspect);
                QaZoomAssert(view.RenderedWidth > 768,"Default resolution did not improve over the old initial preview");
                QaZoomAssert(view.RenderedWidth*view.RenderedWidth*view.Aspect <= RenderPixelBudget(view)+4000,"Default raster exceeded pixel budget");
                await QaZoomBitmapAsync(MainChrome,folder,"default-sharp.png");
                PdfPageRaster comparison=null;
                try
                {
                    var oldWidth=Math.Min(768,view.LayoutWidth*dpiScale*DocumentScroller.ZoomFactor);
                    using(var page=document.GetPage(0)) comparison=await rasterBackend.RenderAsync(page,(uint)oldWidth,(uint)(oldWidth*view.Aspect),new Rect());
                    view.Image.Source=comparison.Source;
                    await QaZoomBitmapAsync(MainChrome,folder,"default-preview-before.png");
                }
                finally { view.Image.Source=view.Source; if(comparison!=null) comparison.Dispose(); }
                report.AppendLine("PASS: default viewport uses the display pixel size and refines the low-resolution preview within budget.");
                foreach (var readingZoom in new[] { .8f, 1.25f, 1.5f, 1.0f, .8f })
                {
                    SetZoom(readingZoom, false);
                    await QaWaitForReadingRasterAsync(view);
                    report.AppendLine("Reading raster at " + (readingZoom * 100) + "%: " +
                        view.Raster.PixelWidth + "x" + view.Raster.PixelHeight);
                }
                report.AppendLine("PASS: ordinary zoom-in and zoom-out replace resampled cached rasters.");

                foreach(var previous in new[]{.64f,.91f})
                {
                    SetZoom(previous,false); await Task.Delay(150);
                    await LoadDocumentAsync(await folder.GetFileAsync("source.pdf")); await Task.Delay(450);
                    QaZoomAssert(!fitPageToViewport && Math.Abs(DocumentScroller.ZoomFactor-1)<.005 && DocumentScroller.VerticalOffset<1,
                        "Opening from "+previous+" failed to start directly at 100%");
                    ScheduleRelayout(); await Task.Delay(450);
                    QaZoomAssert(Math.Abs(DocumentScroller.ZoomFactor-1)<.005,"Late window/layout work changed initial zoom");
                }
                view=pageViews[0];
                report.AppendLine("PASS: native opens from previous 64/91% reset to 100%, begin at page top and stay there through deferred window/layout updates.");

                // A 768-pixel startup image used to be kept at a 900-pixel
                // settled target because the 30% refinement threshold missed it.
                SetZoom((float)(900 / (view.LayoutWidth*dpiScale)),false);
                await QaWaitForReadingRasterAsync(view);
                QaZoomAssert(Math.Abs(view.RenderedWidth - 900) <= 1,"Moderately sharper target retained a differently sized raster.");
                report.AppendLine("PASS: native settled 900-pixel target upgrades the former 768-pixel preview.");

                // No XAML PointerPressed: native view changes emulate the event
                // sequence used by a precision touchpad, without input injection.
                fitPageToViewport=true; programmaticZoomTarget=null;
                DocumentScroller.ChangeView(null,null,1.25f,false);
                await Task.Delay(1100); ScheduleRelayout(); await Task.Delay(700);
                QaZoomAssert(!fitPageToViewport && Math.Abs(DocumentScroller.ZoomFactor-1.25f)<.005,"Pointerless native zoom snapped back to fit");
                report.AppendLine("PASS: pointerless native zoom leaves fit and remains at 125% through final view events and delayed layout.");

                FitToWindow(true); await Task.Delay(900);
                QaZoomAssert(fitPageToViewport && Math.Abs(DocumentScroller.ZoomFactor-FitZoom(GetFitReferencePage(),false))<.005,"Programmatic fit was mistaken for native user input");
                SetZoom(1,false); await Task.Delay(400);
                ZoomSlider.Value=80; ZoomInButton_Click(null,null);
                await Task.Delay(1000);
                QaZoomAssert(Math.Abs(DocumentScroller.ZoomFactor-1.25f)<.005 && pendingSliderZoom==null,"Stale slider work reset a newer zoom button request");
                SetZoom(1,false); await Task.Delay(400);
                ZoomSlider.Value=80; FitToWindow(true); await Task.Delay(1000);
                QaZoomAssert(fitPageToViewport && Math.Abs(DocumentScroller.ZoomFactor-FitZoom(GetFitReferencePage(),false))<.005,"Stale slider work reset an explicit fit");
                report.AppendLine("PASS: native programmatic fit preserved; pending slider values cannot override zoom buttons or fit.");

                foreach(var target in new[]{.64f,.8f,1f,1.25f,1.6f,2f})
                {
                    SetZoom(target,true); await Task.Delay(1000);
                    QaZoomAssert(!fitPageToViewport && Math.Abs(DocumentScroller.ZoomFactor-target)<.005,"Manual zoom reverted at "+target);
                }
                await QaWaitForZoomDetailAsync(view);
                QaCheckZoomDetail(view, report, "200% at current display scale");
                SetZoom(2,true); await Task.Delay(35); SetZoom(.8f,true); await Task.Delay(35); FitToWindow(true); await Task.Delay(1100);
                QaZoomAssert(fitPageToViewport && Math.Abs(DocumentScroller.ZoomFactor-FitZoom(GetFitReferencePage(),false))<.005,"Rapid retarget followed by fit lost its final request");
                report.AppendLine("PASS: native animated 64/80/100/125/160/200% zoom and rapid retargeting settle at the requested view.");
                var usage100 = Windows.System.MemoryManager.AppMemoryUsage;
                ulong peak400 = usage100;
                var memorySampler = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
                memorySampler.Tick += (sender,args) => { peak400 = Math.Max(peak400,Windows.System.MemoryManager.AppMemoryUsage); };
                memorySampler.Start();
                try
                {
                    SetZoom(4,true); await Task.Delay(1500);
                    await QaWaitForZoomDetailAsync(view);
                    QaZoomAssert(view.RenderedWidth<=1025,"400% retained a full-page high-resolution raster");
                    QaCheckZoomDetail(view, report, "400% at current display scale");
                    var requests=rasterBackend.RenderRequestCount;
                    await Task.Delay(1000);
                    QaZoomAssert(rasterBackend.RenderRequestCount==requests,"Idle high zoom repeatedly renders capped resolution");

                    var realDpi = dpiScale;
                    try
                    {
                        RefreshDisplayScale(realDpi * 1.125);
                        await QaWaitForZoomDetailAsync(view);
                        QaZoomAssert(Math.Abs(DocumentScroller.ZoomFactor - 4) < .005,
                            "The injected display-scale increase changed the requested zoom.");
                        QaCheckZoomDetail(view, report, "400% after an injected 12.5% display-scale increase");
                    }
                    finally { RefreshDisplayScale(realDpi); }
                    await QaWaitForZoomDetailAsync(view);

                    var scrollRequests = rasterBackend.RenderRequestCount;
                    for(var i=0;i<8;i++)
                    {
                        DocumentScroller.ChangeView(null,Math.Min(DocumentScroller.ScrollableHeight,i*110),null,false);
                        await Task.Delay(220);
                    }
                    await Task.Delay(900);
                    await QaWaitForZoomDetailAsync(view);
                    QaCheckZoomDetail(view, report, "400% after vertical panning");
                    QaZoomAssert(cachedBitmapBytes+retiredRasters.Bytes<=activeBitmapCacheBudget,"400% exceeds retained raster budget");
                    var afterScrollRequests=rasterBackend.RenderRequestCount;
                    await Task.Delay(900);
                    QaZoomAssert(rasterBackend.RenderRequestCount==afterScrollRequests,"Settled scroll entered a redraw loop");
                    report.AppendLine("400%: usage-before="+usage100+", usage-settled="+Windows.System.MemoryManager.AppMemoryUsage+", peak="+peak400+", overview="+view.RenderedWidth+", raster-bytes="+cachedBitmapBytes+", scroll-renders="+(afterScrollRequests-scrollRequests));
                    await QaCheckViewportResizeAsync(view, report);
                }
                finally { memorySampler.Stop(); }
                FitToWindow(true); await Task.Delay(900);
                report.AppendLine("After fit: usage="+Windows.System.MemoryManager.AppMemoryUsage+", raster-bytes="+cachedBitmapBytes);
                report.AppendLine("PASS: native 400% uses bounded overview/detail, no idle redraw loop, scroll allocations stay within raster budget.");

                var originalDpi=dpiScale; var originalZoom=DocumentScroller.ZoomFactor;
                RefreshDisplayScale(originalDpi*1.5); await Task.Delay(900);
                expected=QaRenderTargetWidth(view);
                for(var i=0;i<100 && view.NeedsRender(expected);i++) await Task.Delay(40);
                QaZoomAssert(!view.NeedsRender(expected) && Math.Abs(DocumentScroller.ZoomFactor-originalZoom)<.005,"DPI change failed to refine without changing zoom");
                RefreshDisplayScale(originalDpi);
                report.AppendLine("PASS: display scale update rerenders to the new device-pixel target while preserving zoom.");
                var openingFrames=new List<float>();
                EventHandler<object> openingFrame=(sender,args)=>
                {
                    if(currentFile!=null && currentFile.Name=="navigation.pdf" && document!=null && pageViews.Count>0 && pageViews[0].IsRendered)
                        openingFrames.Add(DocumentScroller.ZoomFactor);
                };
                Windows.UI.Xaml.Media.CompositionTarget.Rendering+=openingFrame;
                try { await LoadDocumentAsync(await folder.GetFileAsync("navigation.pdf")); await Task.Delay(800); }
                finally { Windows.UI.Xaml.Media.CompositionTarget.Rendering-=openingFrame; }
                QaZoomAssert(!fitPageToViewport && Math.Abs(DocumentScroller.ZoomFactor-1)<.005,"New document did not reset a previous fit: zoom="+
                    DocumentScroller.ZoomFactor+", fit="+fitPageToViewport+", document="+(document!=null)+", title="+FileNameText.Text);
                QaZoomAssert(openingFrames.Count>0 && openingFrames.TrueForAll(z=>Math.Abs(z-1)<.005),
                    "Visible new-document frames flashed an old zoom: "+string.Join(",",openingFrames));
                report.AppendLine("PASS: native composition frames of the newly rendered PDF remain at 100% while opening from fit.");
                FitToWindow(false); await Task.Delay(350);
                var navigationFrames=0;
                EventHandler<ScrollViewerViewChangedEventArgs> navigationChanged=(sender,args)=> { if(args.IsIntermediate) navigationFrames++; };
                DocumentScroller.ViewChanged+=navigationChanged;
                try
                {
                    // Start with a cold target so renderer work competes with the
                    // animation, then traverse a differently sized page and back.
                    foreach(var targetPage in new uint[]{2,1,0})
                    {
                        navigationFrames=0;
                        GoToPage(targetPage);
                        await Task.Delay(1300);
                        QaZoomAssert(navigationFrames>0,"Fit-page navigation lost native intermediate frames");
                        QaZoomAssert(Math.Abs(DocumentScroller.VerticalOffset-Math.Min(DocumentScroller.ScrollableHeight,TopOfPage(targetPage,DocumentScroller.ZoomFactor)))<2,
                            "Animated navigation did not reach requested page");
                    }
                }
                finally { DocumentScroller.ViewChanged-=navigationChanged; }
                report.AppendLine("PASS: cold-page fit navigation emits native animation frames through mixed page sizes.");
                if(runHeavy)
                {
                    await LoadDocumentAsync(await folder.GetFileAsync("performance.pdf"));
                    await Task.Delay(900);
                    // Exercise native InkCanvas as well as raster surfaces at
                    // 400%, on the image-heavy document used by the benchmark.
                    ActivatePenInput();
                    var inkView=pageViews[0]; await LoadInkAsync(inkView);
                    var inkBuilder=new Windows.UI.Input.Inking.InkStrokeBuilder();
                    inkView.Strokes.AddStroke(inkBuilder.CreateStroke(new[]{new Point(90,140),new Point(220,180)}));
                    var heavyBefore=Windows.System.MemoryManager.AppMemoryUsage;
                    var heavyOverviewBefore = inkView.RenderedWidth;
                    SetZoom(4,true); await Task.Delay(1800);
                    await QaWaitForZoomDetailAsync(inkView);
                    QaCheckZoomDetail(inkView, report, "Image-heavy page with ink at 400%");
                    var heavy400=Windows.System.MemoryManager.AppMemoryUsage;
                    var overviewTarget = QaRenderTargetWidth(inkView);
                    report.AppendLine("Image-heavy 400% overview width: " + heavyOverviewBefore + " → " + inkView.RenderedWidth +
                        ", target=" + overviewTarget + ", cached bytes=" + cachedBitmapBytes +
                        ", retired bytes=" + retiredRasters.Bytes + ", budget=" + activeBitmapCacheBudget);
                    // A sharper overview from the previous zoom can stay attached within the cache budget.
                    QaZoomAssert(inkView.RenderedWidth <= overviewTarget * 1.3 + 1,
                        "Heavy 400% ink view retained an overview above its replacement threshold.");
                    QaZoomAssert(cachedBitmapBytes + retiredRasters.Bytes <= activeBitmapCacheBudget,
                        "Heavy 400% ink view exceeded the total retained-raster budget.");
                    var heavyRequests=rasterBackend.RenderRequestCount;
                    await Task.Delay(1200);
                    QaZoomAssert(rasterBackend.RenderRequestCount==heavyRequests,"Heavy document continually redraws at rest");
                    SetInkTool(InkTool.None); FitToWindow(true); await Task.Delay(800);
                    var heavyFrames=0;
                    EventHandler<ScrollViewerViewChangedEventArgs> heavyChanged=(sender,args)=> { if(args.IsIntermediate) heavyFrames++; };
                    DocumentScroller.ViewChanged+=heavyChanged;
                    try { GoToPage(3); await Task.Delay(1700); }
                    finally { DocumentScroller.ViewChanged-=heavyChanged; }
                    QaZoomAssert(heavyFrames>0,"Image-heavy cold page jump lost all animation frames");
                    QaZoomAssert(realizedPages.Count<10,"High-zoom navigation accumulated InkCanvas controls");
                    report.AppendLine("Heavy PDF: pages="+pageViews.Count+", usage-before="+heavyBefore+", usage-400-pen="+heavy400+", usage-after-fit="+Windows.System.MemoryManager.AppMemoryUsage+", raster-bytes="+cachedBitmapBytes+", navigation-frames="+heavyFrames);
                    report.AppendLine("PASS: image-heavy PDF with ink at 400%, stable idle render count and cold-page native animation.");
                }
                report.AppendLine("PASS: zoom and raster quality QA completed. Physical precision-touchpad operation still requires device acceptance.");
            }
            catch(Exception ex) { report.AppendLine("FAIL: "+ex); }
            await FileIO.WriteTextAsync(await folder.CreateFileAsync("report.txt",CreationCollisionOption.ReplaceExisting),report.ToString());
        }

        private double QaRenderTargetWidth(PageView view)
        {
            bool matchesDisplay;
            return ComputeRenderTargetWidth(view, out matchesDisplay);
        }

        private async Task QaWaitForReadingRasterAsync(PageView view)
        {
            for (var i = 0; i < 140; i++)
            {
                bool matchesDisplay;
                var target = ComputeRenderTargetWidth(view, out matchesDisplay);
                if (matchesDisplay && IsZoomSettled() && IsScrollSettled() && view.IsRendered &&
                    !PdfRasterQuality.NeedsReadingRaster(view.Raster.PixelWidth, view.Raster.PixelHeight, target, view.Aspect))
                    return;

                await Task.Delay(50);
            }
            throw new TimeoutException("No display-sized reading raster at " + (DocumentScroller.ZoomFactor * 100) + "%.");
        }

        private async Task QaWaitForZoomDetailAsync(PageView view)
        {
            for (var i = 0; i < 140; i++)
            {
                var visible = VisiblePageRegion(view, 0);
                var density = DocumentScroller.ZoomFactor * dpiScale;
                var budget = DetailAllocationBudget(view, visible);
                var target = GetDetailPlan(view, visible, density, budget);
                if (IsZoomSettled() && IsScrollSettled() && !view.NeedsRender(QaRenderTargetWidth(view)) &&
                    view.DetailRaster != null && view.DetailRaster.Bytes <= budget && !target.IsEmpty &&
                    view.DetailPlan.Covers(visible, density) && view.DetailPlan.Density >= target.Density * 0.98)
                {
                    // Let the installed detail image finish its XAML measure/arrange pass.
                    await Task.Delay(50);
                    return;
                }
                await Task.Delay(50);
            }
            throw new TimeoutException("No settled detail raster for page " + (view.Index + 1) +
                " at " + (DocumentScroller.ZoomFactor * 100) + "% and device scale " + dpiScale +
                ". Retained density=" + view.DetailPlan.Density + ", cache bytes=" + cachedBitmapBytes + "/" + activeBitmapCacheBudget + ".");
        }

        private async Task QaCheckViewportResizeAsync(PageView page, System.Text.StringBuilder report)
        {
            var window = Window.Current.Bounds;
            var originalSize = new Size(window.Width, window.Height);
            var originalOffset = DocumentScroller.HorizontalOffset;
            var originalWidth = DocumentScroller.ViewportWidth;
            var appView = Windows.UI.ViewManagement.ApplicationView.GetForCurrentView();
            var narrowWidth = Math.Max(520, originalSize.Width - 360);
            if (originalSize.Width - narrowWidth < 100 || !appView.TryResizeView(new Size(narrowWidth, originalSize.Height)))
            {
                report.AppendLine("SKIP: Windows did not allow a sufficiently narrower test window.");
                return;
            }

            try
            {
                for (var i = 0; i < 40 && DocumentScroller.ViewportWidth >= originalWidth - 20; i++) await Task.Delay(50);
                var narrowViewport = DocumentScroller.ViewportWidth;
                QaZoomAssert(narrowViewport < originalWidth - 20, "The accepted narrow resize did not reduce the viewport.");

                // Move beyond the previous wide crop so the narrow window installs its own patch.
                DocumentScroller.ChangeView(0, null, null, true);
                await QaWaitForZoomDetailAsync(page);
                var narrowPlan = page.DetailPlan;
                var viewChanges = 0;
                EventHandler<ScrollViewerViewChangedEventArgs> changed = (sender, args) => viewChanges++;
                DocumentScroller.ViewChanged += changed;
                try
                {
                    if (!appView.TryResizeView(originalSize))
                    {
                        report.AppendLine("SKIP: Windows did not allow restoring the original test window width.");
                        return;
                    }

                    for (var i = 0; i < 40 && DocumentScroller.ViewportWidth <= narrowViewport + 20; i++) await Task.Delay(50);
                    var widerViewport = DocumentScroller.ViewportWidth;
                    QaZoomAssert(widerViewport > narrowViewport + 20, "The accepted wide resize did not enlarge the viewport.");
                    var actualZoom = DocumentScroller.ZoomFactor;
                    if (narrowPlan.Covers(VisiblePageRegion(page, 0), actualZoom * dpiScale))
                    {
                        report.AppendLine("SKIP: the resized viewport remained inside the existing patch at " + widerViewport + " DIP.");
                        return;
                    }

                    await QaWaitForZoomDetailAsync(page);
                    QaZoomAssert(Math.Abs(actualZoom - 4) < .005 && Math.Abs(DocumentScroller.ZoomFactor - actualZoom) < .005,
                        "Widening the viewport changed the zoom.");
                    QaCheckZoomDetail(page, report, "400% after widening the native window");
                    report.AppendLine("PASS: viewport widened from " + narrowViewport + " to " + widerViewport +
                        " DIP and acquired detail coverage at constant zoom; native ViewChanged events=" + viewChanges + ".");
                }
                finally { DocumentScroller.ViewChanged -= changed; }
            }
            finally
            {
                if (Math.Abs(Window.Current.Bounds.Width - originalSize.Width) > 1) appView.TryResizeView(originalSize);
                DocumentScroller.ChangeView(originalOffset, null, null, true);
            }
        }

        private void QaCheckZoomDetail(PageView view, System.Text.StringBuilder report, string label)
        {
            var visible = VisiblePageRegion(view, 0);
            var density = DocumentScroller.ZoomFactor * dpiScale;
            var budget = DetailAllocationBudget(view, visible);
            var attainable = GetDetailPlan(view, visible, density, budget);
            var plan = view.DetailPlan;
            var raster = view.DetailRaster;
            QaZoomAssert(raster != null && !plan.IsEmpty && view.DetailImage.Source == raster.Source,
                label + " has no attached detail raster.");
            QaZoomAssert(plan.Covers(visible, density) && plan.Region.X >= 0 && plan.Region.Y >= 0 &&
                plan.Region.Right <= view.LayoutWidth + 0.001 && plan.Region.Bottom <= view.LayoutHeight + 0.001,
                label + " detail crop left visible content uncovered or crossed the page edge.");

            var bytesPerPixel = raster.Source is SurfaceImageSource ? 4 : 8;
            QaZoomAssert(raster.PixelWidth == plan.PixelWidth && raster.PixelHeight == plan.PixelHeight &&
                raster.Bytes == (long)raster.PixelWidth * raster.PixelHeight * bytesPerPixel && raster.Bytes <= budget,
                label + " detail output did not fit its adaptive allocation or report its attained size.");
            QaZoomAssert(!attainable.IsEmpty && plan.Density >= attainable.Density * 0.98,
                label + " remained below the attainable crop density. Actual=" + plan.Density + ", target=" + attainable.Density);
            // Allow two samples for the crop edges when testing whether full device density could fit.
            var physicalWidth = Math.Ceiling(visible.Width * density) + 2;
            var physicalHeight = Math.Ceiling(visible.Height * density) + 2;
            if (physicalWidth <= 4096 && physicalHeight <= 4096 && physicalWidth * physicalHeight * bytesPerPixel <= budget)
                QaZoomAssert(plan.Density >= density * 0.98, label + " fell below physical pixel density despite sufficient budget.");

            var children = view.Host.Children;
            var detailIndex = children.IndexOf(view.DetailLayer);
            QaZoomAssert(detailIndex > children.IndexOf(view.Image) && detailIndex < children.IndexOf(view.HighlightLayer) &&
                detailIndex < children.IndexOf(view.InkLayer), label + " detail crop covered ink or text highlights.");
            var transform = view.DetailImage.TransformToVisual(view.Host);
            var origin = transform.TransformPoint(new Point());
            var corner = transform.TransformPoint(new Point(view.DetailImage.ActualWidth, view.DetailImage.ActualHeight));
            var inkOrigin = view.InkLayer.TransformToVisual(view.Host).TransformPoint(new Point());
            var highlightOrigin = view.HighlightLayer.TransformToVisual(view.Host).TransformPoint(new Point());
            var tolerance = 1 / density;
            QaZoomAssert(Math.Abs(origin.X - inkOrigin.X - plan.Region.X) <= tolerance &&
                Math.Abs(origin.Y - inkOrigin.Y - plan.Region.Y) <= tolerance &&
                Math.Abs(corner.X - inkOrigin.X - plan.Region.Right) <= tolerance &&
                Math.Abs(corner.Y - inkOrigin.Y - plan.Region.Bottom) <= tolerance &&
                Math.Abs(highlightOrigin.X - inkOrigin.X) <= tolerance && Math.Abs(highlightOrigin.Y - inkOrigin.Y) <= tolerance,
                label + " detail image, highlights and ink did not share the expected page coordinates.");

            report.AppendLine(label + ": actual " + raster.PixelWidth + "x" + raster.PixelHeight +
                ", density=" + plan.Density + ", device=" + density + ", bytes=" + raster.Bytes + "/" + budget);
        }

        private static void QaZoomAssert(bool value,string label) { if(!value) throw new Exception(label); }
        private static async Task QaZoomBitmapAsync(FrameworkElement element,StorageFolder folder,string name)
        {
            var target=new RenderTargetBitmap();await target.RenderAsync(element);
            var pixels=await target.GetPixelsAsync(); var data=new byte[pixels.Length];DataReader.FromBuffer(pixels).ReadBytes(data);
            using(var stream=await (await folder.CreateFileAsync(name,CreationCollisionOption.ReplaceExisting)).OpenAsync(FileAccessMode.ReadWrite))
            {
                var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,stream);
                encoder.SetPixelData(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,(uint)target.PixelWidth,(uint)target.PixelHeight,96,96,data);
                await encoder.FlushAsync();
            }
        }
    }
}
