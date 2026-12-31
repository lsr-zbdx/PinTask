$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$root=Join-Path $PSScriptRoot '..\src'
$files=Get-ChildItem -LiteralPath $root -Filter '*.cs' | Where-Object { $_.Name -ne 'Logo.cs' } | Select-Object -ExpandProperty FullName
$out=Join-Path $PSScriptRoot 'Smoke.exe'
& "$fx\csc.exe" /nologo /target:exe /main:PinTask.Board /platform:x64 /codepage:65001 /r:System.Core.dll /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.Net.Http.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xaml.dll "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\WindowsBase.dll" "/out:$out" $files (Join-Path $PSScriptRoot 'Smoke.cs')
if ($LASTEXITCODE -ne 0) {throw 'Compile failed'}
& $out
if ($LASTEXITCODE -ne 0) {throw 'Synthetic verification failed'}
