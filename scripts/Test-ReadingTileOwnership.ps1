$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$output = Join-Path $repoRoot 'artifacts/native-tests/reading-tile-ownership'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$exe = Join-Path $output 'ReadingTileOwnershipTests.exe'
& (& (Join-Path $PSScriptRoot 'Get-TestCSharpCompiler.ps1')) /nologo /target:exe "/out:$exe" `
    (Join-Path $repoRoot 'LitePdfViewer/ReadingTileOwnership.cs') (Join-Path $repoRoot 'tests/ReadingTileOwnershipTests.cs')
if ($LASTEXITCODE) { throw 'Live Tile ownership test compilation failed.' }
& $exe
if ($LASTEXITCODE) { throw 'Live Tile ownership regression failed.' }
