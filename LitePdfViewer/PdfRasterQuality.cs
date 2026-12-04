using System;

namespace LitePdfViewer
{
    internal struct PdfRasterRegion
    {
        public readonly double X, Y, Width, Height;

        public PdfRasterRegion(double x, double y, double width, double height)
        {
            X = x; Y = y; Width = width; Height = height;
        }

        public double Right { get { return X + Width; } }
        public double Bottom { get { return Y + Height; } }
        public bool IsEmpty { get { return !(Width > 0 && Height > 0); } }

        internal bool Covers(PdfRasterRegion other, double tolerance)
        {
            return !IsEmpty && !other.IsEmpty && other.X >= X - tolerance && other.Y >= Y - tolerance &&
                other.Right <= Right + tolerance && other.Bottom <= Bottom + tolerance;
        }
    }

    internal struct PdfRasterDetailPlan
    {
        public readonly PdfRasterRegion Region;
        public readonly uint PixelWidth, PixelHeight;

        public PdfRasterDetailPlan(PdfRasterRegion region, uint pixelWidth, uint pixelHeight)
        {
            Region = region; PixelWidth = pixelWidth; PixelHeight = pixelHeight;
        }

        public bool IsEmpty { get { return PixelWidth == 0 || PixelHeight == 0; } }
        public double Density
        {
            get { return IsEmpty ? 0 : Math.Min(PixelWidth / Region.Width, PixelHeight / Region.Height); }
        }

        public bool Covers(PdfRasterRegion visible, double deviceDensity)
        {
            return !IsEmpty && deviceDensity > 0 && !double.IsInfinity(deviceDensity) &&
                Region.Covers(visible, 1 / deviceDensity);
        }
    }

    internal static class PdfRasterQuality
    {
        public const double OverviewScale = 1.5;
        public const double ReadingDetailSamples = 2;
        // Cover fit/default zoom and the first two enlargement steps while
        // reserving high zoom for the bounded overview and detail layers.
        private const double MaximumReadingZoom = 1.6;
        private const int MaximumDetailDimension = 4096;
        private const double PixelRoundingTolerance = 0.0000001;

        public static double BaseWidthLimit(double zoom, bool visible)
        {
            return !visible ? 768 : zoom > 1.25 ? 1024 : 2560;
        }
        public static bool IsReadingZoom(double zoom) { return zoom <= MaximumReadingZoom; }

        public static bool CanRenderReadingPage(double zoom, double deviceWidth, double aspect,
            double widthLimit, double pixelBudget)
        {
            var width = Math.Max(1, Math.Round(deviceWidth));
            var height = Math.Max(1, Math.Round(deviceWidth * aspect));
            return IsReadingZoom(zoom) && width <= widthLimit &&
                height <= MaximumDetailDimension && width * height <= pixelBudget;
        }

        public static bool NeedsReadingRaster(uint pixelWidth, uint pixelHeight, double deviceWidth, double aspect)
        {
            return Math.Abs(pixelWidth - Math.Max(1, Math.Round(deviceWidth))) > 1 ||
                Math.Abs(pixelHeight - Math.Max(1, Math.Round(deviceWidth * aspect))) > 1;
        }

        public static bool NeedsRefinement(double renderedWidth, double targetWidth)
        {
            return targetWidth - renderedWidth > Math.Max(8, targetWidth * 0.05);
        }

        public static double ViewportOrigin(double scrollOffset, double contentLength,
            double viewportLength, double zoom)
        {
            // Native zoom can report the requested offset even when its
            // scaled content fits inside the viewport. Use the visible extent.
            return Math.Max(0, Math.Min(scrollOffset, contentLength * zoom - viewportLength)) / zoom;
        }

        public static PdfRasterDetailPlan PlanDetail(PdfRasterRegion visible, PdfRasterRegion preferred,
            double pageWidth, double pageHeight, double deviceDensity, long maxPixels)
        {
            if (!IsPositiveFinite(pageWidth) || !IsPositiveFinite(pageHeight) ||
                !IsPositiveFinite(deviceDensity) || maxPixels <= 0) return default(PdfRasterDetailPlan);

            visible = ClipAndSnap(visible, pageWidth, pageHeight, deviceDensity);
            if (visible.IsEmpty) return default(PdfRasterDetailPlan);
            preferred = ClipAndSnap(preferred, pageWidth, pageHeight, deviceDensity);

            // Reserve full device resolution for the viewport before adding any surrounding area.
            PdfRasterDetailPlan plan;
            if (preferred.Covers(visible, 0) && TryFullDetail(preferred, deviceDensity, maxPixels, out plan)) return plan;
            if (TryFullDetail(visible, deviceDensity, maxPixels, out plan)) return plan;

            // Keep the crop on the device grid when the surface has to sample it more coarsely.
            var cappedDensity = Math.Min(deviceDensity, MaximumDetailDimension / Math.Max(visible.Width, visible.Height));
            var width = visible.Width * cappedDensity;
            var height = visible.Height * cappedDensity;
            var scale = Math.Min(1, Math.Sqrt(maxPixels / (width * height)));
            var pixelWidth = (uint)Math.Max(1, Math.Floor(width * scale + PixelRoundingTolerance));
            var pixelHeight = (uint)Math.Max(1, Math.Floor(height * scale + PixelRoundingTolerance));
            // One-pixel minimums on unusually thin crops must still obey the area budget.
            pixelWidth = (uint)Math.Min(pixelWidth, maxPixels);
            pixelHeight = (uint)Math.Min(pixelHeight, maxPixels / pixelWidth);
            return new PdfRasterDetailPlan(visible, pixelWidth, pixelHeight);
        }

