$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$outputRoot = Join-Path $repoRoot 'artifacts/native-tests'
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
$executable = Join-Path $outputRoot 'PdfExplorerTests.exe'
& (& (Join-Path $PSScriptRoot 'Get-TestCSharpCompiler.ps1')) /nologo /target:exe /define:CPPWINRT_RENDERER "/out:$executable" (Join-Path $repoRoot 'LitePdfViewer/MainPage.Explorer.cs') (Join-Path $repoRoot 'tests/PdfExplorerTests.cs')
if ($LASTEXITCODE) { throw 'Explorer command test compilation failed.' }
& $executable
if ($LASTEXITCODE) { throw 'Explorer command regression failed.' }
