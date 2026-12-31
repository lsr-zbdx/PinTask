$ErrorActionPreference='Stop'
$runtime=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf=Join-Path $runtime 'WPF'
$compiler=Join-Path $runtime 'csc.exe'
$overlay=Join-Path $PSScriptRoot '..\src\Overlay.cs'
$tests=Join-Path $PSScriptRoot 'OverlayLive.cs'
$exe=Join-Path $PSScriptRoot 'OverlayLive.exe'
$refs=@("/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",'/r:System.Xaml.dll')
& $compiler /nologo /target:exe /platform:x64 /codepage:65001 /optimize+ /warnaserror+ "/out:$exe" @refs $overlay $tests
if ($LASTEXITCODE -ne 0) {throw 'Live overlay test build failed'}
& $exe
if ($LASTEXITCODE -ne 0) {throw 'Live overlay tests failed'}
