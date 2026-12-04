$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$source = Get-Content (Join-Path $repoRoot 'LitePdfViewer/MainPage.xaml.cs') -Raw -Encoding UTF8
$methods = foreach ($method in 'TryReadPageNumber', 'GoToPage', 'ScrollToPage', 'TopOfPage', 'UpdateCurrentPageFromScroll') {
    $match = [regex]::Match($source, "(?ms)^        private (?:static )?\w+ $method\(.*?^        \}")
    if (!$match.Success) { throw "Page navigation method was not found: $method" }
    $match.Value
}
$output = Join-Path $repoRoot 'artifacts/native-tests/page-jump'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$test = Join-Path $output 'PageJumpTests.cs'
@"
using System;
using System.Collections.Generic;
internal sealed class PageJumpTests
{
$($methods -join "`n")

    private struct Point
    {
        public readonly double X, Y;
        public Point(double x, double y) { X = x; Y = y; }
    }

    private sealed class Page
    {
        public double LayoutWidth = 600;
        public double LayoutHeight;
        public Page(double height) { LayoutHeight = height; }
    }

    private sealed class Document { public uint PageCount = 3; }
    private sealed class ScrollActivity { public void NoteWheel(DateTime time) { } }
    private sealed class Scroller
    {
        public float ZoomFactor = 1;
        public double HorizontalOffset, VerticalOffset, ViewportHeight = 600, ActualHeight = 600, ScrollableHeight = 1500;
        public bool AnimationDisabled;
        public void ChangeView(double? x, double? y, float? zoom, bool disableAnimation)
        {
            if (x.HasValue) HorizontalOffset = x.Value;
            if (y.HasValue) VerticalOffset = Math.Min(y.Value, ScrollableHeight);
            if (zoom.HasValue) ZoomFactor = zoom.Value;
            AnimationDisabled = disableAnimation;
        }
    }

    private const double PageBorderThickness = 1;
    private readonly Document document = new Document();
    private readonly Scroller DocumentScroller = new Scroller();
    private readonly ScrollActivity scrollActivity = new ScrollActivity();
    private readonly List<Page> pageViews = new List<Page> { new Page(900), new Page(900), new Page(180) };
    private readonly double[] pageTops = { 0, 920, 1840 };
    private bool fitPageToViewport, initialReadingViewPending = true;
    private uint? pageNumberJumpTarget;
    private uint pageIndex;
    private object pendingLayoutAnchor = new object();
    private void FitToWindow(bool animated) { ScrollToPage(pageIndex, animated); }
    private void UpdateThumbnailSelection() { }
    private void EvictFarPages() { }
    private void UpdateUi() { }
    private void UpdatePageIndicators() { }
    private int PageAtOffset(double offset)
    {
        var index = Array.BinarySearch(pageTops, offset);
        return index >= 0 ? index : Math.Max(0, ~index - 1);
    }

    private void CheckNavigation()
    {
        GoToPage(2, jumpByNumber: true);
        UpdateCurrentPageFromScroll();
        if (pageIndex != 2 || pageNumberJumpTarget != 2 || DocumentScroller.VerticalOffset != 1500 ||
            !DocumentScroller.AnimationDisabled || initialReadingViewPending || pendingLayoutAnchor != null)
            throw new Exception("A numeric jump did not retain the short destination at the clamped offset.");

        DocumentScroller.ZoomFactor = 2;
        DocumentScroller.ScrollableHeight = 3440;
        GoToPage(1, linkPosition: new Point(.25, .50));
        UpdateCurrentPageFromScroll();
        if (pageIndex != 1 || pageNumberJumpTarget.HasValue || DocumentScroller.AnimationDisabled ||
            DocumentScroller.HorizontalOffset != 302 || DocumentScroller.VerticalOffset != 2742)
            throw new Exception("A link did not clear the numeric target and use its coordinates at the current zoom.");

        DocumentScroller.VerticalOffset = 0;
        UpdateCurrentPageFromScroll();
        if (pageIndex != 0) throw new Exception("Continuous scrolling retained the earlier destination.");

        fitPageToViewport = true;
        GoToPage(2, jumpByNumber: true);
        UpdateCurrentPageFromScroll();
        if (pageIndex != 2 || pageNumberJumpTarget != 2 || !DocumentScroller.AnimationDisabled)
            throw new Exception("Fit mode lost a numeric destination at the clamped offset.");
        GoToPage(1, linkPosition: new Point(.25, .50));
        if (pageNumberJumpTarget.HasValue || DocumentScroller.AnimationDisabled || DocumentScroller.VerticalOffset != 1840)
            throw new Exception("Link navigation did not preserve whole-page fit after a numeric jump.");
    }

    private static void Main()
    {
        uint result;
        if (!TryReadPageNumber("1", 5, out result) || result != 1 ||
            !TryReadPageNumber(" \uFF13 ", 5, out result) || result != 3 ||
            !TryReadPageNumber("005", 5, out result) || result != 5 ||
            !TryReadPageNumber("4294967295", uint.MaxValue, out result) || result != uint.MaxValue)
            throw new Exception("A valid page number was rejected or changed.");
        foreach (var invalid in new[] { "", "  ", "0", "-1", "6", "1.5", "1,000", "1e1", "4294967296" })
        {
            if (TryReadPageNumber(invalid, 5, out result)) throw new Exception("Invalid page number: " + invalid);
        }
        if (TryReadPageNumber("4294967296", uint.MaxValue, out result)) throw new Exception("Overflow accepted.");
        new PageJumpTests().CheckNavigation();
        Console.WriteLine("PASS: page number input, clamped jumps, embedded destinations, fit and continuous scrolling.");
    }
}
"@ | Set-Content -LiteralPath $test -Encoding UTF8
$exe = Join-Path $output 'PageJumpTests.exe'
& (& (Join-Path $PSScriptRoot 'Get-TestCSharpCompiler.ps1')) /nologo /target:exe "/out:$exe" $test
if ($LASTEXITCODE) { throw 'Could not compile the page number regression.' }
& $exe
if ($LASTEXITCODE) { throw 'Page number regression failed.' }
