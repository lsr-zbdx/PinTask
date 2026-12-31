param([switch]$OfflineClock,[switch]$Transport,[switch]$Profiles,[switch]$LocalReminder,[switch]$Recognition,[switch]$AiReview,[switch]$NoteOrder,[switch]$Done,[switch]$Resize,[switch]$Menu,[switch]$Perf,[switch]$Board,[string]$Source)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$base=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf=Join-Path $base WPF
$refs=@("/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll",'/r:System.Net.Http.dll','/r:System.Security.dll','/r:System.Xaml.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll')
if(!$Source){$Source='..\src'}
$src=Get-ChildItem -LiteralPath $Source -Filter '*.cs' | Where-Object Name -ne 'Logo.cs' | Select-Object -ExpandProperty FullName
$name=if($OfflineClock){'OfflineClockCheck'}elseif($Profiles){'ProfileCheck'}elseif($Transport){'TransportCheck'}elseif($LocalReminder){'LocalReminderCheck'}elseif($Recognition){'RecognitionCheck'}elseif($AiReview){'AiReviewCheck'}elseif($NoteOrder){'NoteOrderCheck'}elseif($Done){'DoneCheck'}elseif($Resize){'SizeCheck'}elseif($Menu){'MenuCheck'}elseif($Board){'BoardCheck'}elseif($Perf){'Perf'}else{'Smoke'}
& "$base\csc.exe" /nologo /codepage:65001 /optimize+ /target:exe /platform:x64 /main:PinTask.Board "/out:$name.exe" @refs @src "$name.cs"
if ($LASTEXITCODE -ne 0) {throw 'Build failed'}
& ".\$name.exe"
if ($LASTEXITCODE -ne 0) {throw 'Verification failed'}