        public static PdfRasterDetailPlan PlanReadingDetail(PdfRasterRegion visible, PdfRasterRegion preferred,
            double pageWidth, double pageHeight, double density, long maxPixels, double originX, double originY)
        {
            var snappedVisible = AlignToDeviceGrid(visible, pageWidth, pageHeight, density, originX, originY);
            if (snappedVisible.IsEmpty) return default(PdfRasterDetailPlan);
            var snappedPreferred = AlignToDeviceGrid(preferred, pageWidth, pageHeight, density, originX, originY);
            // The native compositor can still sample a fractional position
            // after XAML places the source on the grid. Sample the visible crop
            // twice per axis to preserve fine detail through that last filter.
            var sampleDensity = density * ReadingDetailSamples;
            PdfRasterDetailPlan plan;
            if (snappedPreferred.Covers(snappedVisible, 0.000001) &&
                TryFullDetail(snappedPreferred, sampleDensity, maxPixels, out plan)) return plan;
            return TryFullDetail(snappedVisible, sampleDensity, maxPixels, out plan) ? plan : default(PdfRasterDetailPlan);
        }

        public static bool MatchesDeviceGrid(PdfRasterDetailPlan plan, double density, double originX,
            double originY, double samplesPerPixel = 1)
        {
            const double tolerance = 0.05;
            var x = originX + plan.Region.X * density;
            var y = originY + plan.Region.Y * density;
            return !plan.IsEmpty &&
                Math.Abs(plan.PixelWidth / samplesPerPixel - plan.Region.Width * density) <= tolerance &&
                Math.Abs(plan.PixelHeight / samplesPerPixel - plan.Region.Height * density) <= tolerance &&
                Math.Abs(x - Math.Round(x)) <= tolerance && Math.Abs(y - Math.Round(y)) <= tolerance;
        }

        private static PdfRasterRegion AlignToDeviceGrid(PdfRasterRegion region, double pageWidth,
            double pageHeight, double density, double originX, double originY)
        {
            var left = Math.Max(0, region.X);
            var top = Math.Max(0, region.Y);
            var right = Math.Min(pageWidth, region.Right);
            var bottom = Math.Min(pageHeight, region.Bottom);
            if (!(left < right && top < bottom)) return default(PdfRasterRegion);

            // Keep the source crop inside the PDF. At a fractional page edge,
            // the overview covers the side of the outermost physical pixel.
            var x0 = Math.Max(Math.Ceiling(originX - PixelRoundingTolerance),
                Math.Floor(originX + left * density + PixelRoundingTolerance));
            var y0 = Math.Max(Math.Ceiling(originY - PixelRoundingTolerance),
                Math.Floor(originY + top * density + PixelRoundingTolerance));
            var x1 = Math.Min(Math.Floor(originX + pageWidth * density + PixelRoundingTolerance),
                Math.Ceiling(originX + right * density - PixelRoundingTolerance));
            var y1 = Math.Min(Math.Floor(originY + pageHeight * density + PixelRoundingTolerance),
                Math.Ceiling(originY + bottom * density - PixelRoundingTolerance));
            return new PdfRasterRegion(Math.Max(0, (x0 - originX) / density), Math.Max(0, (y0 - originY) / density),
                Math.Max(0, x1 - x0) / density, Math.Max(0, y1 - y0) / density);
        }

        private static bool TryFullDetail(PdfRasterRegion region, double density, long maxPixels, out PdfRasterDetailPlan plan)
        {
            var width = Math.Max(1, Math.Ceiling(region.Width * density - PixelRoundingTolerance));
            var height = Math.Max(1, Math.Ceiling(region.Height * density - PixelRoundingTolerance));
            if (width <= MaximumDetailDimension && height <= MaximumDetailDimension && width * height <= maxPixels)
            {
                plan = new PdfRasterDetailPlan(region, (uint)width, (uint)height);
                return true;
            }
            plan = default(PdfRasterDetailPlan);
            return false;
        }

        private static PdfRasterRegion ClipAndSnap(PdfRasterRegion region, double pageWidth, double pageHeight, double density)
        {
            if (region.IsEmpty) return default(PdfRasterRegion);
            var left = Math.Max(0, region.X);
            var top = Math.Max(0, region.Y);
            var right = Math.Min(pageWidth, region.Right);
            var bottom = Math.Min(pageHeight, region.Bottom);
            if (!(left < right && top < bottom)) return default(PdfRasterRegion);

            left = Math.Min(left, Math.Floor(left * density) / density);
            top = Math.Min(top, Math.Floor(top * density) / density);
            right = Math.Min(pageWidth, Math.Max(right, Math.Ceiling(right * density) / density));
            bottom = Math.Min(pageHeight, Math.Max(bottom, Math.Ceiling(bottom * density) / density));
            return new PdfRasterRegion(left, top, right - left, bottom - top);
        }

        private static bool IsPositiveFinite(double value) { return value > 0 && !double.IsInfinity(value); }
    }
}
