$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force test | Out-Null
$framework=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $framework 'csc.exe'
$wpf=Join-Path $framework 'WPF'
$refs=@("/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",'/r:System.Net.Http.dll','/r:System.Security.dll','/r:System.Xaml.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll')
$src=Get-ChildItem -LiteralPath '../src' -Filter '*.cs' | Where-Object Name -ne 'Logo.cs' | ForEach-Object {
 $code=Get-Content -Encoding UTF8 -Raw -LiteralPath $_.FullName
 $code=$code.Replace('Owner=owner??this,','').Replace('w.ShowDialog();','Review(w);')
 $code=$code.Replace('Smart.Source()','""').Replace('Smart.ModelName()','"gpt-4.1-mini"')
 $p=Join-Path 'test' $_.Name
 Set-Content -LiteralPath $p -Value $code -Encoding UTF8
 $p
}
& $csc /nologo /codepage:65001 /target:exe /platform:x64 /main:PinTask.Board /out:test\Checks.exe @refs @src 'Checks.cs'
if($LASTEXITCODE -ne 0){throw 'build error'}
& .\test\Checks.exe
if($LASTEXITCODE -ne 0){throw 'test error'}
