using System;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        internal DocumentTabsHost TabHost { get; set; }
        internal UIElement FileDragHandle { get { return FileTitleRegion; } }
        internal void EndTabPresentation() { StopPresentation(); }
        internal Task PickTabAsync() { return OpenViaPickerAsync(); }
        internal void ConfigureCaption(bool tabs, double left, double right, double height, bool compact)
        {
            if (App.IsXbox)
            {
                FileNameText.Visibility = tabs ? Visibility.Collapsed : Visibility.Visible;
                return;
            }
            SetCompactLayout(compact);
            MainCommandBar.Height = compact ? 48 : tabs ? 40 : Math.Max(40, height);
            ReaderToolbar.Margin = tabs ? new Thickness(0) : new Thickness(left, 0, right, 0);
            FileNameText.Visibility = tabs ? Visibility.Collapsed : Visibility.Visible;
            if (!tabs) Window.Current.SetTitleBar(WindowDragRegion);
        }

        internal sealed class ReadingPosition
        {
            internal double X, Y;
            internal float Zoom;
            internal uint Page;
            internal bool Fit, Thumbnails;
        }

        internal ReadingPosition CapturePosition()
        {
            return new ReadingPosition { Page = pageIndex, Fit = fitPageToViewport, Thumbnails = compactLayout ? (thumbnailPreference ?? document.PageCount > 1) : thumbsRequested,
                X = restoreTabView ? tabHorizontal : DocumentScroller.HorizontalOffset,
                Y = restoreTabView ? tabVertical : DocumentScroller.VerticalOffset,
                Zoom = restoreTabView ? tabZoom : DocumentScroller.ZoomFactor };
        }

        // ChangeView queues work on the compositor. Retain the source lease until
        // the receiving view has actually applied the requested zoom and offsets.
        internal async Task<bool> RestorePositionAsync(ReadingPosition position)
        {
            var completed = new TaskCompletionSource<bool>();
            EventHandler<ScrollViewerViewChangedEventArgs> observed = (s, e) =>
            {
                if (!e.IsIntermediate && PositionMatches(position)) completed.TrySetResult(true);
            };
            DocumentScroller.ViewChanged += observed;
            try
            {
                RestorePosition(position);
                if (PositionMatches(position)) return true;
                return await Task.WhenAny(completed.Task, Task.Delay(TimeSpan.FromSeconds(4))) == completed.Task;
            }
            finally { DocumentScroller.ViewChanged -= observed; }
        }

        private bool PositionMatches(ReadingPosition position)
        {
            var zoom = position.Fit ? FitZoom(GetFitReferencePage(), false) : position.Zoom;
            var x = position.Fit ? 0 : position.X;
            var y = position.Fit ? TopOfPage(Math.Min(position.Page, document.PageCount - 1), zoom) : position.Y;
            return Math.Abs(DocumentScroller.ZoomFactor - zoom) < .005 &&
                Math.Abs(DocumentScroller.HorizontalOffset - Math.Min(DocumentScroller.ScrollableWidth, x)) < 1 &&
                Math.Abs(DocumentScroller.VerticalOffset - Math.Min(DocumentScroller.ScrollableHeight, y)) < 1;
        }

        private void RestorePosition(ReadingPosition position)
        {
            // Sidebar layout can trigger a refit before the saved zoom is applied.
            fitPageToViewport = false;
            thumbnailPreference = position.Thumbnails;
            SetThumbsVisible(!compactLayout && position.Thumbnails);
            UpdateLayout();
            initialReadingViewPending = false;
            pendingLayoutAnchor = null;
            pageIndex = Math.Min(position.Page, document.PageCount - 1);
            if (position.Fit) FitToWindow(false);
            else
            {
                DocumentScroller.MinZoomFactor = Math.Min(.25f, position.Zoom);
                RequestZoomChange(position.X, position.Y, position.Zoom, true);
            }
            UpdatePageIndicators();
        }

        internal async Task<bool> PrepareMoveAsync()
        {
            if (saveInProgress != null) await saveInProgress;
            return await ConfirmDocumentChangeAsync();
        }

        internal bool TabAllowsWindowResize { get; set; } = true;
        internal bool TabHasDocument { get { return document != null; } }
        internal bool TabHasUnsavedChanges { get { return HasUnsavedChanges(); } }
        internal event EventHandler TabDirtyChanged;
        private bool documentTabActive = true;
        private bool restoreTabView;
        private double tabHorizontal, tabVertical;
        private float tabZoom;

        internal Task LoadTabDocumentAsync(StorageFile file) { return LoadDocumentAsync(file); }

        internal void SuspendDocumentTab()
        {
            StopPresentation();
            documentTabActive = false;
            if (document != null && !restoreTabView)
            {
                tabHorizontal = DocumentScroller.HorizontalOffset;
                tabVertical = DocumentScroller.VerticalOffset;
                tabZoom = DocumentScroller.ZoomFactor;
                restoreTabView = true;
            }
            if (textMenu != null) textMenu.Hide();
            CancelTextHold();
            StopSelectionScroll();
            if (selectionPointer.HasValue) ClearTextSelection();
            ClearInkSelection();
        }

        internal void ResumeDocumentTab()
        {
            documentTabActive = true;
            if (App.IsXbox) FocusXboxReader();
            else DocumentScroller.Focus(FocusState.Programmatic);
            WakeRenderer();
        }

        private void RestoreDocumentTabView()
        {
            if (!documentTabActive || !restoreTabView || DocumentScroller.ViewportWidth <= 0 ||
                Math.Abs(PageStack.ActualHeight - PageStack.Height) > 0.5) return;
            restoreTabView = false;
            RequestZoomChange(tabHorizontal, tabVertical, tabZoom, true);
        }

        internal async Task<bool> CloseDocumentTabAsync()
        {
            if (saveInProgress != null) await saveInProgress;
            if (!await ConfirmDocumentChangeAsync()) return false;
            await ReleaseDocumentTabAsync();
            return true;
        }

        internal async Task<bool> PrepareTabForWindowCloseAsync()
        {
            if (saveInProgress != null)
            {
                try { await saveInProgress; }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Close save: " + ex.Message); }
            }
            await FlushDraftAsync();
            return !HasUnsavedChanges() || draftError == null;
        }

        internal async Task ReleaseDocumentTabAsync()
        {
            await PauseDraftWritesAsync();
            ++activeRenderToken;
            restoreTabView = false;
            documentTabActive = false;
            ResetSearch();
            document = null;
            ResetPageViews();
            ResetThumbnails();
            ReleaseRetiredRenderSurfaces();
            var file = readingCopy;
            readingCopy = null;
            currentFile = null;
            await DeleteTemporaryPdfAsync(file);
        }
    }
}