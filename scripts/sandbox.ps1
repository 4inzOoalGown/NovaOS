#Requires -Version 5.1
# Prüft NovaOS in der Windows-Sandbox, der Computer selbst bleibt unverändert
param(
    [Parameter(Mandatory)] [string] $Zip,
    [string] $Results = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'NovaOS-Prüfung'),
    [string] $Password = (Read-Host 'Passwort')
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$sandbox = Join-Path $env:SystemRoot 'System32\WindowsSandbox.exe'
if (-not (Test-Path $sandbox)) {
    throw 'Die Windows-Sandbox ist nicht eingeschaltet. Windows-Suche: „Windows-Features aktivieren oder deaktivieren“, dort „Windows-Sandbox“ ankreuzen und neu starten.'
}
$Zip = (Resolve-Path $Zip).Path
$sum = "$Zip.sha256"
if ((Test-Path $sum) -and (Get-Content $sum -Raw).Split(' ')[0] -ne (Get-FileHash $Zip -Algorithm SHA256).Hash) {
    throw 'Die Prüfsumme der ZIP-Datei stimmt nicht.'
}
$work = Join-Path ([IO.Path]::GetTempPath()) "NovaOS-Sandbox-$PID"
New-Item -ItemType Directory -Force $work, $Results | Out-Null
$Results = (Resolve-Path $Results).Path
Expand-Archive $Zip $work
Copy-Item (Join-Path $PSScriptRoot 'verify.ps1') $work
$package = (Get-ChildItem $work -Directory | Select-Object -First 1).Name

$inside = 'C:\NovaOS-Test'
$command = "powershell.exe -ExecutionPolicy Bypass -NoExit -File $inside\verify.ps1 -Package $inside\$package -Results C:\Ergebnis -Password `"$Password`""
$settings = @"
<Configuration>
  <Networking>Disable</Networking>
  <ClipboardRedirection>Disable</ClipboardRedirection>
  <MappedFolders>
    <MappedFolder><HostFolder>$([Security.SecurityElement]::Escape($work))</HostFolder><SandboxFolder>$inside</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>
    <MappedFolder><HostFolder>$([Security.SecurityElement]::Escape($Results))</HostFolder><SandboxFolder>C:\Ergebnis</SandboxFolder><ReadOnly>false</ReadOnly></MappedFolder>
  </MappedFolders>
  <LogonCommand><Command>$([Security.SecurityElement]::Escape($command))</Command></LogonCommand>
</Configuration>
"@
$file = Join-Path $work 'NovaOS.wsb'
[IO.File]::WriteAllText($file, $settings)
Start-Process $sandbox -ArgumentList "`"$file`""
Write-Host "Die Sandbox startet und prüft NovaOS von selbst. Das dauert etwa zwei Minuten."
Write-Host "Ergebnis: $Results"
Write-Host "Danach die Sandbox schließen. Dieser Ordner kann dann weg: $work"
