using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace LitePdfViewer
{
    sealed partial class App : Application
    {
        public App()
        {
#if DEBUG
            // Log the original XAML error before the generated debugger break.
            UnhandledException += (sender, args) =>
                System.Diagnostics.Debug.WriteLine("Unhandled XAML error: " + args.Message + "\n" + args.Exception);
#endif
            InitializeComponent();
            Windows.UI.ViewManagement.ApplicationView.PreferredLaunchWindowingMode =
                Windows.UI.ViewManagement.ApplicationViewWindowingMode.PreferredLaunchViewSize;
            Windows.UI.ViewManagement.ApplicationView.PreferredLaunchViewSize = new Windows.Foundation.Size(800, 600);
            Suspending += OnSuspending;
            Resuming += (sender, args) =>
            {
                var page = (Window.Current.Content as DocumentTabsHost)?.ActiveReader;
                if (page != null) page.RecoverRenderSurfaces();
            };
            Windows.UI.Xaml.Media.CompositionTarget.SurfaceContentsLost += (sender, args) =>
            {
                // Cached native surfaces can lose their pixels even when no draw
                // is pending to report a device error. Regenerate them on notice.
                var page = (Window.Current.Content as DocumentTabsHost)?.ActiveReader;
                if (page != null) page.RecoverRenderSurfaces();
            };
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            EnsureWindow(e.Arguments);
        }

        protected override async void OnFileActivated(FileActivatedEventArgs e)
        {
            EnsureWindow(null);
            var host = Window.Current.Content as DocumentTabsHost;
            if (host == null) return;
            foreach (var item in e.Files)
                if (item is Windows.Storage.StorageFile) await host.OpenAsync((Windows.Storage.StorageFile)item);
        }

        protected override void OnActivated(IActivatedEventArgs args)
        {
            EnsureWindow(null);

            if (args.Kind == ActivationKind.Protocol)
            {
                var protocolArgs = args as ProtocolActivatedEventArgs;
                var page = (Window.Current.Content as DocumentTabsHost)?.ActiveReader;
                if (page != null && protocolArgs != null)
                {
                    page.OpenLaunchArguments(protocolArgs.Uri.AbsoluteUri);
                }
            }
        }

        private static void EnsureWindow(string launchArgs)
        {
            var host = Window.Current.Content as DocumentTabsHost;
            if (host == null)
            {
                host = new DocumentTabsHost();
                Window.Current.Content = host;
            }

            Window.Current.Activate();

            if (!string.IsNullOrWhiteSpace(launchArgs))
            {
                host.ActiveReader.OpenLaunchArguments(launchArgs);
            }
        }

        private async void OnSuspending(object sender, Windows.ApplicationModel.SuspendingEventArgs e)
        {
            var deferral = e.SuspendingOperation.GetDeferral();
            try
            {
                var host = Window.Current.Content as DocumentTabsHost;
                if (host != null) await host.FlushDraftsAsync();
            }
            finally { deferral.Complete(); }
        }
    }
}
