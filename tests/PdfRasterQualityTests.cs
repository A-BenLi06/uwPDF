using System;
using LitePdfViewer;
internal static class PdfRasterQualityTests
{
    public static int Main()
    {
        try
        {
            Check(PdfRasterQuality.NeedsRefinement(768,900),"A 768-pixel initial preview stayed blurry at a 900-pixel target");
            Check(PdfRasterQuality.NeedsRefinement(768,1000),"A moderate default-DPI upgrade was missed");
            Check(!PdfRasterQuality.NeedsRefinement(895,900),"Subpixel rounding queued repeated native renders");
            Check(!PdfRasterQuality.NeedsRefinement(1350,900),"Sharper cached image was needlessly downgraded");
            Check(!PdfRasterQuality.NeedsRefinement(95,100),"Tiny surfaces did not retain the pixel dead band");
            Check(PdfRasterQuality.BaseWidthLimit(4,true)==1024,"400% overview grows behind the detail patch");
            Check(PdfRasterQuality.BaseWidthLimit(4,false)==768,"Speculative page gets high zoom allocation");
            CheckReadingRaster();
            CheckReadingPixelGrid();
            CheckVisiblePixelsBeforePadding();
            CheckConstrainedViewport();
            CheckCropAlignmentAndCoverage();
            CheckViewportOrigin();
            Console.WriteLine("PASS: raster refinement, device-density viewport planning, budget and dimension limits, crop alignment, cached coverage and short-page offsets.");
            return 0;
        }
        catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    private static void CheckReadingRaster()
    {
        const double letterAspect = 792.0 / 612;
        Check(PdfRasterQuality.CanRenderReadingPage(.8, 612, letterAspect, 2560, 4000000) &&
            PdfRasterQuality.CanRenderReadingPage(1.25, 956.25, letterAspect, 2560, 4000000) &&
            PdfRasterQuality.CanRenderReadingPage(1.5625, 1195.3125, letterAspect, 2560, 4000000),
            "Fit and the first two normal zoom steps should use physical raster sizes.");
        Check(!PdfRasterQuality.CanRenderReadingPage(4, 780, 132.0 / 156, 2560, 4000000) &&
            !PdfRasterQuality.CanRenderReadingPage(1, 765, letterAspect, 2560, 200000),
            "High zoom or a tight budget incorrectly selected a full-page reading raster.");
        Check(PdfRasterQuality.NeedsReadingRaster(1148, 1486, 765, letterAspect) &&
            PdfRasterQuality.NeedsReadingRaster(612, 792, 765, letterAspect) &&
            PdfRasterQuality.NeedsReadingRaster(765, 1000, 765, letterAspect),
            "Retained oversized, undersized, or differently shaped rasters prevented a device-size redraw.");
        Check(!PdfRasterQuality.NeedsReadingRaster(765, 990, 765, letterAspect) &&
            !PdfRasterQuality.NeedsReadingRaster(765, 989, 765, letterAspect),
            "Single-pixel rounding difference caused needless redraws.");
    }

    private static void CheckReadingPixelGrid()
    {
        var wholePage = new PdfRasterRegion(0, 0, 612, 792);
        const double density = 1.5625;
        const double originX = 100.375;
        const double originY = 60.625;
        var fractional = new PdfRasterDetailPlan(wholePage, 956, 1238);
        Check(!PdfRasterQuality.MatchesDeviceGrid(fractional, density, originX, originY),
            "A full-size raster with fractional screen placement was mistaken for a pixel-aligned raster.");

        var detail = PdfRasterQuality.PlanReadingDetail(wholePage, wholePage, 612, 792, density,
            5000000, originX, originY);
        Check(detail.PixelWidth == 1910 && detail.PixelHeight == 2474 && detail.Covers(wholePage, density) &&
            detail.Region.X >= 0 && detail.Region.Right <= 612 && detail.Region.Y >= 0 && detail.Region.Bottom <= 792,
            "Screen-aligned rendering clipped visible pixels or sampled outside the PDF.");
        Check(PdfRasterQuality.MatchesDeviceGrid(detail, density, originX, originY, 2) &&
            PdfRasterQuality.MatchesDeviceGrid(detail, density, originX + 10, originY + 30, 2) &&
            !PdfRasterQuality.MatchesDeviceGrid(detail, density, originX + 0.25, originY, 2) &&
            !PdfRasterQuality.MatchesDeviceGrid(detail, density * 0.8, originX, originY, 2),
            "Raster reuse ignored a fractional movement, zoom change, or harmless whole-pixel movement.");
        Check(PdfRasterQuality.PlanReadingDetail(wholePage, wholePage, 612, 792, density,
            100000, originX, originY).IsEmpty, "A budget-constrained crop was stretched as a screen-aligned raster.");
    }

    private static void CheckVisiblePixelsBeforePadding()
    {
        var visible = new PdfRasterRegion(400, 700, 2300, 1200);
        var padded = new PdfRasterRegion(300, 600, 2500, 1400);
        var required = PdfRasterQuality.PlanDetail(visible, padded, 5000, 6000, 1.6, 8000000);
        Check(required.PixelWidth == 3680 && required.PixelHeight == 1920 && required.Density >= 1.6 - 0.000001,
            "A near-4K viewport lost physical pixels to padding.");
        Check(required.Region.X == visible.X && required.Region.Y == visible.Y && required.Covers(visible, 1.6),
            "An oversized padded crop was kept or the visible area was clipped.");

        var optional = PdfRasterQuality.PlanDetail(visible, padded, 5000, 6000, 1.6, 9000000);
        Check(optional.PixelWidth == 4000 && optional.PixelHeight == 2240 && optional.Region.X == padded.X,
            "Padding that fit at physical density was discarded.");
        var incomplete = new PdfRasterRegion(1000, 700, 500, 300);
        var complete = PdfRasterQuality.PlanDetail(visible, incomplete, 5000, 6000, 1.6, 9000000);
        Check(complete.PixelWidth == required.PixelWidth && complete.Covers(visible, 1.6),
            "An incomplete padded crop replaced a fully visible patch.");
    }

    private static void CheckConstrainedViewport()
    {
        var visible = new PdfRasterRegion(100, 100, 800, 600);
        var padded = new PdfRasterRegion(0, 0, 1200, 900);
        const long lowBudget = 400000;
        var reduced = PdfRasterQuality.PlanDetail(visible, padded, 1300, 1500, 2, lowBudget);
        var repeated = PdfRasterQuality.PlanDetail(visible, padded, 1300, 1500, 2, lowBudget);
        var achievableDensity = Math.Sqrt(lowBudget / (visible.Width * visible.Height));
        Check(reduced.Region.X == visible.X && reduced.Region.Y == visible.Y && reduced.Covers(visible, 2),
            "A constrained patch abandoned part of the viewport or spent pixels outside it.");
        Check((long)reduced.PixelWidth * reduced.PixelHeight <= lowBudget &&
            reduced.Density <= achievableDensity && achievableDensity - reduced.Density < 1 / visible.Height,
            "Budgeted sampling did not use the available pixels at a uniform scale.");
        Check(repeated.PixelWidth == reduced.PixelWidth && repeated.PixelHeight == reduced.PixelHeight && repeated.Density == reduced.Density,
            "An unchanged constrained viewport produced a different request.");

        var wide = new PdfRasterRegion(0, 0, 8000, 2000);
        var capped = PdfRasterQuality.PlanDetail(wide, wide, 8000, 2000, 1, 50000000);
        Check(capped.PixelWidth == 4096 && capped.PixelHeight == 1024, "A bounded wide patch exceeded the surface limit or distorted the crop.");

        var thin = new PdfRasterRegion(0, 0, 7000, 0.01);
        var minimum = PdfRasterQuality.PlanDetail(thin, thin, 7000, 1, 2, 1);
        Check(minimum.PixelWidth == 1 && minimum.PixelHeight == 1, "Minimum cropped dimensions escaped a tiny allocation budget.");
    }

    private static void CheckCropAlignmentAndCoverage()
    {
        var visible = new PdfRasterRegion(100.12, 70.29, 69.91, 99.92);
        var aligned = PdfRasterQuality.PlanDetail(visible, visible, 595, 842, 2, 200000);
        Check(aligned.Region.X == 100 && aligned.Region.Y == 70 && aligned.Region.Right == 170.5 && aligned.Region.Bottom == 170.5,
            "Fractional cropping did not snap outward on the physical pixel grid.");
        Check(aligned.PixelWidth == 141 && aligned.PixelHeight == 201 && aligned.Covers(visible, 2),
            "Snapped crop sampled a different region or resolution.");
        var withinOnePixel = new PdfRasterRegion(99.5, 70, 70, 100);
        var beyondOnePixel = new PdfRasterRegion(99.49, 70, 70, 100);
        Check(aligned.Covers(withinOnePixel, 2) && !aligned.Covers(beyondOnePixel, 2),
            "Cached crop coverage did not honor the physical-pixel tolerance.");

        // A sliver of an adjacent page receives only its clipped height, including its own last edge.
        var adjacent = new PdfRasterRegion(-10, 789.75, 620, 20.5);
        var edge = PdfRasterQuality.PlanDetail(adjacent, adjacent, 600, 800, 1.5, 20000);
        Check(edge.Region.X == 0 && edge.Region.Right == 600 && edge.Region.Bottom == 800,
            "The snapped crop extended into the adjacent page gap.");
        Check(edge.PixelWidth == 900 && edge.PixelHeight == 16 && edge.Density >= 1.5 - 0.000001,
            "An adjacent page sliver did not retain its own physical-pixel resolution.");

        var outside = new PdfRasterRegion(0, 801, 600, 10);
        Check(PdfRasterQuality.PlanDetail(outside, outside, 600, 800, 1.5, 20000).IsEmpty &&
            PdfRasterQuality.PlanDetail(visible, visible, 600, 800, double.NaN, 20000).IsEmpty &&
            PdfRasterQuality.PlanDetail(visible, visible, 600, 800, 1.5, 0).IsEmpty,
            "A nonvisible crop or invalid sampling request produced an allocation.");
    }

    private static void CheckViewportOrigin()
    {
        // The native view reported the requested 886.8 DIP offset at 400%,
        // even though the 536 DIP page extent fit into the 591.2 DIP viewport.
        Check(PdfRasterQuality.ViewportOrigin(886.8, 134, 591.2, 4) == 0,
            "A centered, fully visible scan was treated as offscreen.");
        Check(PdfRasterQuality.ViewportOrigin(400, 600, 900, 2) == 150,
            "A stale offset was allowed beyond the zoomed document extent.");
        Check(PdfRasterQuality.ViewportOrigin(100, 600, 900, 2) == 50,
            "Clipping disturbed an ordinary in-range native offset.");
    }

    private static void Check(bool condition,string message) { if(!condition) throw new Exception(message); }
}
