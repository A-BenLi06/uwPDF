using System;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.UI.Xaml;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        internal Func<StorageFile, Task> OpenInDocumentTab { get; set; }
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