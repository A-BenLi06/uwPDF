using System;
using System.Collections.Generic;
using System.Threading.Tasks;
#if CPPWINRT_RENDERER
using PdfPageLink = PdfNative.Rendering.PdfPageLink;
#else
using PdfPageLink = PdfNative.PdfPageLink;
#endif

namespace LitePdfViewer
{
    internal sealed partial class PdfTextSource
    {
        public async Task<IReadOnlyList<PdfPageLink>> ReadPageLinksAsync(uint index)
        {
            await textGate.WaitAsync();
            try
            {
                if (disposed) return null;
                if (initialization == null) initialization = InitializeAsync();
                await initialization;
                if (disposed) return null;
                return await document.ReadPageLinksAsync(index);
            }
            finally { textGate.Release(); }
        }
    }
}
