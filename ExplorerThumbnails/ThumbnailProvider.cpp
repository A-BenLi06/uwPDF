#define NOMINMAX
#include <windows.h>
#include <shcore.h>
#include <shobjidl.h>
#include <thumbcache.h>
#include <winrt/Windows.Data.Pdf.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Graphics.Imaging.h>
#include <winrt/Windows.Storage.Streams.h>
#include <winrt/Windows.UI.h>
#include <algorithm>
#include <cmath>
#include <cstring>
#include <mutex>
#include "ThumbnailClass.h"

using namespace winrt;
using namespace Windows::Data::Pdf;
using namespace Windows::Graphics::Imaging;
using namespace Windows::Storage::Streams;

namespace
{
    constexpr UINT maxThumbnailEdge = 1024;
    constexpr ULONGLONG maxInputBytes = 128ULL * 1024 * 1024;

    struct ThumbnailProvider : implements<ThumbnailProvider, IInitializeWithStream, IThumbnailProvider>
    {
        HRESULT __stdcall Initialize(IStream* input, DWORD) noexcept override
        {
            if (!input) return E_POINTER;
            try
            {
                std::lock_guard guard(mutex);
                if (stream) return HRESULT_FROM_WIN32(ERROR_ALREADY_INITIALIZED);
                STATSTG stat = {};
                check_hresult(input->Stat(&stat, STATFLAG_NONAME));
                if (stat.cbSize.QuadPart == 0 || stat.cbSize.QuadPart > maxInputBytes)
                    return HRESULT_FROM_WIN32(ERROR_FILE_TOO_LARGE);
                stream.copy_from(input);
                return S_OK;
            }
            catch (...) { return to_hresult(); }
        }

        HRESULT __stdcall GetThumbnail(UINT edge, HBITMAP* thumbnail, WTS_ALPHATYPE* alpha) noexcept override
        {
            if (!thumbnail || !alpha) return E_POINTER;
            *thumbnail = nullptr;
            *alpha = WTSAT_UNKNOWN;
            if (!edge) return E_INVALIDARG;

            try
            {
                std::lock_guard guard(mutex);
                if (!stream) return E_UNEXPECTED;

                LARGE_INTEGER start = {};
                check_hresult(stream->Seek(start, STREAM_SEEK_SET, nullptr));
                IRandomAccessStream input{ nullptr };
                check_hresult(CreateRandomAccessStreamOverStream(stream.get(), BSOS_DEFAULT,
                    guid_of<IRandomAccessStream>(), put_abi(input)));

                auto document = PdfDocument::LoadFromStreamAsync(input).get();
                if (!document.PageCount() || document.IsPasswordProtected()) return E_ACCESSDENIED;
                auto page = document.GetPage(0);
                const auto size = page.Size();
                if (!(size.Width > 0 && size.Height > 0) ||
                    !std::isfinite(size.Width) || !std::isfinite(size.Height)) return E_INVALIDARG;

                const auto scale = static_cast<double>(std::min(edge, maxThumbnailEdge)) /
                    std::max(size.Width, size.Height);
                const auto width = static_cast<UINT>(std::max(1.0, std::round(size.Width * scale)));
                const auto height = static_cast<UINT>(std::max(1.0, std::round(size.Height * scale)));
                InMemoryRandomAccessStream rendered;
                PdfPageRenderOptions settings;
                settings.DestinationWidth(width);
                settings.DestinationHeight(height);
                settings.BackgroundColor(Windows::UI::Colors::White());
                settings.BitmapEncoderId(BitmapEncoder::BmpEncoderId());
                page.RenderToStreamAsync(rendered, settings).get();
                rendered.Seek(0);

                auto decoder = BitmapDecoder::CreateAsync(rendered).get();
                BitmapTransform transform;
                transform.ScaledWidth(width);
                transform.ScaledHeight(height);
                transform.InterpolationMode(BitmapInterpolationMode::Fant);
                auto bytes = decoder.GetPixelDataAsync(BitmapPixelFormat::Bgra8, BitmapAlphaMode::Premultiplied,
                    transform, ExifOrientationMode::IgnoreExifOrientation, ColorManagementMode::DoNotColorManage)
                    .get().DetachPixelData();
                const size_t byteCount = static_cast<size_t>(width) * height * 4;
                if (bytes.size() != byteCount) return E_FAIL;

                BITMAPINFO info = {};
                info.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
                info.bmiHeader.biWidth = static_cast<LONG>(width);
                info.bmiHeader.biHeight = -static_cast<LONG>(height);
                info.bmiHeader.biPlanes = 1;
                info.bmiHeader.biBitCount = 32;
                info.bmiHeader.biCompression = BI_RGB;
                void* pixels = nullptr;
                const auto bitmap = CreateDIBSection(nullptr, &info, DIB_RGB_COLORS, &pixels, nullptr, 0);
                if (!bitmap) return E_OUTOFMEMORY;
                std::memcpy(pixels, bytes.data(), byteCount);
                *thumbnail = bitmap;
                *alpha = WTSAT_ARGB;
                return S_OK;
            }
            catch (...) { return to_hresult(); }
        }

        std::mutex mutex;
        com_ptr<IStream> stream;
    };

    struct ThumbnailFactory : implements<ThumbnailFactory, IClassFactory>
    {
        HRESULT __stdcall CreateInstance(IUnknown* outer, REFIID iid, void** object) noexcept override
        {
            if (!object) return E_POINTER;
            *object = nullptr;
            if (outer) return CLASS_E_NOAGGREGATION;
            try { return make_self<ThumbnailProvider>()->QueryInterface(iid, object); }
            catch (...) { return to_hresult(); }
        }

        HRESULT __stdcall LockServer(BOOL lock) noexcept override
        {
            if (lock) ++get_module_lock();
            else --get_module_lock();
            return S_OK;
        }
    };
}

extern "C" HRESULT __stdcall DllGetClassObject(REFCLSID clsid, REFIID iid, void** object)
{
    if (!object) return E_POINTER;
    *object = nullptr;
    if (clsid != UwPdfThumbnailClass) return CLASS_E_CLASSNOTAVAILABLE;
    try { return make_self<ThumbnailFactory>()->QueryInterface(iid, object); }
    catch (...) { return to_hresult(); }
}

extern "C" HRESULT __stdcall DllCanUnloadNow()
{
    return get_module_lock() ? S_FALSE : S_OK;
}
