#Requires -Version 5.1
param(
    [switch] $OwnData,
    [Parameter(ValueFromRemainingArguments)] [string[]] $Arguments
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

if (-not $OwnData) { $env:NOVAOS_DATA = Join-Path $root 'artifacts/dev-data' }
dotnet run --project (Join-Path $root 'src/NovaOS.Desktop') -c Debug -- $Arguments
exit $LASTEXITCODE
