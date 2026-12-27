using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.UI.Popups;
using Windows.UI.StartScreen;
using Windows.UI.Xaml;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private static readonly Uri PinnedDocumentLogo = new Uri("ms-appx:///Assets/Square150x150Logo.png");
        private static readonly SemaphoreSlim PinChanges = new SemaphoreSlim(1, 1);
        private bool pinRequestPending;
        private bool pinActivationPending;

        private async void ReaderMoreFlyout_Opening(object sender, object e)
        {
            if (App.IsXbox) return;
            var file = document == null ? null : currentFile;
            CompactDocument.Visibility = compactLayout && file != null ? Visibility.Visible : Visibility.Collapsed;
            CompactDocument.Text = FileNameText.Text;
            PinDocumentCommand.Text = L.Get("PinPdfToStart");
            PinDocumentCommand.IsEnabled = false;
            if (file == null || pinRequestPending || PinChanges.CurrentCount == 0) return;

            try
            {
                var pins = await GetDocumentPinIdsAsync();
                var id = await FindDocumentPinAsync(file, pins);
                if (file != currentFile || document == null || pinRequestPending || PinChanges.CurrentCount == 0) return;
                PinDocumentCommand.Text = L.Get(id == null ? "PinPdfToStart" : "UnpinPdfFromStart");
                PinDocumentCommand.IsEnabled = true;
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("PDF Start pins: " + ex.Message); }
        }

        private async void PinDocumentCommand_Click(object sender, RoutedEventArgs e)
        {
            var file = document == null ? null : currentFile;
            // A grant reserved by an unfinished Start confirmation must not look stale to another window.
            if (file == null || pinRequestPending || !await PinChanges.WaitAsync(0)) return;
            pinRequestPending = true;
            bool unpinning = false;

            try
            {
                var pins = await GetDocumentPinIdsAsync();
                var id = await FindDocumentPinAsync(file, pins);
                if (file != currentFile || document == null) return;
                var access = StorageApplicationPermissions.FutureAccessList;
                unpinning = id != null;

                if (unpinning)
                {
                    if (await new SecondaryTile(id).RequestDeleteAsync() && access.ContainsItem(id))
                        access.Remove(id);
                }
                else
                {
                    // A tile removed from Start no longer needs its saved file grant.
                    var staleTokens = new List<string>();
                    foreach (var entry in access.Entries)
                    {
                        if (PinnedPdfTileId.IsDocumentTile(entry.Token) && !pins.Contains(entry.Token) &&
                            !SecondaryTile.Exists(entry.Token))
                            staleTokens.Add(entry.Token);
                    }

                    foreach (var token in staleTokens) access.Remove(token);

                    id = PinnedPdfTileId.Create();
                    var name = string.IsNullOrEmpty(file.DisplayName) ? file.Name : file.DisplayName;
                    var tile = new SecondaryTile(id, name, id, PinnedDocumentLogo, TileSize.Square150x150);
                    tile.VisualElements.ShowNameOnSquare150x150Logo = true;
                    // The grant must exist before Start can expose the new shortcut.
                    access.AddOrReplace(id, file);
                    var created = false;
                    try { created = await tile.RequestCreateAsync(); }
                    finally
                    {
                        if (!created && !SecondaryTile.Exists(id) && access.ContainsItem(id))
                            access.Remove(id);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("PDF Start pin request: " + ex.Message);
                await new MessageDialog(L.Get(unpinning ? "UnpinPdfFailed" : "PinPdfFailed"), L.Get("ErrorTitle")).ShowAsync();
            }
            finally
            {
                pinRequestPending = false;
                PinChanges.Release();
            }
        }

        private static async Task<HashSet<string>> GetDocumentPinIdsAsync()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var tile in await SecondaryTile.FindAllAsync())
            {
                if (PinnedPdfTileId.IsDocumentTile(tile.TileId))
                    ids.Add(tile.TileId);
            }
            return ids;
        }

        private static async Task<string> FindDocumentPinAsync(StorageFile file, HashSet<string> ids)
        {
            var access = StorageApplicationPermissions.FutureAccessList;
            foreach (var id in ids)
            {
                if (!access.ContainsItem(id)) continue;
                try
                {
                    var pinned = await access.GetFileAsync(id, AccessCacheOptions.DisallowUserInput);
                    if (pinned.IsEqual(file)) return id;
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("PDF Start pin lookup: " + ex.Message); }
            }
            return null;
        }

        internal async void OpenPinnedDocument(string id)
        {
            if (pinActivationPending) return;
            pinActivationPending = true;
            var original = currentFile;
            var originalToken = activeRenderToken;
            try
            {
                StorageFile file;
                try
                {
                    if (!PinnedPdfTileId.IsDocumentTile(id) || !SecondaryTile.Exists(id))
                        throw new InvalidOperationException();
                    file = await StorageApplicationPermissions.FutureAccessList.GetFileAsync(id, AccessCacheOptions.DisallowUserInput);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("Pinned PDF activation: " + ex.Message);
                    if (originalToken == activeRenderToken)
                        await new MessageDialog(L.Get("PinnedPdfUnavailable"), L.Get("ErrorTitle")).ShowAsync();
                    return;
                }

                if (originalToken != activeRenderToken ||
                    (document != null && original != null && original.IsEqual(file))) return;
                await OpenDocumentRequestAsync(file);
            }
            catch (Exception ex)
            {
                FileNameText.Text = L.Format("OpenFailed", ex.Message);
            }
            finally { pinActivationPending = false; }
        }
    }
}
