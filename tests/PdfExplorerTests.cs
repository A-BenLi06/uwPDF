using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Windows.Foundation.Metadata;
using Windows.Storage;
using Windows.System;
using Windows.UI.Xaml.Controls;

namespace Windows.Foundation.Metadata
{
    public static class ApiInformation
    {
        public static bool Modern;
        public static bool IsApiContractPresent(string name, ushort version)
        {
            if (name != "Windows.Foundation.UniversalApiContract" || version != 7)
                throw new ArgumentException("Unexpected Explorer contract check");
            return Modern;
        }
    }
}

namespace Windows.Storage
{
    public sealed class StorageFolder { }
    public sealed class ReadStream : IDisposable
    {
        public bool IsDisposed { get; private set; }
        public void Dispose() { IsDisposed = true; }
    }

    public sealed class StorageFile
    {
        public string Path;
        public int ReadRequests, ParentRequests;
        public ReadStream Stream = new ReadStream();
        public Task<ReadStream> PendingRead;
        public StorageFolder Parent;

        public Task<object> GetBasicPropertiesAsync() { return Task.FromResult(new object()); }
        public Task<ReadStream> OpenReadAsync() { ReadRequests++; return PendingRead ?? Task.FromResult(Stream); }
        public Task<StorageFolder> GetParentAsync() { ParentRequests++; return Task.FromResult(Parent); }
    }
}

namespace Windows.System
{
    public sealed class FolderLauncherOptions
    {
        public readonly List<StorageFile> ItemsToSelect = new List<StorageFile>();
    }
    public static class Launcher
    {
        public static StorageFolder OpenedFolder;
        public static FolderLauncherOptions Options;
        public static Task<bool> LaunchFolderAsync(StorageFolder folder, FolderLauncherOptions options)
        {
            OpenedFolder = folder;
            Options = options;
            return Task.FromResult(true);
        }
    }
}

namespace PdfNative.Rendering
{
    public static class FileExplorer
    {
        public static string OpenedPath;
        public static FolderLauncherOptions Options;
        public static bool Result;
        public static Task<bool> LaunchFolderPathAsync(string folder, FolderLauncherOptions options)
        {
            OpenedPath = folder;
            Options = options;
            return Task.FromResult(Result);
        }
    }
}

namespace Windows.UI.Xaml
{
    public sealed class RoutedEventArgs { }
}
namespace Windows.UI.Xaml.Controls
{
    public sealed class ContentDialog
    {
        public object Title, Content;
        public string PrimaryButtonText;
    }
}

namespace LitePdfViewer
{
    internal static class L
    {
        public static string Get(string key) { return key; }
    }

    public sealed partial class MainPage
    {
        private StorageFile currentFile;
        private object document;
        private ulong activeRenderToken;
        public int MenuHides;
        public ContentDialog Notice;

        public void Open(StorageFile file)
        {
            activeRenderToken++;
            currentFile = file;
            document = file == null ? null : new object();
        }

        public bool TryReveal() { return TryShowFileInExplorerAsync(currentFile, activeRenderToken).GetAwaiter().GetResult(); }
        public void Click() { ShowInExplorerCommand_Click(null, new Windows.UI.Xaml.RoutedEventArgs()); }
        private void HideReaderMore() { MenuHides++; }
        private Task<bool> ShowReaderDialogAsync(ContentDialog dialog) { Notice = dialog; return Task.FromResult(true); }
    }
}

internal static class PdfExplorerTests
{
    private static void Check(bool result, string message)
    {
        if (!result) throw new Exception(message);
    }

    public static int Main()
    {
        var page = new LitePdfViewer.MainPage();
        page.Click();
        Check(page.MenuHides == 0 && page.Notice == null, "Empty reader offered an Explorer launch.");

        const string path = @"C:\PDF test (folder) & more\original document.pdf";
        var file = new StorageFile { Path = path };
        page.Open(file);
        ApiInformation.Modern = true;
        PdfNative.Rendering.FileExplorer.Result = true;
        Check(page.TryReveal() && PdfNative.Rendering.FileExplorer.OpenedPath == Path.GetDirectoryName(path) &&
            PdfNative.Rendering.FileExplorer.Options.ItemsToSelect.Count == 1 &&
            PdfNative.Rendering.FileExplorer.Options.ItemsToSelect[0] == file &&
            file.ReadRequests == 1 && file.Stream.IsDisposed && file.ParentRequests == 0,
            "Modern picker/activation file must close the probe and reveal the original without a parent-folder grant.");

        file.Parent = new StorageFolder();
        PdfNative.Rendering.FileExplorer.Result = false;
        Check(page.TryReveal() && Launcher.OpenedFolder == file.Parent &&
            Launcher.Options.ItemsToSelect[0] == file && file.ParentRequests == 1,
            "A declined path request did not use the permitted parent-folder fallback.");

        ApiInformation.Modern = false;
        PdfNative.Rendering.FileExplorer.OpenedPath = null;
        Check(page.TryReveal() && Launcher.OpenedFolder == file.Parent &&
            Launcher.Options.ItemsToSelect[0] == file && PdfNative.Rendering.FileExplorer.OpenedPath == null,
            "The older Windows path must use the StorageFolder launcher.");

        file.Parent = null;
        Check(!page.TryReveal(), "An inaccessible folder was reported as revealed.");
        ApiInformation.Modern = true;
        PdfNative.Rendering.FileExplorer.Result = true;
        PdfNative.Rendering.FileExplorer.OpenedPath = null;
        Launcher.OpenedFolder = null;
        file.PendingRead = Task.FromException<ReadStream>(new FileNotFoundException());
        page.Click();
        Check(page.MenuHides == 1 && string.Equals(page.Notice?.Content, "FileLocationUnavailable") &&
            PdfNative.Rendering.FileExplorer.OpenedPath == null && Launcher.OpenedFolder == null,
            "A deleted file with cached metadata did not show the localized notice without launching Explorer.");

        var pathless = new StorageFile { Path = "" };
        page.Open(pathless);
        Check(!page.TryReveal() && pathless.ReadRequests == 0, "A pathless provider item reached the file launcher.");

        var pendingRead = new TaskCompletionSource<ReadStream>();
        var pendingFile = new StorageFile { Path = path, PendingRead = pendingRead.Task };
        var pendingPage = new LitePdfViewer.MainPage();
        pendingPage.Open(pendingFile);
        pendingPage.Click();
        pendingPage.Click();
        pendingPage.Open(file);
        pendingRead.SetResult(pendingFile.Stream);
        Check(pendingFile.ReadRequests == 1 && pendingFile.Stream.IsDisposed && pendingPage.Notice == null &&
            PdfNative.Rendering.FileExplorer.OpenedPath == null && Launcher.OpenedFolder == null,
            "Reentry or a document switch allowed an outdated Explorer action.");

        Console.WriteLine("PASS: original PDF selection, broker and legacy fallback, unavailable source notice, document switch and reentry");
        return 0;
    }
}
