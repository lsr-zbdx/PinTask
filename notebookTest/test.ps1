$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $framework 'csc.exe'
$wpf=Join-Path $framework 'WPF'
$refs=@("/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",'/r:System.Net.Http.dll','/r:System.Security.dll','/r:System.Xaml.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:System.Xml.dll','/r:System.Xml.Linq.dll')
$src=Get-ChildItem -LiteralPath '..\src' -Filter '*.cs' | Where-Object Name -ne 'Logo.cs' | Select-Object -ExpandProperty FullName
& $csc /nologo /langversion:5 /codepage:65001 /utf8output /optimize+ /target:exe /platform:x64 /main:PinTask.Board /out:NotebookCheck.exe @refs @src Check.cs
if ($LASTEXITCODE -ne 0) {throw 'Build failed'}
& .\NotebookCheck.exe
if ($LASTEXITCODE -ne 0) {throw 'Verification failed'}
