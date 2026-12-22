#Requires -Version 5.1
param(
    [ValidateSet('Debug', 'Release')] [string] $Configuration = 'Release',
    [switch] $SkipTests,
    [switch] $Package
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$onWindows = $env:OS -eq 'Windows_NT'

function Invoke-Step([string] $Name, [scriptblock] $Action) {
    Write-Host "== $Name" -ForegroundColor Magenta
    & $Action
    if ($LASTEXITCODE -ne 0) { throw "$Name fehlgeschlagen (Code $LASTEXITCODE)" }
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Das .NET SDK 10 fehlt. Installation: winget install Microsoft.DotNet.SDK.10'
}

Push-Location $root
try {
    Invoke-Step "Bauen ($Configuration)" { dotnet build NovaOS.sln -c $Configuration --nologo }

    if (-not $SkipTests) {
        Invoke-Step 'Unit-Tests' { dotnet run --project tests/UnitTests -c $Configuration --no-build }
        if ($onWindows) {
            $env:NOVAOS_EXE = Join-Path $root "src/NovaOS.Desktop/bin/$Configuration/net10.0-windows10.0.26100.0/NovaOS.exe"
            Invoke-Step 'Integrationstests' { dotnet run --project tests/IntegrationTests -c $Configuration --no-build }
        }
        else {
            Write-Warning 'Integrationstests brauchen Windows und wurden nicht ausgeführt.'
        }
    }

    if ($Package) {
        [xml] $props = Get-Content (Join-Path $root 'Directory.Build.props')
        $version = @($props.Project.PropertyGroup.VersionPrefix, $props.Project.PropertyGroup.VersionSuffix | Where-Object { $_ }) -join '-'
        $name = "NovaOS-$version-win-x64"
        $folder = Join-Path $artifacts $name
        if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
        Invoke-Step 'Setup veröffentlichen' { dotnet publish src/NovaOS.Installer -c Release -r win-x64 --self-contained -p:DebugType=none -o $folder --nologo }
        Invoke-Step 'Veröffentlichen' { dotnet publish src/NovaOS.Desktop -c Release -r win-x64 --self-contained -p:DebugType=none -o $folder --nologo }
        Copy-Item (Join-Path $root 'docs/INSTALLATION.md') (Join-Path $folder 'LIESMICH.md')
        Copy-Item (Join-Path $root 'docs/DRITTANBIETER.md') (Join-Path $folder 'DRITTANBIETER.md')
        Copy-Item (Join-Path $root 'LICENSE') (Join-Path $folder 'LICENSE.txt')
        $files = Get-ChildItem $folder -Recurse -File | ForEach-Object {
            [ordered] @{
                path = $_.FullName.Substring($folder.Length + 1).Replace('\', '/')
                size = $_.Length
                hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            }
        }
        $list = [ordered] @{ version = $version; files = @($files) } | ConvertTo-Json -Depth 4
        [IO.File]::WriteAllText((Join-Path $folder 'NovaOS.files.json'), $list)
        $zip = "$folder.zip"
        if (Test-Path $zip) { Remove-Item $zip }
        Compress-Archive -Path $folder -DestinationPath $zip
        $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
        Set-Content -Path "$zip.sha256" -Value "$hash  $name.zip" -Encoding ascii
        Write-Host "Fertig: $zip" -ForegroundColor Green
    }
}
finally {
    Pop-Location
}
