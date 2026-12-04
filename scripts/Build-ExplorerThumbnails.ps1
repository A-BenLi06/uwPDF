param(
    [ValidateSet('x64', 'x86', 'ARM64')][string]$Platform = 'x64',
    [string]$SdkVersion = '10.0.26100.0',
    [string]$CertificateThumbprint
)
$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$source = Join-Path $repoRoot 'ExplorerThumbnails'
$output = Join-Path $repoRoot "artifacts/explorer-thumbnails/$Platform"
$layout = Join-Path $output 'layout'
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$vsRoots = @(& $vswhere -all -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath)
$vcRoot = $null
foreach ($vsRoot in $vsRoots) {
    $vcVersion = (Get-Content -LiteralPath "$vsRoot/VC/Auxiliary/Build/Microsoft.VCToolsVersion.default.txt" -Raw).Trim()
    $candidate = Join-Path $vsRoot "VC/Tools/MSVC/$vcVersion"
    if (Test-Path -LiteralPath "$candidate/bin/Hostx64/$Platform/cl.exe") { $vcRoot = $candidate; break }
}
if (!$vcRoot -and $Platform -eq 'ARM64') {
    $overlay = Join-Path $repoRoot 'artifacts/arm64-tools/toolchain.json'
    if (Test-Path -LiteralPath $overlay) {
        $vcRoot = (Get-Content -LiteralPath $overlay -Raw | ConvertFrom-Json).toolchain_root
    }
}
$sdkRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/10'
$sdkInclude = Join-Path $sdkRoot "Include/$SdkVersion"
$sdkBin = Join-Path $sdkRoot "bin/$SdkVersion/x64"
$compilerRoot = "$vcRoot/bin/Hostx64/$Platform"
$compiler = Join-Path $compilerRoot 'cl.exe'
foreach ($required in $compiler, "$vcRoot/lib/onecore/$Platform/libcpmt.lib", "$sdkInclude/cppwinrt/winrt/base.h",
    "$sdkRoot/Lib/$SdkVersion/um/$Platform/windowsapp.lib", "$sdkBin/makeappx.exe") {
    if (!(Test-Path -LiteralPath $required)) { throw "Missing $Platform companion build dependency $required" }
}

New-Item -ItemType Directory -Force -Path "$layout/Assets" | Out-Null
[xml]$manifest = Get-Content -LiteralPath "$source/AppxManifest.xml" -Raw
$identity = $manifest.Package.Identity
$identity.ProcessorArchitecture = $Platform.ToLowerInvariant()
$manifest.Save("$layout/AppxManifest.xml")
if ($CertificateThumbprint) {
    $certificate = Get-Item -LiteralPath "Cert:/CurrentUser/My/$CertificateThumbprint"
    if (!$certificate.HasPrivateKey -or $certificate.Subject -ne $identity.Publisher) {
        throw 'The chosen current-user signing certificate must have a signing key and match the companion publisher.'
    }
}

foreach ($asset in 'StoreLogo', 'Square150x150Logo', 'Square44x44Logo') {
    Copy-Item -LiteralPath "$repoRoot/LitePdfViewer/Assets/$asset.scale-100.png" -Destination "$layout/Assets/$asset.png"
}
$store = Get-Content -Raw -LiteralPath "$repoRoot/LitePdfViewer/StoreIdentity.json" | ConvertFrom-Json
@(
    '#define UWPDF_SIDELOAD_AUMID L"Ben.LitePdfViewerPreview_z6xh1x1kg5n3j!App"'
    '#define UWPDF_STORE_AUMID L"' + $store.packageFamilyName + '!App"'
) | Set-Content -LiteralPath "$output/ReaderTargets.h" -Encoding ascii

