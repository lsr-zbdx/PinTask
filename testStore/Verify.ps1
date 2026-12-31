$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$program = Join-Path $PSScriptRoot 'VerifyStore.exe'
& $compiler /nologo /target:exe /codepage:65001 /r:System.Web.Extensions.dll "/out:$program" (Join-Path $PSScriptRoot '..\src\Store.cs') (Join-Path $PSScriptRoot 'VerifyStore.cs')
if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)." }
& $program
if ($LASTEXITCODE -ne 0) { throw "Test failed ($LASTEXITCODE)." }
