using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private readonly SemaphoreSlim windowDocumentChanges = new SemaphoreSlim(1, 1);
        private string windowDocumentKey;
        private bool closingWindow;
        private bool choosingWindowFile;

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

        private async Task ReportWindowProblemAsync(string message)
        {
            await new Windows.UI.Popups.MessageDialog(message, L.Get("ErrorTitle")).ShowAsync();
        }

        internal async Task OpenWindowDocumentAsync(StorageFile file)
        {
            await windowDocumentChanges.WaitAsync();
            var key = DocumentWindowKey(file);
            var previousKey = windowDocumentKey;
            try
            {
                if (closingWindow || StringComparer.OrdinalIgnoreCase.Equals(previousKey, key)) return;
                if (!WindowDocuments.TryOpen(key, this))
                {
                    await ReportWindowProblemAsync(L.Get("DocumentAlreadyOpen"));
                    return;
                }

                if (!await ConfirmWindowDocumentChangeAsync()) return;
                await LoadDocumentAsync(file);
                if (document != null && currentFile == file)
                {
                    windowDocumentKey = key;
                    Windows.UI.ViewManagement.ApplicationView.GetForCurrentView().Title = file.Name;
                }
                else if (document == null) windowDocumentKey = null;
            }
            finally
            {
                if (!StringComparer.OrdinalIgnoreCase.Equals(previousKey, windowDocumentKey))
                    WindowDocuments.Close(previousKey, this);
                if (!StringComparer.OrdinalIgnoreCase.Equals(key, windowDocumentKey))
                    WindowDocuments.Close(key, this);
                windowDocumentChanges.Release();
            }
        }

        internal async Task<bool> CloseReaderWindowAsync()
        {
            await windowDocumentChanges.WaitAsync();
            closingWindow = true;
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
                Windows.UI.ViewManagement.ApplicationView.GetForCurrentView().Title = string.Empty;
                UpdateUi();
                return true;
            }
            finally
            {
                closingWindow = false;
                windowDocumentChanges.Release();
            }
        }
    }
}
