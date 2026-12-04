using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using LitePdfViewer;

internal static class ReadingTileContentTests
{
    private static void Equal<T>(T expected, T actual)
    {
        if (!object.Equals(expected, actual))
            throw new InvalidOperationException("Expected " + expected + ", got " + actual + ".");
    }

    private static void ExpectCoverSize(double width, double height, uint expectedWidth, uint expectedHeight)
    {
        uint actualWidth, actualHeight;
        ReadingTileContent.FitCover(width, height, out actualWidth, out actualHeight);
        Equal(expectedWidth, actualWidth);
        Equal(expectedHeight, actualHeight);
    }

    private static void Main(string[] args)
    {
        ExpectCoverSize(612, 792, 74, 96);
        ExpectCoverSize(792, 612, 96, 74);
        ExpectCoverSize(1, 10000, 1, 96);
        ExpectCoverSize(100, 100, 96, 96);

        const string name = "Research & development <第1頁>.pdf";
        const string progress = "第 2 / 7 頁";
        const string cover = "ms-appdata:///local/ReadingTile/cover1.png";
        const string bar = "ms-appdata:///local/ReadingTile/progress29.png";
        var xml = ReadingTileContent.Build(name, progress, cover, bar);
        var bindings = XElement.Parse(xml).Element("visual").Elements("binding").ToArray();
        Equal(4, bindings.Length);
        Equal("TileSmall,TileMedium,TileWide,TileLarge",
            string.Join(",", bindings.Select(binding => (string)binding.Attribute("template"))));
        foreach (var binding in bindings)
            Equal(cover, (string)binding.Descendants("image").First().Attribute("src"));

        Equal(0, bindings[0].Descendants("text").Count());
        Equal(progress, bindings[1].Descendants("text").Single().Value);
        foreach (var binding in bindings.Skip(2))
        {
            Equal(name, binding.Descendants("text").First().Value);
            Equal(progress, binding.Descendants("text").Last().Value);
            Equal(bar, (string)binding.Descendants("image").Last().Attribute("src"));
        }

        if (args.Length > 0) File.WriteAllText(args[0], xml);
        Console.WriteLine("PASS: dimensions, four Start tile sizes, cover and progress placement, and escaped document text.");
    }
}
