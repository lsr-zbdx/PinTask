$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$program = Join-Path $PSScriptRoot 'VerifySmart.exe'
& $compiler /nologo /target:exe /codepage:65001 /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.Net.Http.dll "/out:$program" (Join-Path $PSScriptRoot '..\src\Smart.cs') (Join-Path $PSScriptRoot '..\src\SmartTime.cs') (Join-Path $PSScriptRoot 'VerifySmart.cs')
if ($LASTEXITCODE -ne 0) { throw "Compilation failed ($LASTEXITCODE)." }
& $program
if ($LASTEXITCODE -ne 0) { throw "Test failed ($LASTEXITCODE)." }
