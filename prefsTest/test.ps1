param([int]$Area=728)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$base=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf=Join-Path $base WPF
$refs=@("/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",'/r:System.Net.Http.dll','/r:System.Security.dll','/r:System.Xaml.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll')
$src=Get-ChildItem -LiteralPath '..\src' -Filter '*.cs' | Where-Object Name -ne 'Logo.cs' | ForEach-Object {
 $code=Get-Content -Encoding UTF8 -Raw -LiteralPath $_.FullName
 $code=$code.Replace('Owner=owner??this,','').Replace('w.ShowDialog();','Capture(w);')
 $code=$code.Replace('Smart.Source()','""').Replace('Smart.ModelName()','"gpt-4.1-mini"').Replace('App.AutoStart()','false').Replace('App.AutoStart(autoRun);','throw new Exception();').Replace('App.AutoStart(starting);','throw new Exception();')
 $code=$code.Replace('var a=WorkArea();body.Margin',"var a=new Rect(0,0,1366,$Area);body.Margin").Replace('savedTop=Top;var area=WorkArea();',"savedTop=Top;var area=new Rect(0,0,1366,$Area);")
 $path=Join-Path $PSScriptRoot $_.Name
 Set-Content -LiteralPath $path -Value $code -Encoding utf8
 $path
}
& "$base\csc.exe" /nologo /codepage:65001 /optimize+ /target:exe /platform:x64 /main:PinTask.Board /out:Test.exe @refs @src 'Check.cs'
if ($LASTEXITCODE -ne 0) {throw 'Build failed'}
& '.\Test.exe' $Area
if ($LASTEXITCODE -ne 0) {throw 'Verification failed'}
