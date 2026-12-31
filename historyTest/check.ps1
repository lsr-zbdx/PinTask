$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $framework 'csc.exe'
$wpf=Join-Path $framework 'WPF'
$refs=@("/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",'/r:System.Net.Http.dll','/r:System.Security.dll','/r:System.Xaml.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll')
$src=Get-ChildItem -LiteralPath '..\src' -Filter '*.cs' | Where-Object Name -ne 'Logo.cs' | Select-Object -ExpandProperty FullName
$view=Get-Content -LiteralPath '..\src\View.cs' -Raw -Encoding UTF8
if($view -notmatch '\bgreen\b'){$stub='namespace PinTask {public partial class Board{ System.Windows.Media.Brush green{get{return B(m.Dark?"8ECAAD":"246C4F");}}}}'}else{$stub=''}
$raw=$src | ForEach-Object {Get-Content -LiteralPath $_ -Raw -Encoding UTF8}
if(!($raw -match 'void Settings\(')){$stub+='namespace PinTask {public partial class Board{void Settings(){throw new System.NotImplementedException();}}}'}
if(!($raw -match 'CheckBox Check\(')){$stub+='namespace PinTask {public partial class Board{System.Windows.Controls.CheckBox Check(string label,bool val){throw new System.NotImplementedException();}}}'}
$stub | Set-Content -LiteralPath historyStub.cs -Encoding utf8NoBOM
& $csc /nologo /codepage:65001 /optimize+ /target:exe /platform:x64 /main:PinTask.Board /out:Review.exe @refs @src Checks.cs OrderTests.cs historyStub.cs
if ($LASTEXITCODE -ne 0) {throw 'Build failed'}
& .\Review.exe
if ($LASTEXITCODE -ne 0) {throw 'Verification failed'}
