using System;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.System;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace LitePdfViewer
{
    internal sealed partial class DocumentTabsHost
    {
        private static Button IconButton(string glyph, string name)
        {
            var button = new Button { Width = 30, Height = 30, MinWidth = 0, MinHeight = 0,
                Padding = new Thickness(0), BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(Colors.Transparent),
                Content = new FontIcon { FontFamily = new FontFamily("Segoe MDL2 Assets"), Glyph = glyph, FontSize = 12 } };
            AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
            return button;
        }

        internal void RefreshTheme()
        {
            if (activeTab == null) return;
            RequestedTheme = ActiveReader.RequestedTheme;
            Background = ActiveReader.CanvasColor;
            foreach (var tab in tabs) PaintTab(tab);
        }

        private void PaintTab(DocumentTab tab)
        {
            if (activeTab == null) return;
            tab.Header.Background = tab == activeTab ? ActiveReader.ToolbarColor :
                tab.Hover ? ActiveReader.HoverColor : new SolidColorBrush(Colors.Transparent);
            tab.Label.FontWeight = tab == activeTab ? Windows.UI.Text.FontWeights.SemiBold : Windows.UI.Text.FontWeights.Normal;
        }

        internal void SetPresenting(bool value)
        {
            presenting = value;
            LayoutCaption();
        }

        private void LayoutCaption()
        {
            if (activeTab == null) return;
            bool multi = tabs.Count > 1;
            bool compact = !App.IsXbox && MainPage.UseCompactLayout(ActualWidth);
            bool separateTitle = compact && !multi && title.SystemOverlayRightInset + title.SystemOverlayLeftInset > 0;
            caption.Visibility = (multi || separateTitle) && !presenting ? Visibility.Visible : Visibility.Collapsed;
            rail.Visibility = add.Visibility = multi ? Visibility.Visible : Visibility.Collapsed;
            narrowTitle.Visibility = separateTitle ? Visibility.Visible : Visibility.Collapsed;
            narrowTitle.Text = activeTab.Label.Text;
            if (presenting) { if (!App.IsXbox) Window.Current.SetTitleBar(null); return; }
            var left = title?.SystemOverlayLeftInset ?? 0;
            var right = title?.SystemOverlayRightInset ?? 0;
            caption.Height = Math.Max((compact || App.IsXbox) && multi ? 44 : 36, title?.Height ?? 0);
            add.Width = add.Height = compact || App.IsXbox ? 44 : 30;
            caption.Margin = new Thickness(left, 0, right + 6, 0);
            Grid.SetColumnSpan(dragRegion, 2);
            ActiveReader.ConfigureCaption(multi || separateTitle, left, right, title?.Height ?? 0, compact);
            if (separateTitle) Window.Current.SetTitleBar(dragRegion);
            if (multi)
            {
                if (!App.IsXbox) Window.Current.SetTitleBar(dragRegion);
                var space = Math.Max(110, ActualWidth - left - right - 96);
                rail.MaxWidth = space;
                var width = Math.Max(106, Math.Min(206, Math.Floor(space / tabs.Count) - 3));
                foreach (var tab in tabs) tab.Header.Width = width;
                EnsureSelectedVisible();
            }
            RefreshTheme();
        }

        private void EnsureSelectedVisible()
        {
            if (activeTab == null || tabs.Count < 2 || rail.ViewportWidth <= 0) return;
            double width = activeTab.Header.Width;
            double start = tabs.IndexOf(activeTab) * (width + 3);
            double end = start + width;
            if (start < rail.HorizontalOffset || end > rail.HorizontalOffset + rail.ViewportWidth)
                rail.ChangeView(start < rail.HorizontalOffset ? start : end - rail.ViewportWidth, null, null, true);
        }

        private async void TabKey(object sender, KeyRoutedEventArgs e)
        {
            if (presenting || !CanPresent || activeTab == null) return;
            var window = Window.Current.CoreWindow;
            if (!window.GetKeyState(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down) ||
                window.GetKeyState(VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down)) return;
            bool shift = window.GetKeyState(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);
            if (e.Key == VirtualKey.Tab)
            {
                e.Handled = true;
                SelectTab(tabs[(tabs.IndexOf(activeTab) + (shift ? tabs.Count - 1 : 1)) % tabs.Count]);
            }
            else if (e.Key == VirtualKey.W && !shift)
            {
                e.Handled = true;
                await CloseAsync(activeTab);
            }
            else if (e.Key == VirtualKey.T)
            {
                e.Handled = true;
                if (!shift) await ActiveReader.PickTabAsync();
                else await ReopenAsync();
            }
        }

        internal bool CanReopen { get { return closed.Count > 0 && CanPresent; } }

        internal void CycleXboxTab()
        {
            if (CanPresent && tabs.Count > 1) SelectTab(tabs[(tabs.IndexOf(activeTab) + 1) % tabs.Count]);
        }

        internal async Task ReopenAsync()
        {
            if (closed.Count == 0) return;
            var entry = closed[closed.Count - 1];
            await OpenAsync(entry.File, entry.Position);
        }

        // Only a live drag initiated by this process can transfer a file lease.
        // UWP views own separate UI threads. Never reparent a reader between them.
        private sealed class TabDrag
        {
            internal string Format = "uwPDF.Tab." + Guid.NewGuid().ToString("N");
            internal volatile DocumentTabsHost Destination;
            internal int Index = -1;
        }
        private static volatile TabDrag drag;

        private void EnableDrag(UIElement handle, DocumentTab tab)
        {
            TabDrag operation = null;
            handle.CanDrag = true;
            handle.DragStarting += (sender, e) =>
            {
                if (!CanPresent || !tab.Reader.TabHasDocument || presenting) { e.Cancel = true; return; }
                operation = new TabDrag();
                drag = operation;
                e.Data.SetData(operation.Format, operation.Format);
                e.Data.RequestedOperation = DataPackageOperation.Move;
            };
            handle.DropCompleted += async (sender, e) =>
            {
                var completed = operation;
                operation = null;
                if (completed == null || drag != completed) return;
                drag = null;
                if (completed.Destination == this)
                {
                    if (completed.Index >= 0 && tabs.Contains(tab))
                    {
                        tabs.Remove(tab);
                        strip.Children.Remove(tab.Header);
                        int index = Math.Min(completed.Index, tabs.Count);
                        tabs.Insert(index, tab);
                        strip.Children.Insert(index, tab.Header);
                        SelectTab(tab);
                        LayoutCaption();
                    }
                    return;
                }
                if (completed.Destination == null)
                {
                    var core = Window.Current.CoreWindow;
                    if (tabs.Count < 2 || core.Bounds.Contains(core.PointerPosition) ||
                        core.GetKeyState(VirtualKey.Escape).HasFlag(CoreVirtualKeyStates.Down)) return;
                }
                await MoveAsync(tab, completed.Destination);
            };
        }

        private void OnDragOver(object sender, DragEventArgs e)
        {
            if (presenting || !CanPresent) return;
            var current = drag;
            if (current != null && e.DataView.Contains(current.Format)) e.AcceptedOperation = DataPackageOperation.Move;
            else if (e.DataView.Contains(StandardDataFormats.StorageItems)) e.AcceptedOperation = DataPackageOperation.Copy;
            else return;
            e.Handled = true;
        }

        private async void OnDrop(object sender, DragEventArgs e)
        {
            if (presenting || !CanPresent) return;
            var current = drag;
            if (current != null && e.DataView.Contains(current.Format))
            {
                if (tabs.Count > 1 && e.GetPosition(this).Y <= caption.Height)
                    current.Index = (int)Math.Max(0, e.GetPosition(strip).X / (tabs[0].Header.Width + 3));
                current.Destination = this;
                e.AcceptedOperation = DataPackageOperation.Move;
                e.Handled = true;
                return;
            }
            if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
            e.Handled = true;
            var deferral = e.GetDeferral();
            try
            {
                var items = await e.DataView.GetStorageItemsAsync();
                foreach (var item in items)
                {
                    var file = item as StorageFile;
                    if (file != null && string.Equals(file.FileType, ".pdf", StringComparison.OrdinalIgnoreCase))
                        await OpenAsync(file);
                }
            }
            catch (Exception ex) { await ActiveReader.ReportWindowProblemAsync(ex.Message); }
            finally { deferral.Complete(); }
        }

        internal sealed class Transfer
        {
            internal StorageFile File;
            internal object Owner;
            internal MainPage.ReadingPosition Position;
            internal bool Accepted;
            internal int DestinationId;
        }

        private async Task MoveAsync(DocumentTab tab, DocumentTabsHost destination)
        {
            int? mergeTarget = null;
            if (!sessionChanges.Wait(0)) return;
            try
            {
                if (windowClosed || !tabs.Contains(tab) || !tab.Reader.TabHasDocument) return;
                SelectTab(tab);
                if (!await tab.Reader.PrepareMoveAsync()) return;
                var move = new Transfer { File = tab.File, Owner = tab, Position = tab.Reader.CapturePosition() };
                readerArea.IsEnabled = false;
                var app = (App)Application.Current;
                if (destination == null) await app.OpenInNewWindowAsync(tab.File, move);
                else await app.DeliverAsync(destination, move);
                if (!move.Accepted) { await ActiveReader.ReportWindowProblemAsync(L.Get("NewWindowUnavailable")); return; }
                var index = tabs.IndexOf(tab);
                await tab.Reader.ReleaseDocumentTabAsync();
                readerArea.Content = null;
                activeTab = null;
                tabs.RemoveAt(index);
                strip.Children.Remove(tab.Header);
                SelectTab(tabs.Count == 0 ? AddTab(new DocumentTab()) : tabs[Math.Min(index, tabs.Count - 1)]);
                if (activeTab.File == null && destination != null) mergeTarget = move.DestinationId;
            }
            catch (Exception ex) { await ActiveReader.ReportWindowProblemAsync(ex.Message); }
            finally { readerArea.IsEnabled = true; sessionChanges.Release(); }

            // Consolidated can synchronously begin closing this host. Release the session gate first.
            if (mergeTarget.HasValue)
            {
                try
                {
                    await ApplicationViewSwitcher.SwitchAsync(mergeTarget.Value, ApplicationView.GetForCurrentView().Id,
                        ApplicationViewSwitchingOptions.ConsolidateViews);
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Consolidate empty view: " + ex.Message); }
            }
        }

        internal async Task ReceiveAsync(Transfer move)
        {
            if (!sessionChanges.Wait(0)) return;
            var previous = activeTab;
            DocumentTab incoming = null;
            try
            {
                if (windowClosed || presenting) return;
                readerArea.IsHitTestVisible = false;
                incoming = previous.File == null ? previous : AddTab(new DocumentTab());
                incoming.File = move.File;
                UpdateHeader(incoming);
                SelectTab(incoming);
                await incoming.Reader.LoadTabDocumentAsync(move.File);
                if (!incoming.Reader.TabHasDocument) return;
                if (!await incoming.Reader.RestorePositionAsync(move.Position)) return;
                var key = MainPage.DocumentWindowKey(move.File);
                move.DestinationId = ApplicationView.GetForCurrentView().Id;
                if (!documents.Transfer(key, move.Owner, incoming)) return;
                incoming.LeaseKey = key;
                move.Accepted = true;
            }
            finally
            {
                try
                {
                    if (!move.Accepted && incoming != null)
                    {
                        await incoming.Reader.ReleaseDocumentTabAsync();
                        tabs.Remove(incoming);
                        strip.Children.Remove(incoming.Header);
                        activeTab = null;
                        readerArea.Content = null;
                        SelectTab(previous == incoming ? AddTab(new DocumentTab()) : previous);
                    }
                }
                finally { readerArea.IsHitTestVisible = true; sessionChanges.Release(); }
            }
        }
    }

    public sealed partial class MainPage
    {
        internal Brush CanvasColor { get { return MainChrome.Background; } }
        internal Brush ToolbarColor { get { return ReaderToolbar.Background; } }
        internal Brush HoverColor { get { return ReaderToolbarDivider.Fill; } }
    }
}
