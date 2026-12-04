using System;
using System.Globalization;
using System.Threading.Tasks;
using Windows.Data.Pdf;
using Windows.Data.Xml.Dom;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI.Notifications;
using Windows.UI.Xaml;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private const string ReadingTileFolder = "ReadingTile";
        private const string TileCoverSlot = "TileCoverSlot";
        private const string TileImageBase = "ms-appdata:///local/" + ReadingTileFolder + "/";

        private DispatcherTimer tileTimer;
        private ulong tileDocumentToken;
        private uint tilePage = uint.MaxValue;
        private string tileCover;
        private bool tileBusy;

        // Debounce page changes so notification work never holds up scrolling.
        private void ScheduleReadingTile()
        {
            if (document == null || document.PageCount == 0 || currentFile == null ||
                (tileDocumentToken == activeRenderToken && tilePage == pageIndex)) return;
            if (tileTimer == null)
            {
                tileTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
                tileTimer.Tick += async (s, e) => { tileTimer.Stop(); await UpdateReadingTileAsync(); };
            }
            tileTimer.Stop();
            tileTimer.Start();
        }

        private async Task UpdateReadingTileAsync()
        {
            if (tileBusy || document == null || document.PageCount == 0 || currentFile == null ||
                (tileDocumentToken == activeRenderToken && tilePage == pageIndex)) return;

            tileBusy = true;
            var token = activeRenderToken;
            var pdf = document;
            var index = pageIndex;
            var name = currentFile.Name;
            try
            {
                var updater = TileUpdateManager.CreateTileUpdaterForApplication();
                if (updater.Setting != NotificationSetting.Enabled) return;

                var folder = await ApplicationData.Current.LocalFolder.CreateFolderAsync(ReadingTileFolder, CreationCollisionOption.OpenIfExists);
                if (token != activeRenderToken || index != pageIndex) return;
                var cover = tileCover;
                var newSlot = -1;
                if (tileDocumentToken != token || cover == null)
                {
                    // Leave the published cover available while rendering its replacement.
                    var slotValue = ApplicationData.Current.LocalSettings.Values[TileCoverSlot];
                    newSlot = slotValue is int && (int)slotValue == 1 ? 0 : 1;
                    var coverName = "cover" + newSlot.ToString(CultureInfo.InvariantCulture) + ".png";
                    if (!await WriteReadingTileCoverAsync(folder, coverName, pdf, token)) return;
                    cover = TileImageBase + coverName;
                }

                var barName = await GetReadingTileBarAsync(folder, index, pdf.PageCount);
                if (token != activeRenderToken || index != pageIndex) return;

                var xml = new XmlDocument();
                xml.LoadXml(ReadingTileContent.Build(name, L.Format("TileReadingProgress", index + 1, pdf.PageCount),
                    cover, TileImageBase + barName));
                updater.EnableNotificationQueue(false);
                updater.Update(new TileNotification(xml) { ExpirationTime = DateTimeOffset.Now.AddDays(7) });
                if (newSlot >= 0) ApplicationData.Current.LocalSettings.Values[TileCoverSlot] = newSlot;
                tileCover = cover;
                tileDocumentToken = token;
                tilePage = index;
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Reading tile: " + ex.Message); }
            finally
            {
                tileBusy = false;
                if (token != activeRenderToken || index != pageIndex) ScheduleReadingTile();
            }
        }

        private async Task<bool> WriteReadingTileCoverAsync(StorageFolder folder, string name, PdfDocument pdf, ulong token)
        {
            using (var rendered = new InMemoryRandomAccessStream())
            {
                uint width, height;
                await renderGate.WaitAsync();
                try
                {
                    if (token != activeRenderToken) return false;
                    using (var page = pdf.GetPage(0))
                    {
                        ReadingTileContent.FitCover(page.Size.Width, page.Size.Height, out width, out height);
                        await page.RenderToStreamAsync(rendered, new PdfPageRenderOptions
                        {
                            DestinationWidth = width,
                            DestinationHeight = height
                        });
                    }
                }
                finally { renderGate.Release(); }

                if (token != activeRenderToken) return false;
                rendered.Seek(0);
                var decoder = await BitmapDecoder.CreateAsync(rendered);
                // The PDF stream may contain additional pixels on a scaled display.
                var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight,
                    new BitmapTransform { ScaledWidth = width, ScaledHeight = height, InterpolationMode = BitmapInterpolationMode.Fant },
                    ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
                var file = await folder.CreateFileAsync(name, CreationCollisionOption.ReplaceExisting);
                await WriteTilePngAsync(file, width, height, data.DetachPixelData());
                return true;
            }
        }

        private static async Task<string> GetReadingTileBarAsync(StorageFolder folder, uint index, uint pageCount)
        {
            const int width = 280;
            const int height = 4;
            var percent = (int)Math.Round((index + 1) * 100.0 / pageCount);
            var name = "progress" + percent.ToString(CultureInfo.InvariantCulture) + ".png";
            if (await folder.TryGetItemAsync(name) != null) return name;

            // A raster bar also works on the Windows 10 1607 package baseline.
            var pixels = new byte[width * height * 4];
            var filled = width * percent / 100;
            for (var pixel = 0; pixel < width * height; pixel++)
            {
                var brightness = (byte)(pixel % width < filled ? 255 : 130);
                var output = pixel * 4;
                pixels[output] = pixels[output + 1] = pixels[output + 2] = brightness;
                pixels[output + 3] = 255;
            }
            var file = await folder.CreateFileAsync(name, CreationCollisionOption.ReplaceExisting);
            try { await WriteTilePngAsync(file, width, height, pixels); }
            catch
            {
                await file.DeleteAsync();
                throw;
            }
            return name;
        }

        private static async Task WriteTilePngAsync(StorageFile file, uint width, uint height, byte[] pixels)
        {
            using (var stream = await file.OpenAsync(FileAccessMode.ReadWrite))
            {
                stream.Size = 0;
                var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
                encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight, width, height, 96, 96, pixels);
                await encoder.FlushAsync();
            }
        }
    }
}
