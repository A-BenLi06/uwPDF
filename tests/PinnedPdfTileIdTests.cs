using System;
using LitePdfViewer;

internal static class PinnedPdfTileIdTests
{
    private static void Require(bool expected, bool actual, string description)
    {
        if (expected != actual) throw new InvalidOperationException(description);
    }

    private static void Main()
    {
        var first = PinnedPdfTileId.Create();
        var second = PinnedPdfTileId.Create();
        Require(false, first == second, "Each pin needs a separate token.");
        Require(true, PinnedPdfTileId.IsDocumentTile(first), "Generated token must be recognised.");
        Require(true, PinnedPdfTileId.IsActivation(first, first), "A matching Start activation should open the document.");
        Require(false, PinnedPdfTileId.IsActivation(first, second), "Wrong tile ID must not open another document.");
        Require(false, PinnedPdfTileId.IsActivation(first, "App"), "A primary tile must not trigger a document pin.");
        Require(false, PinnedPdfTileId.IsActivation(first, null), "A normal activation must not open a pinned PDF.");
        Require(false, PinnedPdfTileId.IsDocumentTile("uwpdf-document-00000000000000000000000000000000"),
            "An empty GUID is not a document pin.");
        Require(false, PinnedPdfTileId.IsDocumentTile(first + "/path"), "Paths are not accepted as pin tokens.");
        Require(false, PinnedPdfTileId.IsDocumentTile("C:\\user\\test.pdf"), "A raw file path must not become a tile grant.");
        Console.WriteLine("PASS: per-document Start pin tokens and exact tile activation routing.");
    }
}
