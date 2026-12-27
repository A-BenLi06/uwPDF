using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private const string SamplePdfUri = "ms-appx:///TestAssets/SkimSample.pdf";
        private void InitializeXboxReaderFeatures()
        {
            if (!App.IsXbox) return;

            ConfigureXboxLayout();
            OpenInNewWindowCommand.Visibility = Visibility.Collapsed;
            ShowInExplorerCommand.Visibility = Visibility.Collapsed;
            ShareButton.Visibility = Visibility.Collapsed;
            PrintCommand.Visibility = Visibility.Collapsed;
            HistoryCommand.Visibility = Visibility.Collapsed;
            PinDocumentCommand.Visibility = Visibility.Collapsed;
            AnnotationToolsButton.Visibility = Visibility.Collapsed;
            SaveButton.Visibility = Visibility.Collapsed;
            OcrCommand.Visibility = Visibility.Collapsed;

            var localFiles = new MenuFlyoutItem { Text = L.Get("OpenLocalPdf") };
            localFiles.Click += async (sender, args) => await OpenLocalPdfAsync();
            ReaderMoreFlyout.Items.Insert(0, localFiles);
            var reopen = new MenuFlyoutItem { Text = L.Get("ReopenTab") };
            reopen.Click += async (s, e) => await TabHost.ReopenAsync();
            ReaderMoreFlyout.Items.Insert(1, reopen);
            ReaderMoreFlyout.Opening += (s, e) => reopen.IsEnabled = TabHost.CanReopen;
            XboxLocalButton.Content = localFiles.Text;
            XboxLocalButton.Click += async (s, e) => await OpenLocalPdfAsync();
        }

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

        private async Task<StorageFile> PickDocumentAsync()
        {
            if (choosingWindowFile) return null;
            choosingWindowFile = true;
            try { return await CreateDocumentPicker().PickSingleFileAsync(); }
            catch (Exception ex)
            {
                await ReportWindowProblemAsync(L.Format("OpenFailed", ex.Message));
                return null;
            }
            finally { choosingWindowFile = false; }
        }

        private async Task OpenLocalPdfAsync()
        {
            if (choosingWindowFile) return;
            choosingWindowFile = true;
            try
            {
                var files = (await ApplicationData.Current.LocalFolder.GetFilesAsync())
                    .Where(file => string.Equals(file.FileType, ".pdf", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(file => file.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
                var names = files.Select(file => file.Name).ToList();
                names.Add(L.Get("SamplePdf"));

                var list = new ListView { ItemsSource = names, MaxHeight = 225 };
                var dialog = new ContentDialog
                {
                    Title = L.Get("OpenLocalPdf"),
                    Content = list,
                    PrimaryButtonText = L.Get("Ok"),
                    SecondaryButtonText = L.Get("Cancel"),
                    IsPrimaryButtonEnabled = false
                };
                list.SelectionChanged += (sender, args) => dialog.IsPrimaryButtonEnabled = list.SelectedIndex >= 0;
                dialog.Opened += (sender, args) =>
                {
                    list.SelectedIndex = 0;
                    list.Focus(FocusState.Keyboard);
                };
                if (await ShowReaderDialogAsync(dialog) != ContentDialogResult.Primary) return;

                var index = list.SelectedIndex;
                if (index < 0) return;
                var selectedFile = index < files.Count ? files[index] : await StorageFile.GetFileFromApplicationUriAsync(new Uri(SamplePdfUri));
                await OpenDocumentRequestAsync(selectedFile);
            }
            catch (Exception ex) { await ReportWindowProblemAsync(L.Format("OpenFailed", ex.Message)); }
            finally { choosingWindowFile = false; }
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
