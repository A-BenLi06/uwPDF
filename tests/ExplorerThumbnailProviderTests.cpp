#define NOMINMAX
#include <windows.h>
#include <shlobj.h>
#include <shlwapi.h>
#include <shobjidl.h>
#include <thumbcache.h>
#include <wrl/client.h>
#include <algorithm>
#include <cstdio>
#include <cstring>
#include <memory>
#include <string_view>
#include "ThumbnailClass.h"

using Microsoft::WRL::ComPtr;

namespace
{
    using GetClassObject = HRESULT(__stdcall*)(REFCLSID, REFIID, void**);

    HRESULT CreateProvider(HMODULE library, ComPtr<IThumbnailProvider>& provider)
    {
        if (!library)
            return CoCreateInstance(UwPdfThumbnailClass, nullptr, CLSCTX_LOCAL_SERVER,
                IID_PPV_ARGS(provider.GetAddressOf()));

        GetClassObject getClass = nullptr;
        const auto address = GetProcAddress(library, "DllGetClassObject");
        static_assert(sizeof(getClass) == sizeof(address));
        std::memcpy(&getClass, &address, sizeof(address));
        if (!getClass) return HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND);
        ComPtr<IClassFactory> factory;
        auto result = getClass(UwPdfThumbnailClass, IID_PPV_ARGS(factory.GetAddressOf()));
        if (FAILED(result)) return result;
        return factory->CreateInstance(nullptr, IID_PPV_ARGS(provider.GetAddressOf()));
    }

    bool Check(bool condition, const char* message)
    {
        if (!condition) std::fprintf(stderr, "FAIL: %s\n", message);
        return condition;
    }

    bool CheckShellAssociation()
    {
        ComPtr<IEnumAssocHandlers> handlers;
        if (!Check(SUCCEEDED(SHAssocEnumHandlers(L".pdf", ASSOC_FILTER_NONE, handlers.GetAddressOf())),
            "Enumerate PDF Open With handlers")) return false;
        ComPtr<IAssocHandler> handler;
        while (handlers->Next(1, handler.ReleaseAndGetAddressOf(), nullptr) == S_OK)
        {
            PWSTR name = nullptr;
            if (SUCCEEDED(handler->GetUIName(&name)) && name)
            {
                const auto companion = std::wstring_view(name) == L"uwPDF Explorer thumbnails";
                CoTaskMemFree(name);
                if (companion) return true;
            }
        }
        return Check(false, "Companion is present in the Shell's PDF Open With choices");
    }

    bool Exercise(HMODULE library, const wchar_t* pdf)
    {
        ComPtr<IThumbnailProvider> provider;
        const auto created = CreateProvider(library, provider);
        if (FAILED(created))
        {
            std::fprintf(stderr, "Thumbnail provider creation: 0x%08lx\n", static_cast<unsigned long>(created));
            return false;
        }
        ComPtr<IInitializeWithStream> init;
        if (!Check(SUCCEEDED(provider.As(&init)), "IInitializeWithStream")) return false;
        ComPtr<IStream> stream;
        if (!Check(SUCCEEDED(SHCreateStreamOnFileEx(pdf, STGM_READ | STGM_SHARE_DENY_NONE, 0,
            FALSE, nullptr, stream.GetAddressOf())), "Open test PDF read-only")) return false;
        if (!Check(SUCCEEDED(init->Initialize(stream.Get(), STGM_READ)), "Initialize from Shell-style stream")) return false;
        if (!Check(FAILED(init->Initialize(stream.Get(), STGM_READ)), "Reject reinitialization")) return false;

        HBITMAP bitmap = nullptr;
        WTS_ALPHATYPE alpha = WTSAT_UNKNOWN;
        if (!Check(provider->GetThumbnail(0, &bitmap, &alpha) == E_INVALIDARG && !bitmap,
            "Zero bounds are rejected")) return false;
        for (const auto request : { 160U, 4096U })
        {
            const auto rendered = provider->GetThumbnail(request, &bitmap, &alpha);
            if (FAILED(rendered))
            {
                std::fprintf(stderr, "PDF thumbnail render: 0x%08lx\n", static_cast<unsigned long>(rendered));
                return false;
            }
            const auto edge = std::min(request, 1024U);
            BITMAP info = {};
            const auto read = GetObjectW(bitmap, sizeof(info), &info);
            bool valid = Check(read == sizeof(info) && info.bmWidth > 0 && info.bmHeight > 0 &&
                std::max(info.bmWidth, info.bmHeight) == static_cast<long>(edge) &&
                info.bmBitsPixel == 32 && alpha == WTSAT_ARGB, "Thumbnail dimensions and alpha contract");
            if (valid)
            {
                // A COM surrogate may marshal a DDB; inspect scanlines via GDI in either case.
                BITMAPINFO dib = {};
                dib.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
                dib.bmiHeader.biWidth = info.bmWidth;
                dib.bmiHeader.biHeight = -info.bmHeight;
                dib.bmiHeader.biPlanes = 1;
                dib.bmiHeader.biBitCount = 32;
                auto dc = CreateCompatibleDC(nullptr);
                const auto pixelCount = static_cast<size_t>(info.bmWidth) * info.bmHeight;
                auto pixels = std::make_unique<DWORD[]>(pixelCount);
                const auto lines = GetDIBits(dc, bitmap, 0, info.bmHeight, pixels.get(), &dib, DIB_RGB_COLORS);
                DeleteDC(dc);
                valid = Check(lines == info.bmHeight && std::any_of(pixels.get(), pixels.get() + pixelCount,
                    [](DWORD pixel) { return (pixel & 0xffffff) < 0xe0e0e0; }), "First page has drawing data");
            }
            DeleteObject(bitmap);
            bitmap = nullptr;
            if (!valid) return false;
        }

        provider.Reset();
        init.Reset();
        stream.Reset();
        if (!Check(SUCCEEDED(CreateProvider(library, provider)) && SUCCEEDED(provider.As(&init)), "New COM handler"))
            return false;
        if (!Check(SUCCEEDED(CreateStreamOnHGlobal(nullptr, TRUE, stream.GetAddressOf())), "Create bad-input stream"))
            return false;
        const char invalid[] = "Only plain text";
        if (!Check(SUCCEEDED(stream->Write(invalid, sizeof(invalid), nullptr)) &&
            SUCCEEDED(init->Initialize(stream.Get(), STGM_READ)), "Read simple non-PDF stream")) return false;
        return Check(FAILED(provider->GetThumbnail(160, &bitmap, &alpha)) && !bitmap,
            "Malformed input produces no bitmap");
    }
}

int wmain(int count, const wchar_t* arguments[])
{
    if (count != 3)
    {
        std::fprintf(stderr, "Usage: ExplorerThumbnailProviderTests <DLL-path | --registered> <test-PDF>\n");
        return 2;
    }
    if (FAILED(CoInitializeEx(nullptr, COINIT_MULTITHREADED))) return 3;
    const bool registered = std::wstring_view(arguments[1]) == L"--registered";
    const auto library = registered ? nullptr : LoadLibraryW(arguments[1]);
    const auto passed = Check(registered || library, "Load packaged preview provider") && Exercise(library, arguments[2]);
    const auto shellAssociation = !registered || CheckShellAssociation();
    if (library) FreeLibrary(library);
    CoUninitialize();
    if (passed && shellAssociation) std::puts("PASS: PDF thumbnail dimensions, first-page drawing, bounds, stream and failure handling");
    return passed && shellAssociation ? 0 : 1;
}
