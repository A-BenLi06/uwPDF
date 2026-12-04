#include "PdfTextDocument.h"
#include "PdfTextPage.h"
#include "PdfStreamWinRT.h"
using namespace PdfNativeCore;
namespace winrt::PdfNative::Rendering::implementation
{
    Windows::Foundation::IAsyncOperation<winrt::PdfNative::Rendering::PdfTextDocument> PdfTextDocument::OpenAsync(Windows::Storage::Streams::IRandomAccessStream stream)
    {
        if (!stream) throw hresult_invalid_argument();
        auto input = std::make_shared<WinRTPdfStream>(stream.CloneStream());
        co_await resume_background();
        co_return TranslateWinRT([&] { return winrt::make<PdfTextDocument>(OpenDocument(input)); });
    }
    Windows::Foundation::IAsyncOperation<winrt::PdfNative::Rendering::PdfTextPage> PdfTextDocument::ReadPageAsync(uint32_t pageIndex)
    {
        auto owner = get_strong();
        auto lifetime = std::atomic_load(&state);
        if (!lifetime) throw hresult_error(RO_E_CLOSED);
        co_await resume_background();
        co_return TranslateWinRT([&] { return winrt::make<PdfTextPage>(ReadPage(lifetime, pageIndex)); });
    }

    Windows::Foundation::IAsyncOperation<Windows::Foundation::Collections::IVectorView<PdfPageLink>>
        PdfTextDocument::ReadPageLinksAsync(uint32_t pageIndex)
    {
        auto owner = get_strong();
        auto lifetime = std::atomic_load(&state);
        if (!lifetime) throw hresult_error(RO_E_CLOSED);
        co_await resume_background();
        co_return TranslateWinRT([&] {
            auto links = ReadPageLinks(lifetime, pageIndex);
            std::vector<PdfPageLink> values;
            values.reserve(links.size());
            for (auto const& link : links)
            {
                auto rect = link.bounds;
                values.push_back({ {rect.x0, rect.y0, rect.x1 - rect.x0, rect.y1 - rect.y0},
                    link.destinationPage, link.destinationX, link.destinationY, hstring(link.externalUri) });
            }
            return winrt::single_threaded_vector<PdfPageLink>(std::move(values)).GetView();
        });
    }

    Windows::Foundation::IAsyncAction PdfTextDocument::ExportAsync(Windows::Storage::Streams::IRandomAccessStream input,
        Windows::Storage::Streams::IRandomAccessStream output, hstring annotations)
    {
        if (!input || !output) throw hresult_invalid_argument();
        auto source = std::make_shared<WinRTPdfStream>(input.CloneStream());
        auto destination = std::make_shared<WinRTPdfStream>(output.CloneStream());
        co_await resume_background();
        TranslateWinRT([&] { auto items = ParseAnnotations(annotations.c_str(), annotations.size());
            auto state = OpenDocument(source); AppendAnnotations(state, items); WriteDocument(state, destination); });
    }
}
