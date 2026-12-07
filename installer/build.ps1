[CmdletBinding()]
param([string]$VendorDirectory)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$build = Join-Path $project 'build'
$staging = Join-Path $build 'staging'
[void][IO.Directory]::CreateDirectory($staging)
if (!$VendorDirectory) { $VendorDirectory = Join-Path $build 'Companions' }
$windhawk = Join-Path $staging 'WindHawk'
if (!(Test-Path -LiteralPath (Join-Path $windhawk 'windhawk.ini'))) {
    $setup = Join-Path $VendorDirectory 'WindhawkSetup.exe'
    if ((Get-FileHash -LiteralPath $setup).Hash -ne '4D93016570F982326EEBDFC9068E924FF21F6448534EA32672BB4C1D52A8193B') {
        throw 'Expected the official Windhawk 1.7.3 offline installer.'
    }
    $process = Start-Process -FilePath $setup -ArgumentList "/portable /S /LANG=1049 /D=$windhawk" -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode) { throw "Portable staging failed: $($process.ExitCode)" }
}
$archives = @{'core-runtime.zip' = 'runtime'; 'desktop-runtime.zip' = 'windowsdesktop'}
foreach ($name in $archives.Keys) {
    $target = Join-Path $staging $name
    if (Test-Path -LiteralPath $target) { continue }
    if (!$release) {
        $metadata = Invoke-RestMethod 'https://builds.dotnet.microsoft.com/dotnet/release-metadata/9.0/releases.json'
        $release = $metadata.releases | Where-Object { $_.'release-version' -eq '9.0.20' } | Select-Object -First 1
    }
    $section = $release.($archives[$name])
    $asset = $section.files | Where-Object { $_.rid -eq 'win-x64' -and $_.name -like '*.zip' } | Select-Object -First 1
    if (!$asset) { throw "Missing Microsoft release asset: $name" }
    Invoke-WebRequest $asset.url -UseBasicParsing -OutFile $target
}
& (Join-Path $project 'build.ps1') -ExecutableName 'WinTune.exe'
& python -B -W ignore::DeprecationWarning (Join-Path $PSScriptRoot 'package.py')
if ($LASTEXITCODE -ne 0) { throw 'MSI build failed (requires Windows Python 3.11).' }