using System;
using System.Xml.Linq;

namespace LitePdfViewer
{
    internal static class ReadingTileContent
    {
        internal const uint CoverLimit = 96;

        public static void FitCover(double width, double height, out uint pixelWidth, out uint pixelHeight)
        {
            if (!(width > 0) || !(height > 0) || double.IsInfinity(width) || double.IsInfinity(height))
                throw new ArgumentOutOfRangeException(nameof(width), "A cover requires finite positive dimensions.");

            var scale = CoverLimit / Math.Max(width, height);
            pixelWidth = (uint)Math.Max(1, Math.Min(CoverLimit, Math.Round(width * scale)));
            pixelHeight = (uint)Math.Max(1, Math.Min(CoverLimit, Math.Round(height * scale)));
        }

        public static string Build(string name, string progress, string cover, string bar)
        {
            var small = Binding("TileSmall", Image(cover, "stretch"));
            var medium = Binding("TileMedium", Image(cover, "center"), Text(progress, "caption", "center"));
            var wide = Binding("TileWide",
                new XElement("group",
                    Column(35, Image(cover, "stretch")),
                    Column(65, Text(name, "base", "left"), Text(progress, "captionSubtle", "left"), Image(bar, "stretch"))));
            var large = Binding("TileLarge", Image(cover, "center"),
                Text(name, "base", "center"), Text(progress, "captionSubtle", "center"), Image(bar, "stretch"));
            return new XElement("tile", new XElement("visual", small, medium, wide, large))
                .ToString(SaveOptions.DisableFormatting);
        }

        private static XElement Binding(string template, params XElement[] content)
        {
            return new XElement("binding", new XAttribute("template", template),
                new XAttribute("branding", "none"), new XAttribute("hint-textStacking", "center"), content);
        }

        private static XElement Column(int weight, params XElement[] content)
        {
            return new XElement("subgroup", new XAttribute("hint-weight", weight),
                new XAttribute("hint-textStacking", "center"), content);
        }

        private static XElement Image(string source, string alignment)
        {
            return new XElement("image", new XAttribute("src", source), new XAttribute("hint-align", alignment));
        }

        private static XElement Text(string value, string style, string alignment)
        {
            return new XElement("text", new XAttribute("hint-style", style),
                new XAttribute("hint-align", alignment), new XAttribute("hint-maxLines", 1), value);
        }
    }
}
