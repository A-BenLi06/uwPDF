using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.ApplicationModel.Activation;
using Windows.ApplicationModel.Core;
using Windows.Storage;
using Windows.System.Profile;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace LitePdfViewer
{
    sealed partial class App : Application
    {
        internal static bool IsXbox { get; } =
            string.Equals(AnalyticsInfo.VersionInfo.DeviceFamily, "Windows.Xbox", StringComparison.Ordinal);

        internal DocumentWindowRegistry WindowDocuments { get; } = new DocumentWindowRegistry();
        internal ReadingTileOwnership ReadingTiles { get; } = new ReadingTileOwnership();

        private sealed class ReaderWindow
        {
            internal DocumentTabsHost Host;
            internal CoreDispatcher Dispatcher;
            internal int ViewId;
            internal bool Shown;
            internal bool Active;
            internal bool Closing;
        }

        private readonly List<ReaderWindow> readerWindows = new List<ReaderWindow>();

        public App()
        {
#if DEBUG
            UnhandledException += (sender, args) =>
                System.Diagnostics.Debug.WriteLine("Unhandled XAML error: " + args.Exception);
#endif
            InitializeComponent();
            if (IsXbox)
                RequiresPointerMode = ApplicationRequiresPointerMode.WhenRequested;
            else
            {
                ApplicationView.PreferredLaunchWindowingMode = ApplicationViewWindowingMode.PreferredLaunchViewSize;
                ApplicationView.PreferredLaunchViewSize = new Windows.Foundation.Size(800, 600);
            }
            Suspending += OnSuspending;
            Resuming += async (sender, args) =>
                await ForEachReaderAsync(host => { host.RecoverRenderSurfaces(); return Task.CompletedTask; });
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            if (!IsXbox && PinnedPdfTileId.IsActivation(e.Arguments, e.TileId))
            {
                EnsureWindow(null).ActiveReader?.OpenPinnedDocument(e.TileId);
                return;
            }
            EnsureWindow(e.Arguments);
        }

        protected override async void OnFileActivated(FileActivatedEventArgs e)
        {
            var host = EnsureWindow(null);
            foreach (var item in e.Files)
                if (item is StorageFile) await host.OpenAsync((StorageFile)item);
        }

        protected override void OnActivated(IActivatedEventArgs args)
        {
            var host = EnsureWindow(null);
            var protocol = args as ProtocolActivatedEventArgs;
            if (protocol != null) host.ActiveReader?.OpenLaunchArguments(protocol.Uri.AbsoluteUri);
        }

        private DocumentTabsHost EnsureWindow(string arguments)
        {
            var host = Window.Current.Content as DocumentTabsHost;
            if (host == null) host = CreateReaderWindow(false).Host;
            Window.Current.Activate();
            if (!string.IsNullOrWhiteSpace(arguments)) host.ActiveReader?.OpenLaunchArguments(arguments);
            return host;
        }

        private ReaderWindow CreateReaderWindow(bool secondary)
        {
            var window = Window.Current;
            var view = ApplicationView.GetForCurrentView();
            var reader = new ReaderWindow { Host = new DocumentTabsHost(WindowDocuments), Dispatcher = window.Dispatcher,
                ViewId = view.Id, Shown = !secondary };
            lock (readerWindows) readerWindows.Add(reader);
            window.Content = reader.Host;
            window.Activated += (s, e) =>
            {
                reader.Active = e.WindowActivationState != CoreWindowActivationState.Deactivated;
                if (reader.Active && reader.Shown) ActivateReadingTile(reader.Host);
            };
            reader.Host.ActiveReaderChanged += (s, e) =>
            {
                var page = reader.Host.ActiveReader;
                if (ReadingTiles.SelectReader(reader.Host, page)) page?.ScheduleReadingTile();
            };
            EventHandler<object> lostSurface = async (s, e) =>
                await RunOnReaderAsync(reader, host => { host.RecoverRenderSurfaces(); return Task.CompletedTask; });
            CompositionTarget.SurfaceContentsLost += lostSurface;
            window.Closed += (s, e) =>
            {
                CompositionTarget.SurfaceContentsLost -= lostSurface;
                ReadingTiles.CloseWindow(reader.Host);
                reader.Host.ReleaseWindowLeases();
                lock (readerWindows) readerWindows.Remove(reader);
            };
            view.Consolidated += async (s, e) =>
            {
                if (reader.Closing) return;
                reader.Closing = true;
                try
                {
                    // The shell has removed this view. Complete pending durable edits
                    // before releasing its file ownership and shutting down its dispatcher.
                    if (await reader.Host.CloseWindowAsync(!secondary) && secondary) window.Close();
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Close reader window: " + ex.Message); }
                finally { reader.Closing = false; }
            };
            return reader;
        }

        internal async Task DeliverAsync(DocumentTabsHost host, DocumentTabsHost.Transfer transfer)
        {
            ReaderWindow target;
            lock (readerWindows) target = readerWindows.Find(r => ReferenceEquals(r.Host, host));
            if (target != null && !target.Closing)
                await RunOnReaderAsync(target, h => h.ReceiveAsync(transfer));
        }

        internal async Task<bool> OpenInNewWindowAsync(StorageFile file, DocumentTabsHost.Transfer transfer = null)
        {
            if (IsXbox) return false;
            var view = CoreApplication.CreateNewView();
            ReaderWindow reader = null;
            await view.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                reader = CreateReaderWindow(true);
                Window.Current.Activate();
            });
            if (reader == null) return false;
            try
            {
                if (await ApplicationViewSwitcher.TryShowAsStandaloneAsync(reader.ViewId))
                {
                    await RunOnReaderAsync(reader, host =>
                    {
                        reader.Shown = true;
                        if (reader.Active) ActivateReadingTile(host);
                        return transfer == null ? host.OpenAsync(file) : host.ReceiveAsync(transfer);
                    });
                    if (transfer == null || transfer.Accepted) return true;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Show reader window: " + ex.Message); }
            await reader.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => Window.Current.Close());
            return false;
        }

        private void ActivateReadingTile(DocumentTabsHost host)
        {
            if (IsXbox) return;
            var page = host.ActiveReader;
            if (ReadingTiles.ActivateWindow(host, page)) page?.ScheduleReadingTile();
        }

        private static async Task RunOnReaderAsync(ReaderWindow reader, Func<DocumentTabsHost, Task> action)
        {
            if (reader.Dispatcher.HasThreadAccess)
            {
                await action(reader.Host);
                return;
            }
            var done = new TaskCompletionSource<bool>();
            var queued = await reader.Dispatcher.TryRunAsync(CoreDispatcherPriority.Normal, async () =>
            {
                try { await action(reader.Host); done.TrySetResult(true); }
                catch (Exception ex) { done.TrySetException(ex); }
            });
            if (queued) await done.Task;
        }

        private Task ForEachReaderAsync(Func<DocumentTabsHost, Task> action)
        {
            ReaderWindow[] readers;
            lock (readerWindows) readers = readerWindows.ToArray();
            var operations = new List<Task>(readers.Length);
            foreach (var reader in readers) operations.Add(RunOnReaderAsync(reader, action));
            return Task.WhenAll(operations);
        }

        private async void OnSuspending(object sender, Windows.ApplicationModel.SuspendingEventArgs e)
        {
            var deferral = e.SuspendingOperation.GetDeferral();
            try
            {
                await ForEachReaderAsync(host => host.FlushDraftsAsync());
            }
            finally { deferral.Complete(); }
        }
    }
}
