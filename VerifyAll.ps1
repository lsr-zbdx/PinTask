$ErrorActionPreference='Stop'
$base=$PSScriptRoot
& (Join-Path $base 'build.ps1')
foreach ($arch in @('System32','SysWOW64')) {
  $bits=if ($arch -eq 'System32') {64} else {32}
  $hostExe=Join-Path $env:WINDIR "$arch\WindowsPowerShell\v1.0\powershell.exe"
  & $hostExe -NoProfile -STA -ExecutionPolicy RemoteSigned -File (Join-Path $base 'qa/check-exe.ps1') -Bits $bits
  if ($LASTEXITCODE -ne 0) {throw "Failed $bits-bit EXE check"}
}
$steps=@('test/verify.ps1','composeTest/test.ps1','prefsTest/test.ps1','historyTest/check.ps1','testStore/Verify.ps1','testStore/VerifySmart.ps1','reminderTest/Test.ps1','notebookTest/test.ps1','overlayTest/run.ps1','overlayTest/live.ps1','qa/check.ps1')
foreach($step in $steps){
  $out=& (Join-Path $base $step)
  if ($LASTEXITCODE -ne 0) {throw "Failed $step"}
  Write-Output ("$step   " + (($out | Select-Object -Last 2) -join ' / '))
}
& (Join-Path $base 'prefsTest/test.ps1') -Area 582 | Select-Object -Last 1
& (Join-Path $base 'qa/check.ps1') -Board
& (Join-Path $base 'qa/check.ps1') -Menu | Select-Object -Last 1
& (Join-Path $base 'qa/check.ps1') -Resize | Select-Object -Last 1
& (Join-Path $base 'qa/check.ps1') -Done | Select-Object -Last 1
& (Join-Path $base 'qa/check.ps1') -NoteOrder | Select-Object -Last 1
foreach($suite in @("LocalReminder","OfflineClock","Transport","Profiles","Recognition","AiReview")){
  $params=@{$suite=$true}
  & (Join-Path $base 'qa/check.ps1') @params | Select-Object -Last 1
}
& (Join-Path $base 'qa/check.ps1') -Perf
