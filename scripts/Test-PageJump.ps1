$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$source = Get-Content (Join-Path $repoRoot 'LitePdfViewer/MainPage.xaml.cs') -Raw -Encoding UTF8
$parser = [regex]::Match($source, '(?ms)^        private static bool TryReadPageNumber\(.*?^        \}')
if (!$parser.Success) { throw 'Page number parser was not found.' }
$output = Join-Path $repoRoot 'artifacts/native-tests/page-jump'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$test = Join-Path $output 'PageJumpTests.cs'
@"
using System;
internal static class PageJumpTests
{
$($parser.Value)
    private static void Main()
    {
        uint result;
        if (!TryReadPageNumber("1", 5, out result) || result != 1 ||
            !TryReadPageNumber(" \uFF13 ", 5, out result) || result != 3 ||
            !TryReadPageNumber("005", 5, out result) || result != 5 ||
            !TryReadPageNumber("4294967295", uint.MaxValue, out result) || result != uint.MaxValue)
            throw new Exception("A valid page number was rejected or changed.");
        foreach (var invalid in new[] { "", "  ", "0", "-1", "6", "1.5", "1,000", "1e1", "4294967296" })
        {
            if (TryReadPageNumber(invalid, 5, out result)) throw new Exception("Invalid page number: " + invalid);
        }
        if (TryReadPageNumber("4294967296", uint.MaxValue, out result)) throw new Exception("Overflow accepted.");
        Console.WriteLine("PASS: page number bounds, invalid and overflow input, and full-width digits.");
    }
}
"@ | Set-Content -LiteralPath $test -Encoding UTF8
$exe = Join-Path $output 'PageJumpTests.exe'
& (& (Join-Path $PSScriptRoot 'Get-TestCSharpCompiler.ps1')) /nologo /target:exe "/out:$exe" $test
if ($LASTEXITCODE) { throw 'Could not compile the page number regression.' }
& $exe
if ($LASTEXITCODE) { throw 'Page number regression failed.' }
