# uwPDF Explorer thumbnails

The optional desktop package registers its own PDF file association and hosts a native COM thumbnail provider. Windows calls the provider through its packaged COM surrogate and supplies an input stream. The provider uses Windows.Data.Pdf to rasterize the first page, with a 128 MiB input limit and a 1,024-pixel maximum thumbnail edge. The small launcher forwards file activation to the separately installed uwPDF app, using the sideload identity first and the Microsoft Store identity as a fallback.

Install the desktop companion alongside uwPDF. Make **uwPDF Explorer thumbnails** the PDF app in Windows Default Apps to use its association in File Explorer. An icon view with thumbnails enabled can then show the first page of supported PDFs. To restore the previous PDF app, select it in Default Apps before removing the companion.

The companion is an APPX because the desktop thumbnail extension begins in Windows 10 version 1703. Its restricted desktop capability applies to the companion package. The separate UWP reader keeps its existing Windows 10 version 1607 minimum, or version 1809 for ARM64, and ordinary Store identity.

## Build and verify

From the checkout root, run PowerShell 7 with Visual Studio C++ build tools and Windows SDK 10.0.26100.0:

~~~powershell
pwsh -File ./scripts/Build-ExplorerThumbnails.ps1 -Platform x64
& ./artifacts/explorer-thumbnails/x64/ExplorerThumbnailProviderTests.exe (Resolve-Path ./artifacts/explorer-thumbnails/x64/layout/uwPDF.ThumbnailProvider.dll).Path (Resolve-Path ./skim-sample.pdf).Path
~~~

Use x86, x64, or ARM64 for the device architecture. Use the optional CertificateThumbprint argument to sign the APPX with a current-user code-signing certificate matching the manifest publisher. To install a signed build, follow the reader's public certificate trust procedure on that Windows machine. Keep the signing key private.

The fixture can also use --registered instead of the DLL path after installing the companion. This tests packaged COM activation and verifies the companion appears in the Shell's PDF app choices. A desktop acceptance pass should additionally choose the companion for PDFs, verify the first-page thumbnail and double-click behavior, then restore the previous PDF app and uninstall the companion.
