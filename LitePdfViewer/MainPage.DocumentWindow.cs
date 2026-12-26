using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private readonly SemaphoreSlim windowDocumentChanges = new SemaphoreSlim(1, 1);
        private string windowDocumentKey;
        private string pendingWindowDocumentKey;
        private bool choosingWindowFile;
        private bool readerWindowClosed;

        private static DocumentWindowRegistry WindowDocuments { get { return ((App)Application.Current).WindowDocuments; } }

        internal static string DocumentWindowKey(StorageFile file)
        {
            return string.IsNullOrEmpty(file.Path) ? file.FolderRelativeId : file.Path;
        }

        private static FileOpenPicker CreateDocumentPicker()
        {
            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                ViewMode = PickerViewMode.List
            };
            picker.FileTypeFilter.Add(".pdf");
            return picker;
        }

        private async void NewWindow_Click(object sender, RoutedEventArgs e)
        {
            if (choosingWindowFile) return;
            choosingWindowFile = true;
            try
            {
                var file = await CreateDocumentPicker().PickSingleFileAsync();
                if (file == null) return;
                if (WindowDocuments.IsOpen(DocumentWindowKey(file)))
                    await ReportWindowProblemAsync(L.Get("DocumentAlreadyOpen"));
                else if (!await ((App)Application.Current).OpenInNewWindowAsync(file))
                    await ReportWindowProblemAsync(L.Get("NewWindowUnavailable"));
            }
            catch (Exception ex) { await ReportWindowProblemAsync(ex.Message); }
            finally { choosingWindowFile = false; }
        }

        internal async Task ReportWindowProblemAsync(string message)
        {
            try { await new Windows.UI.Popups.MessageDialog(message, L.Get("ErrorTitle")).ShowAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Reader window notice: " + ex.Message); }
        }

        internal async Task OpenDocumentRequestAsync(StorageFile file)
        {
            if (file == null) return;
            var key = DocumentWindowKey(file);
            await windowDocumentChanges.WaitAsync();
            var previousKey = windowDocumentKey;
            try
            {
                if (readerWindowClosed || StringComparer.OrdinalIgnoreCase.Equals(previousKey, key)) return;
                if (!WindowDocuments.TryOpen(key, this))
                {
                    await ReportWindowProblemAsync(L.Get("DocumentAlreadyOpen"));
                    return;
                }

                StopPresentation();
                pendingWindowDocumentKey = key;
                if (!await ConfirmDocumentChangeAsync() || readerWindowClosed) return;
                await LoadDocumentAsync(file);
                if (readerWindowClosed) return;
                if (document != null && currentFile == file)
                {
                    windowDocumentKey = key;
                    ApplicationView.GetForCurrentView().Title = file.Name;
                }
                else if (document == null)
                {
                    windowDocumentKey = null;
                    ApplicationView.GetForCurrentView().Title = string.Empty;
                }
            }
            catch (Exception ex)
            {
                if (document == null) windowDocumentKey = null;
                if (!readerWindowClosed) await ReportWindowProblemAsync(ex.Message);
            }
            finally
            {
                if (!StringComparer.OrdinalIgnoreCase.Equals(previousKey, windowDocumentKey))
                    WindowDocuments.Close(previousKey, this);
                if (!StringComparer.OrdinalIgnoreCase.Equals(key, windowDocumentKey))
                    WindowDocuments.Close(key, this);
                pendingWindowDocumentKey = null;
                windowDocumentChanges.Release();
            }
        }

        internal async Task<bool> CloseReaderWindowAsync(bool keepReader)
        {
            await windowDocumentChanges.WaitAsync();
            try
            {
                if (saveInProgress != null)
                {
                    try { await saveInProgress; }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Close save: " + ex.Message); }
                }
                await FlushDraftAsync();
                if (HasUnsavedChanges() && draftError != null) return false;
                await PauseDraftWritesAsync();
                if (!keepReader) readerWindowClosed = true;
                ++activeRenderToken;
                document = null;
                ResetSearch();
                ResetPageViews();
                ResetThumbnails();
                ReleaseRetiredRenderSurfaces();
                var copy = readingCopy;
                readingCopy = null;
                currentFile = null;
                await DeleteTemporaryPdfAsync(copy);
                WindowDocuments.Close(windowDocumentKey, this);
                windowDocumentKey = null;
                FileNameText.Text = string.Empty;
                ApplicationView.GetForCurrentView().Title = string.Empty;
                UpdateUi();
                return true;
            }
            finally { windowDocumentChanges.Release(); }
        }

        internal void ReleaseWindowDocumentLeases()
        {
            readerWindowClosed = true;
            WindowDocuments.Close(windowDocumentKey, this);
            WindowDocuments.Close(pendingWindowDocumentKey, this);
            windowDocumentKey = null;
            pendingWindowDocumentKey = null;
        }
    }
}
