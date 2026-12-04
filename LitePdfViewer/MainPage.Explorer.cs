using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Foundation.Metadata;
using Windows.Storage;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private bool openingFileLocation;

        private async void ShowInExplorerCommand_Click(object sender, RoutedEventArgs e)
        {
            var file = currentFile;
            var token = activeRenderToken;
            if (file == null || document == null || openingFileLocation) return;

            openingFileLocation = true;
            HideReaderMore();
            try
            {
                if (!await TryShowFileInExplorerAsync(file, token) && file == currentFile && token == activeRenderToken)
                {
                    await ShowReaderDialogAsync(new ContentDialog
                    {
                        Title = L.Get("ShowInExplorerCommand.Text"),
                        Content = L.Get("FileLocationUnavailable"),
                        PrimaryButtonText = L.Get("Ok")
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("File location notice: " + ex.Message);
            }
            finally
            {
                openingFileLocation = false;
            }
        }

        private async Task<bool> TryShowFileInExplorerAsync(StorageFile file, ulong token)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(file.Path)) return false;
                // Metadata can outlive the source. Open the granted file to verify that it still exists.
                using (await file.OpenReadAsync()) { }
                if (file != currentFile || token != activeRenderToken) return false;

                var folderPath = Path.GetDirectoryName(file.Path);
                if (string.IsNullOrEmpty(folderPath)) return false;
                var options = new FolderLauncherOptions();
                options.ItemsToSelect.Add(file);
#if CPPWINRT_RENDERER
                // Picking or activating a file can grant access to the file without its parent.
                // Use the shell broker with the path on 1809 and later.
                if (ApiInformation.IsApiContractPresent("Windows.Foundation.UniversalApiContract", 7) &&
                    await PdfNative.Rendering.FileExplorer.LaunchFolderPathAsync(folderPath, options)) return true;
#endif
                if (file != currentFile || token != activeRenderToken) return false;
                var parent = await file.GetParentAsync();
                return parent != null && file == currentFile && token == activeRenderToken &&
                    await Launcher.LaunchFolderAsync(parent, options);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Show in File Explorer: " + ex.Message);
                return false;
            }
        }
    }
}
