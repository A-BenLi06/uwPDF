$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$sourcePath = Join-Path $repoRoot 'LitePdfViewer/MainPage.Thumbnails.cs'
$source = Get-Content -LiteralPath $sourcePath -Raw
function Get-ThumbnailSource([string] $Start, [string] $End) {
    $first = $source.IndexOf($Start, [StringComparison]::Ordinal)
    if ($first -lt 0) { throw "Missing production thumbnail section: $Start" }
    $last = $source.IndexOf($End, $first + $Start.Length, [StringComparison]::Ordinal)
    if ($last -lt 0) { throw "Missing production thumbnail boundary: $End" }
    $source.Substring($first, $last - $first)
}
$sections = @(
    (Get-ThumbnailSource 'private const double ThumbnailRowHeight' 'private void InitializeThumbnailInput('),
    (Get-ThumbnailSource 'private void UpdateThumbnailWindow()' 'private void AddThumbnailPlaceholder('),
    (Get-ThumbnailSource 'private static void ReleaseThumbnail(' 'private void ThumbnailScroller_SizeChanged(')
)
$output = Join-Path $repoRoot 'artifacts/native-tests/thumbnail-scroll'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$generated = Join-Path $output 'ThumbnailScroll.production.cs'
('using System; using System.Collections.Generic; using Windows.UI.Xaml.Controls; namespace LitePdfViewer { public sealed partial class MainPage { ' + ($sections -join "`n") + ' } }') | Set-Content -LiteralPath $generated -Encoding UTF8
$executable = Join-Path $output 'PdfThumbnailScrollTests.exe'
& (& (Join-Path $PSScriptRoot 'Get-TestCSharpCompiler.ps1')) /nologo /target:exe "/out:$executable" $generated (Join-Path $repoRoot 'tests/PdfThumbnailScrollTests.cs')
if ($LASTEXITCODE) { throw 'Thumbnail scroll test compilation failed.' }
& $executable
if ($LASTEXITCODE) { throw 'Production thumbnail scroll tests failed.' }
