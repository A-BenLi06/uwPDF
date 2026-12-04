#pragma once
#include "FileExplorer.g.h"
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.System.h>

namespace winrt::PdfNative::Rendering::implementation
{
    struct FileExplorer
    {
        static Windows::Foundation::IAsyncOperation<bool> LaunchFolderPathAsync(
            hstring const& folderPath, Windows::System::FolderLauncherOptions const& options);
    };
}

namespace winrt::PdfNative::Rendering::factory_implementation
{
    struct FileExplorer : FileExplorerT<FileExplorer, implementation::FileExplorer> {};
}
