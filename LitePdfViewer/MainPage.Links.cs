using System;
using System.Diagnostics;
using Windows.Devices.Input;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Input;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private int pdfLinkRequest;

        private static bool HasPdfLinkModifier()
        {
            var window = Window.Current.CoreWindow;
            return (window.GetKeyState(VirtualKey.Control) & CoreVirtualKeyStates.Down) != 0 &&
                (window.GetKeyState(VirtualKey.Menu) & CoreVirtualKeyStates.Down) == 0;
        }

        private async void PdfLinkTapped(PageView view, TappedRoutedEventArgs e)
        {
            if (e.PointerDeviceType != PointerDeviceType.Mouse || currentInkTool != InkTool.None || !HasPdfLinkModifier()) return;
            var source = textSource;
            var layer = view.SelectionLayer;
            if (source == null || layer == null || view.LayoutWidth <= 0 || view.LayoutHeight <= 0) return;

            e.Handled = true;
            var position = e.GetPosition(layer);
            var pagePoint = new Point(position.X / view.LayoutWidth, position.Y / view.LayoutHeight);
            var token = activeRenderToken;
            var interaction = selectionInteraction;
            var request = ++pdfLinkRequest;

            try
            {
                var links = await source.ReadPageLinksAsync(view.Index);
                if (links == null || token != activeRenderToken || layer != view.SelectionLayer ||
                    interaction != selectionInteraction || request != pdfLinkRequest || currentInkTool != InkTool.None) return;

                foreach (var link in links)
                {
                    if (!link.Bounds.Contains(pagePoint)) continue;
                    if (link.DestinationPage >= 0)
                    {
                        GoToPage((uint)link.DestinationPage, new Point(link.DestinationX, link.DestinationY));
                        return;
                    }

                    Uri uri;
                    if (Uri.TryCreate(link.ExternalUri, UriKind.Absolute, out uri) && !string.IsNullOrEmpty(uri.Host) &&
                        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
                    {
                        await Launcher.LaunchUriAsync(uri);
                        return;
                    }
                }
            }
            catch (Exception error) { Debug.WriteLine("PDF link: " + error.Message); }
        }
    }
}
