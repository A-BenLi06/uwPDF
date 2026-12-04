$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$output = Join-Path $repoRoot 'artifacts/native-tests/pinned-pdf-tile'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$exe = Join-Path $output 'PinnedPdfTileIdTests.exe'
$sources = @((Join-Path $repoRoot 'LitePdfViewer/PinnedPdfTileId.cs'), (Join-Path $repoRoot 'tests/PinnedPdfTileIdTests.cs'))
& (& (Join-Path $PSScriptRoot 'Get-TestCSharpCompiler.ps1')) /nologo /target:exe "/out:$exe" @sources
if ($LASTEXITCODE) { throw 'Pinned PDF regression test compilation failed.' }
& $exe
if ($LASTEXITCODE) { throw 'Pinned PDF regression test failed.' }
