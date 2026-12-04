$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$output = Join-Path $repoRoot 'artifacts/native-tests/reading-tile'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$exe = Join-Path $output 'ReadingTileContentTests.exe'
$sources = @((Join-Path $repoRoot 'LitePdfViewer/ReadingTileContent.cs'), (Join-Path $repoRoot 'tests/ReadingTileContentTests.cs'))
& (& (Join-Path $PSScriptRoot 'Get-TestCSharpCompiler.ps1')) /nologo /target:exe /r:System.Xml.Linq.dll "/out:$exe" @sources
if ($LASTEXITCODE) { throw 'Live Tile regression test compilation failed.' }
& $exe (Join-Path $output 'sample.xml')
if ($LASTEXITCODE) { throw 'Live Tile regression test failed.' }
