param([switch]$Exhaustive)
$ErrorActionPreference='Stop'
$runtime=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf=Join-Path $runtime 'WPF'
$compiler=Join-Path $runtime 'csc.exe'
$overlay=Join-Path $PSScriptRoot '..\src\Overlay.cs'
$tests=Join-Path $PSScriptRoot 'OverlayTest.cs'
$exe=Join-Path $PSScriptRoot 'OverlayTest.exe'
$refs=@("/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",'/r:System.Xaml.dll')
& $compiler /nologo /target:exe /platform:x64 /codepage:65001 /optimize+ /warnaserror+ "/out:$exe" @refs $overlay $tests
if ($LASTEXITCODE -ne 0) {throw 'Overlay test build failed'}
if ($Exhaustive) { & $exe --exhaustive } else { & $exe }
if ($LASTEXITCODE -ne 0) {throw 'Overlay tests failed'}