$provider = Join-Path $layout 'uwPDF.ThumbnailProvider.dll'
$launcher = Join-Path $layout 'uwPDF.ThumbnailLauncher.exe'
$fixture = Join-Path $output 'ExplorerThumbnailProviderTests.exe'
$saveInclude = $env:INCLUDE
$saveLib = $env:LIB
$savePath = $env:PATH
try {
    $env:PATH = "$compilerRoot;$sdkBin;$savePath"
    $env:INCLUDE = "$vcRoot/include;$sdkInclude/ucrt;$sdkInclude/shared;$sdkInclude/um;$sdkInclude/winrt;$sdkInclude/cppwinrt"
    $env:LIB = "$vcRoot/lib/onecore/$Platform;$sdkRoot/Lib/$SdkVersion/ucrt/$Platform;$sdkRoot/Lib/$SdkVersion/um/$Platform"
    $flags = @('/nologo', '/std:c++20', '/EHsc', '/W4', '/external:anglebrackets', '/external:W0', '/permissive-',
        '/MT', '/O2', '/guard:cf', '/DUNICODE', '/D_UNICODE', "/Fo$output/")
    $linkFlags = @('/DYNAMICBASE', '/NXCOMPAT')
    $providerLibraries = @('windowsapp.lib', 'shcore.lib', 'gdi32.lib', 'ole32.lib', 'uuid.lib')
    & $compiler @flags "/Fe$provider" "$source/ThumbnailProvider.cpp" /link @linkFlags /DLL "/DEF:$source/ThumbnailProvider.def" "/IMPLIB:$output/uwPDF.ThumbnailProvider.lib" @providerLibraries
    if ($LASTEXITCODE) { throw 'Explorer thumbnail provider compilation failed.' }
    & $compiler @flags "/FI$output/ReaderTargets.h" "/Fe$launcher" "$source/ThumbnailLauncher.cpp" /link @linkFlags /SUBSYSTEM:WINDOWS ole32.lib shell32.lib user32.lib uuid.lib
    if ($LASTEXITCODE) { throw 'Explorer thumbnail companion launcher compilation failed.' }
    & $compiler @flags "/I$source" "/Fe$fixture" "$repoRoot/tests/ExplorerThumbnailProviderTests.cpp" /link @linkFlags ole32.lib shell32.lib shlwapi.lib gdi32.lib uuid.lib
    if ($LASTEXITCODE) { throw 'Explorer thumbnail fixture compilation failed.' }
} finally {
    $env:INCLUDE = $saveInclude
    $env:LIB = $saveLib
    $env:PATH = $savePath
}
$package = Join-Path $output "uwPDF_ExplorerThumbnails_$($identity.Version)_$($identity.ProcessorArchitecture).appx"
& "$sdkBin/makeappx.exe" pack /d $layout /p $package /o
if ($LASTEXITCODE) { throw 'Explorer thumbnail companion packaging failed.' }
if ($CertificateThumbprint) {
    & "$sdkBin/signtool.exe" sign /fd SHA256 /sha1 $CertificateThumbprint /s My $package
    if ($LASTEXITCODE) { throw 'Explorer thumbnail companion signing failed.' }
    & (Join-Path $PSScriptRoot 'Test-AppxCryptographicSignature.ps1') -PackagePath $package -CertificateThumbprint $CertificateThumbprint
}
$sourceCommit = (& git -C $repoRoot rev-parse HEAD).Trim()
[ordered]@{
    completed_utc = [DateTime]::UtcNow.ToString('o')
    source_commit = $sourceCommit
    platform = $Platform
    sdk_version = $SdkVersion
    compiler_sha256 = (Get-FileHash -LiteralPath $compiler).Hash
    appx_sha256 = (Get-FileHash -LiteralPath $package).Hash
    provider_sha256 = (Get-FileHash -LiteralPath $provider).Hash
    launcher_sha256 = (Get-FileHash -LiteralPath $launcher).Hash
    signed = [bool]$CertificateThumbprint
} | ConvertTo-Json | Set-Content -LiteralPath "$output/build-info.json" -Encoding utf8
Write-Output "Explorer thumbnail companion: $package"
