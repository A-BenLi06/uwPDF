#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shellapi.h>
#include <shobjidl.h>
#include <wrl/client.h>

#ifndef UWPDF_SIDELOAD_AUMID
#error The companion build must provide the uwPDF sideload and Store application identities.
#endif

namespace
{
    using Microsoft::WRL::ComPtr;

    HRESULT OpenReader(const wchar_t* path)
    {
        ComPtr<IApplicationActivationManager> activation;
        auto result = CoCreateInstance(CLSID_ApplicationActivationManager, nullptr, CLSCTX_LOCAL_SERVER,
            IID_PPV_ARGS(activation.GetAddressOf()));
        if (FAILED(result)) return result;
        CoAllowSetForegroundWindow(activation.Get(), nullptr);

        ComPtr<IShellItemArray> items;
        if (path)
        {
            ComPtr<IShellItem> file;
            result = SHCreateItemFromParsingName(path, nullptr, IID_PPV_ARGS(file.GetAddressOf()));
            if (FAILED(result)) return result;
            result = SHCreateShellItemArrayFromShellItem(file.Get(), IID_PPV_ARGS(items.GetAddressOf()));
            if (FAILED(result)) return result;
        }

        const wchar_t* readers[] = { UWPDF_SIDELOAD_AUMID, UWPDF_STORE_AUMID };
        DWORD process = 0;
        for (const auto reader : readers)
        {
            result = path ? activation->ActivateForFile(reader, items.Get(), L"open", &process)
                          : activation->ActivateApplication(reader, nullptr, AO_NONE, &process);
            if (SUCCEEDED(result)) return result;
        }
        return result;
    }
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int)
{
    int count = 0;
    auto arguments = CommandLineToArgvW(GetCommandLineW(), &count);
    if (!arguments) return 1;

    const auto initialized = CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    auto result = initialized;
    if (SUCCEEDED(initialized))
    {
        result = OpenReader(count > 1 ? arguments[1] : nullptr);
        CoUninitialize();
    }
    LocalFree(arguments);

    if (FAILED(result))
    {
        wchar_t error[512] = {};
        if (!FormatMessageW(FORMAT_MESSAGE_FROM_SYSTEM | FORMAT_MESSAGE_IGNORE_INSERTS, nullptr,
            static_cast<DWORD>(result), 0, error, ARRAYSIZE(error), nullptr))
            FormatMessageW(FORMAT_MESSAGE_FROM_SYSTEM | FORMAT_MESSAGE_IGNORE_INSERTS, nullptr,
                ERROR_NO_ASSOCIATION, 0, error, ARRAYSIZE(error), nullptr);
        MessageBoxW(nullptr, error, L"uwPDF", MB_OK | MB_ICONERROR);
        return 1;
    }
    return 0;
}
