# Run from a 64-bit Windows machine with PowerShell 7 and .NET Framework 4.8.
$ErrorActionPreference='Stop'
if (!$IsWindows -or ![Environment]::Is64BitOperatingSystem) {throw 'PinTask requires 64-bit Windows and PowerShell 7.'}
Set-Location -LiteralPath $PSScriptRoot
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $framework 'csc.exe'
$wpf=Join-Path $framework 'WPF'
New-Item -ItemType Directory -Force -Path 'build' | Out-Null
if (!(Test-Path -LiteralPath $csc)) {throw "Missing .NET Framework compiler at $csc"}
& $csc /nologo /optimize+ /out:build\Logo.exe /r:System.Drawing.dll src\Logo.cs
if ($LASTEXITCODE -ne 0) {throw 'Icon build failed'}
& .\build\Logo.exe build\PinTask.ico
if ($LASTEXITCODE -ne 0) {throw 'Icon rendering failed'}
$refs=@("/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",'/r:System.Net.Http.dll','/r:System.Security.dll','/r:System.Xaml.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll')
$src=Get-ChildItem -LiteralPath 'src' -Filter '*.cs' | Where-Object Name -ne 'Logo.cs' | Select-Object -ExpandProperty FullName
# The EXE is also distributed on its own. Keep the full notices inside it.
$notices=@('/resource:LICENSE,LICENSE','/resource:src\Lucide-LICENSE.txt,Lucide-LICENSE.txt','/resource:src\Feather-LICENSE.txt,Feather-LICENSE.txt')
& $csc /nologo /codepage:65001 /optimize+ /target:winexe /platform:anycpu /main:PinTask.App /out:build\PinTask.exe /win32manifest:src\PinTask.manifest /win32icon:build\PinTask.ico @notices @refs @src
if ($LASTEXITCODE -ne 0) {throw 'Build failed'}
Copy-Item -LiteralPath 'src\Lucide-LICENSE.txt','src\Feather-LICENSE.txt' -Destination 'build'
Copy-Item -LiteralPath 'LICENSE' -Destination 'build'
Write-Output "Built $PSScriptRoot\build\PinTask.exe"
