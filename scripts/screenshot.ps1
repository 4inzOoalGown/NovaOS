#Requires -Version 5.1
param(
    [Parameter(Mandatory)] [string] $Exe,
    [string] $Folder = 'artifacts/screenshots'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
New-Item -ItemType Directory -Force $Folder | Out-Null
$env:NOVAOS_DATA = Join-Path ([IO.Path]::GetTempPath()) "novaos-$PID"

function Save-Screen([string] $Name) {
    Start-Sleep -Seconds 2
    $area = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $image = New-Object Drawing.Bitmap $area.Width, $area.Height
    $canvas = [Drawing.Graphics]::FromImage($image)
    $canvas.CopyFromScreen($area.Location, [Drawing.Point]::Empty, $area.Size)
    $image.Save((Join-Path (Resolve-Path $Folder) "$Name.png"))
    $canvas.Dispose()
    $image.Dispose()
}

$log = Join-Path $env:NOVAOS_DATA 'logs/novaos.log'
$program = Start-Process $Exe -PassThru
try {
    for ($i = 0; $i -lt 60 -and -not ((Test-Path $log) -and (Select-String -Path $log -Pattern 'NovaOS bereit' -Quiet)); $i++) { Start-Sleep -Milliseconds 500 }
    Save-Screen '1-start'
    Start-Process $Exe -Wait
    Save-Screen '2-startmenue'
}
finally {
    Start-Process $Exe -ArgumentList '--exit' -Wait
    if (-not $program.WaitForExit(15000)) { $program.Kill() }
    if (Test-Path $log) { Copy-Item $log $Folder }
    Remove-Item $env:NOVAOS_DATA -Recurse -Force -ErrorAction SilentlyContinue
}
if ($program.ExitCode -ne 0) { throw "NovaOS endete mit Code $($program.ExitCode)" }
