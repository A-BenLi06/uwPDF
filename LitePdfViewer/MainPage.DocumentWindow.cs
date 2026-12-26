using System;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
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
                    await ((DocumentTabsHost)Window.Current.Content).OpenAsync(file);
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
    }
}
