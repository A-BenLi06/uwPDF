param([switch]$Tabs, [switch]$Xbox)
# Run the real reader in a separate developer package with no file associations.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Push-Location $root
$qaName='Ben.uwPDF.PresentationQA'
$qa=Join-Path $root ('artifacts/presentation-qa/'+[guid]::NewGuid().ToString('N'))
$lockPath=Join-Path $root 'LitePdfViewer/project.lock.json'
$lock=[IO.File]::ReadAllBytes($lockPath)
$registered=$false
try {
    if(Get-AppxPackage -Name $qaName){throw 'A presentation QA installation already exists.'}
    New-Item -ItemType Directory -Path $qa -Force | Out-Null
    $app=Get-Content LitePdfViewer/App.xaml.cs -Raw
    if ($Xbox) {
        # Force the device policy only in this isolated test application's App.xaml.cs.
        $device='string.Equals(AnalyticsInfo.VersionInfo.DeviceFamily, "Windows.Xbox", StringComparison.Ordinal)'
        if (!$app.Contains($device)) { throw 'Xbox device check changed.' }
        $app=$app.Replace($device,'true')
    }
    $entry=if($Xbox){'RunXboxQa'}elseif($Tabs){'RunTabsQa'}else{'RunPresentationQa'}
    $fixture=if($Xbox){'XboxQa.cs'}elseif($Tabs){'DocumentTabsQa.cs'}else{'PresentationQa.cs'}
    $marker='            if (!string.IsNullOrWhiteSpace(arguments)) host.ActiveReader?.OpenLaunchArguments(arguments);'
    if(!$app.Contains($marker)){throw 'Reader activation hook changed.'}
    $app.Replace($marker,"            host.ActiveReader.$entry();") | Set-Content "$qa/App.xaml.cs" -Encoding utf8
    @"
<Project xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
    <Target Name="InjectPresentationQA" BeforeTargets="CoreCompile"><ItemGroup>
        <Compile Remove="App.xaml.cs" />
        <Compile Include="$qa\App.xaml.cs" />
        <Compile Include="$root\tests\$fixture" />
        <Compile Include="$root\tests\ReaderCapture.cs" />
    </ItemGroup></Target>
</Project>
"@ | Set-Content "$qa/qa.targets" -Encoding utf8
    & ./.tools/nuget-3.5.0.exe restore LitePdfViewer.sln -ConfigFile NuGet.Config -NonInteractive
    if($LASTEXITCODE){throw 'NuGet restore failed.'}
    & 'C:/Program Files (x86)/MSBuild/14.0/Bin/MSBuild.exe' LitePdfViewer/LitePdfViewer.csproj /nologo /nr:false /v:minimal /p:Configuration=Debug /p:Platform=x64 /p:AppxPackageSigningEnabled=false /p:AppxBundle=Never "/p:CustomAfterMicrosoftCommonTargets=$qa\qa.targets" "/p:AppxPackageDir=$qa\packages\" "/p:OutputPath=$qa\bin\" "/p:IntermediateOutputPath=$qa\obj\" *> "$qa/build.log"
    if($LASTEXITCODE){ Get-Content "$qa/build.log" -Tail 14; throw 'UWP build failed.' }
    $package=Get-ChildItem "$qa/packages" -Recurse -Filter 'LitePdfViewer*.appx'
    $layout="$qa/layout"
    [IO.Compression.ZipFile]::ExtractToDirectory($package.FullName,$layout)
    $manifestPath="$layout/AppxManifest.xml"
    [xml]$manifest=Get-Content $manifestPath -Raw
    $manifest.Package.Identity.Name=$qaName
    $extensions=$manifest.Package.Applications.Application.Extensions
    if($extensions){[void]$extensions.ParentNode.RemoveChild($extensions)}
    $manifest.Save($manifestPath)
    Add-AppxPackage -Register $manifestPath
    $registered=$true
    $pkg=Get-AppxPackage -Name $qaName
    $state=Join-Path $env:LOCALAPPDATA "Packages/$($pkg.PackageFamilyName)/LocalState"
    & python tests/GenerateZoomQualityFixture.py $state
    if($LASTEXITCODE){throw 'Fixture generation failed.'}
    $activation=Get-Content tests/ReaderQaActivation.cs -Raw
    Add-Type -TypeDefinition $activation.Replace('Ben.LitePdfViewerPreview_z6xh1x1kg5n3j',$pkg.PackageFamilyName)
    $qaPid=[ReaderQaActivation]::Launch('presentation-qa')
    $deadline=[DateTime]::UtcNow.AddSeconds(45)
    do {
        Start-Sleep -Milliseconds 400
        $report=Get-Content "$state/report.txt" -Raw -ErrorAction SilentlyContinue
        if($report){break}
    } while ([DateTime]::UtcNow -lt $deadline -and (Get-Process -Id $qaPid -ErrorAction SilentlyContinue))
    Get-ChildItem $state -Filter '*.png' | Copy-Item -Destination $qa
    Write-Output $qa
    $report | Tee-Object -FilePath "$qa/report.txt"
    if($report -notmatch ' PASS$'){throw "$entry failed or timed out."}
} finally {
    [IO.File]::WriteAllBytes($lockPath,$lock)
    Pop-Location
    if($registered){Get-AppxPackage -Name $qaName | Remove-AppxPackage}
}
