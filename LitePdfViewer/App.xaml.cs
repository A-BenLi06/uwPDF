using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.ApplicationModel.Activation;
using Windows.ApplicationModel.Core;
using Windows.Storage;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace LitePdfViewer
{
    sealed partial class App : Application
    {
        internal DocumentWindowRegistry WindowDocuments { get; } = new DocumentWindowRegistry();
        internal ReadingTileOwnership ReadingTiles { get; } = new ReadingTileOwnership();

        private sealed class ReaderWindow
        {
            internal MainPage Page;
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
            ApplicationView.PreferredLaunchWindowingMode = ApplicationViewWindowingMode.PreferredLaunchViewSize;
            ApplicationView.PreferredLaunchViewSize = new Windows.Foundation.Size(800, 600);
            Suspending += OnSuspending;
            Resuming += async (sender, args) =>
                await ForEachReaderAsync(page => { page.RecoverRenderSurfaces(); return Task.CompletedTask; });
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            if (PinnedPdfTileId.IsActivation(e.Arguments, e.TileId))
            {
                EnsureWindow(null).OpenPinnedDocument(e.TileId);
                return;
            }
            EnsureWindow(e.Arguments);
        }

        protected override async void OnFileActivated(FileActivatedEventArgs e)
        {
            var page = EnsureWindow(null);
            var useCurrentWindow = true;
            foreach (var item in e.Files)
            {
                var file = item as StorageFile;
                if (file == null) continue;
                if (useCurrentWindow)
                {
                    useCurrentWindow = false;
                    await page.OpenDocumentRequestAsync(file);
                }
                else if (WindowDocuments.IsOpen(MainPage.DocumentWindowKey(file)))
                {
                    await page.ReportWindowProblemAsync(L.Get("DocumentAlreadyOpen"));
                }
                else if (!await OpenInNewWindowAsync(file))
                {
                    await page.ReportWindowProblemAsync(L.Get("NewWindowUnavailable"));
                }
            }
        }

        protected override void OnActivated(IActivatedEventArgs args)
        {
            var page = EnsureWindow(null);
            var protocol = args as ProtocolActivatedEventArgs;
            if (protocol != null) page.OpenLaunchArguments(protocol.Uri.AbsoluteUri);
        }

        private MainPage EnsureWindow(string arguments)
        {
            var page = Window.Current.Content as MainPage;
            if (page == null) page = CreateReaderWindow(false).Page;
            Window.Current.Activate();
            if (!string.IsNullOrWhiteSpace(arguments)) page.OpenLaunchArguments(arguments);
            return page;
        }

        private ReaderWindow CreateReaderWindow(bool secondary)
        {
            var window = Window.Current;
            var view = ApplicationView.GetForCurrentView();
            var reader = new ReaderWindow { Page = new MainPage(), Dispatcher = window.Dispatcher,
                ViewId = view.Id, Shown = !secondary };
            lock (readerWindows) readerWindows.Add(reader);
            window.Content = reader.Page;
            window.Activated += (s, e) =>
            {
                reader.Active = e.WindowActivationState != CoreWindowActivationState.Deactivated;
                if (reader.Active && reader.Shown) ActivateReadingTile(reader.Page);
            };
            EventHandler<object> lostSurface = async (s, e) =>
                await RunOnReaderAsync(reader, page => { page.RecoverRenderSurfaces(); return Task.CompletedTask; });
            CompositionTarget.SurfaceContentsLost += lostSurface;
            window.Closed += (s, e) =>
            {
                CompositionTarget.SurfaceContentsLost -= lostSurface;
                ReadingTiles.CloseWindow(reader.Page);
                reader.Page.ReleaseWindowDocumentLeases();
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
                    ReadingTiles.CloseWindow(reader.Page);
                    if (await reader.Page.CloseReaderWindowAsync(!secondary) && secondary) window.Close();
                }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Close reader window: " + ex.Message); }
                finally { reader.Closing = false; }
            };
            return reader;
        }

        internal async Task<bool> OpenInNewWindowAsync(StorageFile file)
        {
            ReaderWindow reader = null;
            try
            {
                var view = CoreApplication.CreateNewView();
                await view.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                {
                    reader = CreateReaderWindow(true);
                    Window.Current.Activate();
                });
                if (reader == null) return false;
                if (await ApplicationViewSwitcher.TryShowAsStandaloneAsync(reader.ViewId))
                {
                    await RunOnReaderAsync(reader, page =>
                    {
                        reader.Shown = true;
                        if (reader.Active) ActivateReadingTile(page);
                        return page.OpenDocumentRequestAsync(file);
                    });
                    return true;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Show reader window: " + ex.Message); }
            if (reader != null)
                await reader.Dispatcher.TryRunAsync(CoreDispatcherPriority.Normal, () => Window.Current.Close());
            return false;
        }

        private void ActivateReadingTile(MainPage page)
        {
            if (ReadingTiles.ActivateWindow(page)) page.ScheduleReadingTile();
        }

        private static async Task RunOnReaderAsync(ReaderWindow reader, Func<MainPage, Task> action)
        {
            if (reader.Dispatcher.HasThreadAccess)
            {
                await action(reader.Page);
                return;
            }
            var done = new TaskCompletionSource<bool>();
            var queued = await reader.Dispatcher.TryRunAsync(CoreDispatcherPriority.Normal, async () =>
            {
                try { await action(reader.Page); done.TrySetResult(true); }
                catch (Exception ex) { done.TrySetException(ex); }
            });
            if (queued) await done.Task;
        }

        private Task ForEachReaderAsync(Func<MainPage, Task> action)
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
                await ForEachReaderAsync(page =>
                {
                    page.ReleaseRetiredRenderSurfaces();
                    return page.FlushDraftAsync();
                });
            }
            finally { deferral.Complete(); }
        }
    }
}
