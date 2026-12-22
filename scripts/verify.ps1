#Requires -Version 5.1
# Prüft ein entpacktes Paket: installieren, starten, reparieren, entfernen
param(
    [Parameter(Mandatory)] [string] $Package,
    [Parameter(Mandatory)] [string] $Results,
    [string] $Password = $env:NOVAOS_PASSWORD,
    [switch] $ThisComputer
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -and -not $env:CI -and -not $ThisComputer) {
    throw 'Diese Prüfung installiert und entfernt NovaOS. Sie ist für die Windows-Sandbox gedacht, siehe sandbox.ps1. Auf diesem Computer nur mit -ThisComputer.'
}
$uninstall = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\NovaOS'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$data = Join-Path $env:LOCALAPPDATA 'NovaOS'
$target = Join-Path $env:LOCALAPPDATA 'Programs\NovaOS'
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'NovaOS.lnk'
foreach ($found in $uninstall, $data, $target) {
    if (Test-Path $found) { throw "NovaOS ist hier schon vorhanden ($found). Die Prüfung würde es entfernen und bricht deshalb ab." }
}
$Package = (Resolve-Path $Package).Path
New-Item -ItemType Directory -Force $Results | Out-Null
$Results = (Resolve-Path $Results).Path
$setup = Join-Path $Package 'NovaOS-Setup.exe'
$report = Join-Path $Results 'ergebnis.txt'
$log = Join-Path $data 'logs\novaos.log'
$failed = 0

function Write-Line([string] $Text) {
    Write-Host $Text
    Add-Content -Path $report -Value $Text -Encoding UTF8
}

function Test-Step([string] $Name, [scriptblock] $Action) {
    try {
        $detail = (& $Action) -join ', '
        Write-Line "OK      $Name$(if ($detail) { ": $detail" })"
    }
    catch {
        $script:failed++
        Write-Line "FEHLER  ${Name}: $($_.Exception.Message)"
    }
}

function Assert-That($Condition, [string] $Message) {
    if (-not $Condition) { throw $Message }
}

function Wait-For([scriptblock] $Condition, [int] $Seconds) {
    $end = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $end) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 300
    }
    return [bool] (& $Condition)
}

function Invoke-Program([string] $Path, [string[]] $Arguments, [int] $Seconds = 120) {
    $options = if ($Arguments) { @{ ArgumentList = $Arguments } } else { @{} }
    $process = Start-Process $Path @options -PassThru
    $null = $process.Handle
    if (-not $process.WaitForExit($Seconds * 1000)) {
        $process.Kill()
        throw "$(Split-Path -Leaf $Path) antwortet nach $Seconds Sekunden nicht"
    }
    return $process.ExitCode
}

function Save-Screen([string] $Name) {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    $area = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $image = New-Object Drawing.Bitmap $area.Width, $area.Height
    $canvas = [Drawing.Graphics]::FromImage($image)
    try {
        $canvas.CopyFromScreen($area.Location, [Drawing.Point]::Empty, $area.Size)
        $image.Save((Join-Path $Results "$Name.png"))
    }
    finally {
        $canvas.Dispose()
        $image.Dispose()
    }
}

Set-Content -Path $report -Value "NovaOS-Paketprüfung, $(Get-Date -Format 'yyyy-MM-dd HH:mm')" -Encoding UTF8
$list = Get-Content (Join-Path $Package 'NovaOS.files.json') -Raw -Encoding UTF8 | ConvertFrom-Json
Write-Line "Version $($list.version), $([Environment]::OSVersion.VersionString)"

Test-Step 'Prüfsummen' {
    $wrong = @($list.files | Where-Object { (Get-FileHash (Join-Path $Package $_.path) -Algorithm SHA256).Hash -ne $_.hash })
    Assert-That ($wrong.Count -eq 0) "$($wrong.Count) Dateien stimmen nicht"
    "$(@($list.files).Count) Dateien"
}

Test-Step 'Installieren' {
    $code = Invoke-Program $setup '--install', '--quiet', '--no-autostart'
    Assert-That ($code -eq 0) "Code $code"
    Assert-That (Test-Path (Join-Path $target 'NovaOS.exe')) 'NovaOS.exe fehlt'
    $entry = Get-ItemProperty $uninstall
    Assert-That ($entry.DisplayVersion -eq $list.version) "Version $($entry.DisplayVersion)"
    Assert-That (Test-Path $link) 'Verknüpfung im Startmenü fehlt'
    $target
}

