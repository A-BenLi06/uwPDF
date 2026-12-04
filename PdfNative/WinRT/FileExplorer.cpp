#include "FileExplorer.h"

namespace winrt::PdfNative::Rendering::implementation
{
    Windows::Foundation::IAsyncOperation<bool> FileExplorer::LaunchFolderPathAsync(
        hstring const& folderPath, Windows::System::FolderLauncherOptions const& options)
    {
        return Windows::System::Launcher::LaunchFolderPathAsync(folderPath, options);
    }
}
