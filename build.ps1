[CmdletBinding()]
param([switch]$Test, [string]$ExecutableName = 'WinTune.exe')
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:SystemRoot 'Microsoft.NET\Framework\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$outDir = Join-Path $PSScriptRoot 'build'
[void][IO.Directory]::CreateDirectory($outDir)
$source = Join-Path $PSScriptRoot 'src'
$files = @(Get-ChildItem -LiteralPath $source -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
$refs = @('WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'System.Xaml.dll', 'System.Xml.Linq.dll')
$options = @('/nologo', '/platform:anycpu', '/optimize+', '/warnaserror+', '/codepage:65001')
$options += @($refs | ForEach-Object { '/reference:' + (Join-Path $framework $_) })
$options += '/resource:' + (Join-Path $source 'MainWindow.xaml') + ',MainWindow.xaml'
$options += '/resource:' + (Join-Path $source 'services.tsv') + ',services.tsv'
$options += '/win32manifest:' + (Join-Path $source 'app.manifest')
$options += '/win32icon:' + (Join-Path $source 'WinTune.ico')
$exe = Join-Path $outDir $ExecutableName
& $compiler @options /target:winexe "/out:$exe" @files
if ($LASTEXITCODE -ne 0) { throw 'WinTune build failed.' }
Write-Host $exe
if ($Test) {
    $checks = Join-Path $outDir 'WinTune.Tests.exe'
    $suite = Join-Path $PSScriptRoot 'tests\Checks.cs'
    & $compiler @options /target:exe /main:Checks "/out:$checks" @files $suite
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    & $checks
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
}