$program = $null
$ready = $false
Test-Step 'Starten' {
    $script:program = Start-Process (Join-Path $target 'NovaOS.exe') -PassThru
    $null = $script:program.Handle
    if ($Password) {
        Assert-That (Wait-For { $script:program.Refresh(); $script:program.MainWindowHandle -ne 0 } 30) 'Kein Fenster nach 30 Sekunden'
        Start-Sleep -Seconds 2
        try {
            Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
            $dialog = [Windows.Automation.AutomationElement]::FromHandle($script:program.MainWindowHandle)
            $parts = foreach ($id in 'Input', 'AcceptButton') {
                $dialog.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::AutomationIdProperty, $id)))
            }
            $parts[0].GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($Password)
            $parts[1].GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
            $typed = $true
        }
        catch { $typed = $false }
        $keys = Add-Type -PassThru -Name Keys -Namespace NovaTest -MemberDefinition '[DllImport("user32.dll", EntryPoint = "PostMessageW")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr first, IntPtr second);'
        if (-not $typed) { foreach ($letter in $Password.ToCharArray()) { $null = $keys::PostMessage($script:program.MainWindowHandle, 0x102, [IntPtr] [int] $letter, [IntPtr] 1) } }
        if (-not $typed) { $null = $keys::PostMessage($script:program.MainWindowHandle, 0x100, [IntPtr] 13, [IntPtr] 1) }
    }
    Assert-That (Wait-For { (Test-Path $log) -and (Select-String -Path $log -Pattern 'NovaOS bereit' -Quiet) } 60) 'Nicht bereit nach 60 Sekunden'
    $script:ready = $true
    (Select-String -Path $log -Pattern 'bereit nach .*').Matches[0].Value
}
Test-Step 'Bild: Start' { Assert-That $script:ready 'NovaOS ist nicht gestartet'; Start-Sleep -Seconds 3; Save-Screen '1-start' }
Test-Step 'Bild: Startmenü' {
    Assert-That $script:ready 'NovaOS ist nicht gestartet'
    $null = Invoke-Program (Join-Path $target 'NovaOS.exe') -Seconds 20
    Start-Sleep -Seconds 2
    Save-Screen '2-startmenue'
}
Test-Step 'Selbstprüfung' {
    $code = Invoke-Program (Join-Path $target 'NovaOS.exe') '--check=quiet'
    Assert-That ($code -eq 0) "Code $code"
    Copy-Item (Join-Path $data 'logs\check.txt') $Results
}
Test-Step 'Ruhiger Betrieb' {
    Assert-That $script:ready 'NovaOS ist nicht gestartet'
    $before = $script:program.TotalProcessorTime
    Start-Sleep -Seconds 15
    $script:program.Refresh()
    Assert-That (-not $script:program.HasExited) 'NovaOS läuft nicht mehr'
    $load = ($script:program.TotalProcessorTime - $before).TotalSeconds / 15
    'Prozessor {0:P1} eines Kerns' -f $load
    '{0:N0} MB' -f ($script:program.WorkingSet64 / 1MB)
}
Test-Step 'Beenden' {
    Assert-That $script:ready 'NovaOS ist nicht gestartet'
    $null = Invoke-Program (Join-Path $target 'NovaOS.exe') '--exit' 20
    Assert-That ($script:program.WaitForExit(20000)) 'NovaOS läuft noch'
    Assert-That ($script:program.ExitCode -eq 0) "Code $($script:program.ExitCode)"
}
Test-Step 'Protokoll ohne Fehler' {
    Assert-That $script:ready 'NovaOS ist nicht gestartet'
    Copy-Item $log $Results
    $errors = @(Select-String -Path $log -Pattern ' FEHLER ')
    Assert-That ($errors.Count -eq 0) "$($errors.Count) Einträge, siehe novaos.log"
}

if (-not $ready -and $program -and -not $program.HasExited) { $program.Kill() }

Test-Step 'Reparieren' {
    $file = Join-Path $target 'DRITTANBIETER.md'
    Remove-Item $file
    $code = Invoke-Program $setup '--install', '--quiet'
    Assert-That ($code -eq 0) "Code $code"
    Assert-That (Test-Path $file) 'Gelöschte Datei wurde nicht ersetzt'
}

Test-Step 'Entfernen' {
    $code = Invoke-Program (Join-Path $target 'NovaOS-Setup.exe') '--uninstall', '--quiet', '--delete-data'
    Assert-That ($code -eq 0) "Code $code"
    Assert-That (Wait-For { -not (Test-Path $target) } 30) 'Programmordner ist noch da'
    Assert-That (Wait-For { -not (Test-Path $data) } 10) 'Datenordner ist noch da'
    Assert-That (-not (Test-Path $uninstall)) 'Eintrag unter Installierte Apps ist noch da'
    Assert-That (-not (Test-Path $link)) 'Verknüpfung ist noch da'
    $entries = Get-ItemProperty $run -ErrorAction SilentlyContinue
    Assert-That (-not ($entries -and $entries.PSObject.Properties['NovaOS'])) 'Autostart ist noch da'
}

$setupLog = Join-Path ([IO.Path]::GetTempPath()) 'NovaOS-Setup.log'
if (Test-Path $setupLog) { Copy-Item $setupLog $Results }
Write-Line $(if ($failed) { "$failed Schritte fehlgeschlagen" } else { 'Alle Schritte bestanden' })
exit $failed
