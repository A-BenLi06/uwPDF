using System;
using LitePdfViewer;

internal static class ReadingTileOwnershipTests
{
    private static void Main()
    {
        var owner = new ReadingTileOwnership();
        var firstWindow = new object();
        var secondWindow = new object();
        var backgroundWindow = new object();
        var published = 0;

        Check(owner.ActivateWindow(firstWindow), "The first activated window should own the tile.");
        var firstGeneration = owner.GenerationFor(firstWindow);
        Check(firstGeneration > 0 && !owner.ActivateWindow(firstWindow) && owner.GenerationFor(firstWindow) == firstGeneration,
            "Repeated focus should retain the current cover generation.");
        Check(owner.GenerationFor(secondWindow) == 0, "A window that has not been activated cannot publish.");

        Check(owner.ActivateWindow(secondWindow), "Changing focus must transfer tile ownership.");
        var secondGeneration = owner.GenerationFor(secondWindow);
        Check(owner.GenerationFor(firstWindow) == 0 && !owner.TryPublish(firstWindow, firstGeneration, () => published++),
            "Changing focus must invalidate pending work from the previous window.");
        owner.CloseWindow(backgroundWindow);
        Check(owner.TryPublish(secondWindow, secondGeneration, () => published++),
            "Closing a background window must leave the active window in charge.");
        owner.CloseWindow(secondWindow);
        Check(owner.GenerationFor(secondWindow) == 0 && owner.GenerationFor(null) == 0, "A closed window has no eligible publisher.");
        Check(!owner.TryPublish(secondWindow, secondGeneration, () => published++), "A closed window must not publish unfinished work.");
        Check(owner.ActivateWindow(firstWindow) && owner.GenerationFor(firstWindow) != firstGeneration,
            "Returning to a window must require a fresh generation for its cover.");
        Check(!owner.TryPublish(firstWindow, firstGeneration, () => published++) && published == 1,
            "Returning to a window must not revive an older pending notification.");
        Console.WriteLine("PASS: Live Tile ownership follows the active window and rejects stale publication.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
