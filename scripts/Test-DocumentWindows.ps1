$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$folder = Join-Path $root 'artifacts/native-tests'
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$output = Join-Path $folder 'DocumentWindowRegistryTests.exe'
& (& (Join-Path $PSScriptRoot 'Get-TestCSharpCompiler.ps1')) /nologo /target:exe "/out:$output" (Join-Path $root 'LitePdfViewer/DocumentWindowRegistry.cs') (Join-Path $root 'tests/DocumentWindowRegistryTests.cs')
if ($LASTEXITCODE) { throw 'Document window regression did not compile.' }
& $output
if ($LASTEXITCODE) { throw 'Document window regression failed.' }
