using System;
using LitePdfViewer;

internal static class ReadingTileOwnershipTests
{
    private static void Main()
    {
        var owner = new ReadingTileOwnership();
        var firstWindow = new object();
        var secondWindow = new object();
        var firstTab = new object();
        var nextTab = new object();
        var otherTab = new object();
        var published = 0;

        Check(owner.ActivateWindow(firstWindow, firstTab), "The first active tab should own the tile.");
        var firstGeneration = owner.GenerationFor(firstTab);
        Check(firstGeneration > 0 && !owner.ActivateWindow(firstWindow, firstTab), "Repeated focus should retain the current cover generation.");
        Check(!owner.SelectReader(secondWindow, otherTab) && owner.GenerationFor(otherTab) == 0,
            "An inactive window must not take tile ownership when it loads a document.");
        Check(owner.SelectReader(firstWindow, nextTab) && owner.GenerationFor(firstTab) == 0,
            "Choosing another tab must invalidate the previous reader.");
        Check(!owner.TryPublish(firstTab, firstGeneration, () => published++), "A previous tab's pending work must not publish.");

        Check(owner.ActivateWindow(secondWindow, otherTab), "Changing focus must transfer tile ownership.");
        var otherGeneration = owner.GenerationFor(otherTab);
        owner.CloseWindow(firstWindow);
        Check(owner.TryPublish(otherTab, otherGeneration, () => published++), "Closing a background window must leave the active reader in charge.");
        owner.CloseWindow(secondWindow);
        Check(owner.GenerationFor(otherTab) == 0 && owner.GenerationFor(null) == 0, "A closed window has no eligible publisher.");
        Check(!owner.TryPublish(otherTab, otherGeneration, () => published++), "A closed window must not publish unfinished work.");
        Check(owner.ActivateWindow(firstWindow, firstTab) && owner.GenerationFor(firstTab) != firstGeneration,
            "Returning to a reader must require a fresh generation for its cover.");
        Check(!owner.TryPublish(firstTab, firstGeneration, () => published++) && published == 1,
            "Returning to a reader must not revive an older pending notification.");
        Console.WriteLine("PASS: Live Tile ownership follows the active window and tab and rejects stale publication.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
