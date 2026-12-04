using System;
using System.Collections.Generic;
using Windows.UI.Xaml.Controls;

namespace Windows.UI.Xaml.Controls
{
    public sealed class ScrollViewerViewChangingEventArgs : EventArgs
    {
        public readonly ScrollViewerView NextView = new ScrollViewerView();
    }

    public sealed class ScrollViewerView { public double VerticalOffset; }
    public sealed class ScrollViewerViewChangedEventArgs : EventArgs { public bool IsIntermediate; }
}

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private sealed class Document { public uint PageCount = 120; }
        private sealed class Scroller { public double VerticalOffset, ViewportHeight = 200; }
        private sealed class Thickness { public double Top = 10; }
        private sealed class ScrollIndicator { public bool IsDragging; }
        private sealed class Image { public object Source; }

        private sealed class Raster
        {
            public bool Disposed;
            public void Dispose() { Disposed = true; }
        }

        private sealed class ThumbnailItem
        {
            public int Button;
            public readonly Image Image = new Image();
            public Raster Raster;
            public bool IsRendered, RenderFailed;
        }

        private sealed class RowChildren
        {
            public readonly List<string> Changes = new List<string>();
            public void Add(int row) { Changes.Add("add " + row); }
            public void Remove(int row) { Changes.Add("remove " + row); }
            public void Clear() { Changes.Add("clear"); }
        }

        private sealed class Panel
        {
            public readonly RowChildren Children = new RowChildren();
            public readonly Thickness Margin = new Thickness();
            public double Height;
        }

        private readonly Document document = new Document();
        private readonly Scroller ThumbnailScroller = new Scroller();
        private readonly Panel ThumbnailPanel = new Panel();
        private readonly Panel ThumbnailExtent = new Panel();
        private readonly ScrollIndicator thumbnailScrollIndicator = new ScrollIndicator();
        private readonly List<object> pageViews = new List<object>();
        private readonly Dictionary<int, ThumbnailItem> thumbnailItems = new Dictionary<int, ThumbnailItem>();
        private readonly List<Raster> retired = new List<Raster>();
        private readonly uint pageIndex = 11;
        private int selectedThumbIndex = -1;
        private bool memoryConstrained;
        private bool thumbsRequested = true;
        private DateTime thumbnailSettledAt;

        private MainPage()
        {
            for (var i = 0; i < document.PageCount; i++) pageViews.Add(null);
        }

        private void AddThumbnailPlaceholder(int row)
        {
            thumbnailItems.Add(row, new ThumbnailItem { Button = row });
            ThumbnailPanel.Children.Add(row);
        }

        private void RetireRaster(Raster raster, bool wasAttached)
        {
            if (raster == null) return;
            Require(wasAttached, "An evicted thumbnail lost its presentation grace period.");
            retired.Add(raster);
        }

        private void WakeRenderer() { }
        private void EnsureThumbnailBackdrops() { }

        private double OffsetInside(int row)
        {
            return row * ThumbnailRowHeight + ThumbnailExtent.Margin.Top + 20;
        }

        private void ShowFrame(int row, bool intermediate)
        {
            ThumbnailScroller.VerticalOffset = OffsetInside(row);
            ThumbnailScroller_ViewChanged(ThumbnailScroller, new ScrollViewerViewChangedEventArgs { IsIntermediate = intermediate });
        }

        private void RequireRows(int first, int last, string message, int nextFirst = 0, int nextLast = -1)
        {
            var expected = new HashSet<int>();
            for (var i = first; i <= last; i++) expected.Add(i);
            for (var i = nextFirst; i <= nextLast; i++) expected.Add(i);
            Require(expected.SetEquals(thumbnailItems.Keys), message);
        }

        public static void CheckViewport()
        {
            var page = new MainPage();
            page.ShowFrame(11, false);
            Require(page.ThumbnailExtent.Height == page.document.PageCount * ThumbnailRowHeight && page.ThumbnailPanel.Height == 0,
                "The live rows and the placeholder layer must share the outer scroll extent.");
            page.RequireRows(9, 14, "Initial viewport did not get exactly two buffered rows on each side.");
            var outgoing = new Raster();
            page.thumbnailItems[9].Raster = outgoing;

            var changing = new ScrollViewerViewChangingEventArgs();
            changing.NextView.VerticalOffset = page.OffsetInside(75);
            page.ThumbnailScroller_ViewChanging(page.ThumbnailScroller, changing);
            page.RequireRows(9, 14, "Distant prediction did not keep only the current and next buffered ranges.", 73, 78);

            // The committed intermediate view can differ from the preceding prediction.
            page.ThumbnailPanel.Children.Changes.Clear();
            page.ShowFrame(40, true);
            page.RequireRows(38, 43, "Intermediate scroll frame kept stale rows or failed to realize its viewport.", 73, 78);
            var changes = page.ThumbnailPanel.Children.Changes;
            var firstRemoval = changes.FindIndex(change => change.StartsWith("remove ", StringComparison.Ordinal));
            var lastAddition = changes.FindLastIndex(change => change.StartsWith("add ", StringComparison.Ordinal));
            Require(lastAddition >= 0 && firstRemoval > lastAddition, "Old thumbnail rows were removed before replacement rows were added.");
            Require(page.retired.Count == 1 && page.retired[0] == outgoing && !outgoing.Disposed,
                "An evicted attached raster was disposed before retirement.");

            page.ShowFrame(75, false);
            page.RequireRows(73, 78, "The settled viewport retained an obsolete range.");
        }

        public static void CheckRenderSelection()
        {
            var page = new MainPage();
            page.ShowFrame(11, false);
            page.thumbnailGestureActive = true;
            Require(page.FindNextThumbnailIndex() == 11, "Direct motion prevented a visible thumbnail from rendering.");
            page.thumbnailItems[11].IsRendered = true;
            Require(page.FindNextThumbnailIndex() == 12, "A nearer buffered row displaced another visible thumbnail during motion.");
            page.thumbnailItems[12].RenderFailed = true;
            Require(page.FindNextThumbnailIndex() == -1, "Motion selected a buffered row or retried a failed visible row.");

            page.thumbnailGestureActive = false;
            page.thumbnailScrollIndicator.IsDragging = true;
            Require(page.FindNextThumbnailIndex() == -1, "Thumb dragging selected a buffered row.");
            page.thumbnailScrollIndicator.IsDragging = false;
            page.thumbnailWheelQuietAt = DateTime.UtcNow.AddMinutes(1);
            Require(page.FindNextThumbnailIndex() == -1, "Active mouse wheel input selected a buffered row.");
            page.thumbnailWheelQuietAt = DateTime.MinValue;
            Require(page.FindNextThumbnailIndex() == 10, "Buffered rendering did not resume when the sidebar settled.");
            page.memoryConstrained = true;
            Require(page.FindNextThumbnailIndex() == -1, "Memory pressure allowed thumbnail raster work.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
    }
}

internal static class PdfThumbnailScrollTests
{
    public static int Main()
    {
        LitePdfViewer.MainPage.CheckViewport();
        LitePdfViewer.MainPage.CheckRenderSelection();
        Console.WriteLine("PASS: production thumbnail viewport realization, add-before-remove, retirement and motion-aware raster selection");
        return 0;
    }
}
