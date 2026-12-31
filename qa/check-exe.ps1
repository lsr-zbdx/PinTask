# Run with Windows PowerShell (x86 and x64) to exercise the shipped assembly itself.
param(
    [string]$Exe = (Join-Path $PSScriptRoot '..\build\PinTask.exe'),
    [ValidateSet(32,64)][int]$Bits = [IntPtr]::Size * 8
)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop' -or [IntPtr]::Size * 8 -ne $Bits) {
    throw "Run with $Bits-bit Windows PowerShell."
}
$root = Split-Path -Parent $PSScriptRoot
$exePath = (Resolve-Path -LiteralPath $Exe).Path
$assembly = [Reflection.Assembly]::LoadFrom($exePath)
if ($assembly.GetName().ProcessorArchitecture -ne 'MSIL') { throw 'Expected AnyCPU' }
$payload = $assembly.GetType('PinTask.QuietBalloon+Payload', $true)
$expected = if ($Bits -eq 32) { 956 } else { 976 }
if ([Runtime.InteropServices.Marshal]::SizeOf([type]$payload) -ne $expected) {
    throw "Unexpected NOTIFYICONDATAW layout for $Bits-bit processes"
}
foreach ($file in 'LICENSE','src\Lucide-LICENSE.txt','src\Feather-LICENSE.txt') {
    $name = [IO.Path]::GetFileName($file)
    $stream = $assembly.GetManifestResourceStream($name)
    if (!$stream) { throw "Missing resource $name" }
    try {
        $sourceHash = (Get-FileHash -LiteralPath (Join-Path $root $file)).Hash
        if ((Get-FileHash -InputStream $stream).Hash -ne $sourceHash) { throw "Mismatch for $name" }
    } finally { $stream.Dispose() }
}
Add-Type -AssemblyName PresentationFramework,System.Drawing
$icon = [Drawing.Icon]::ExtractAssociatedIcon($exePath)
if (!$icon) { throw 'Missing tray icon' }
$icon.Dispose()
# Test mode keeps profiles, timers, tray and hotkeys separate from any running desktop app.
$store = [PinTask.Store]::new((Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))))
$model = $store.Load()
$model.Pinned = $false
[void][PinTask.Logic]::Put($model,$null,'Single file','Offline','',[PinTask.Logic]::Now())
$board = [PinTask.Board]::new($store,$model,$true)
try {
    $board.ShowActivated = $false
    $board.Opacity = 0
    $board.Show()
    $board.UpdateLayout()
    if (!$board.IsLoaded -or $board.ActualWidth -le 0 -or $board.ActualHeight -le 0) { throw 'No board' }
    foreach ($enabled in $true,$false) {
        if (![PinTask.Overlay]::PassThrough($board,$enabled)) { throw "PassThrough($enabled) failed" }
    }
} finally { $board.Close() }
"PASS $Bits-bit process: AnyCPU, licenses, icon, board, native click-through"
