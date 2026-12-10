# Builds Mods.BattletechUCU.MechCommander.BattleLog and installs it into UCU's Mods folder.
# Run: right-click > Run with PowerShell, or in a terminal:  .\build.ps1
# Other UCU folder:  .\build.ps1 -GameDir "E:\SteamLibrary\steamapps\common\BATTLETECH-UCU"
# Add -NoPause to skip the "Press Enter" prompt at the end.
param(
    [string]$GameDir = "D:\Games\Steam\steamapps\common\BATTLETECH-UCU",
    [switch]$NoPause
)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'Mods.BattletechUCU.MechCommander.BattleLog.csproj'

function Done([int]$code) {
    # Keep the window open so the result can be read when started by double-click / Run with PowerShell.
    if (-not $NoPause) { Read-Host "Press Enter to close" | Out-Null }
    exit $code
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Host 'The .NET SDK is not installed. Get it from https://dotnet.microsoft.com/download and run this again.' -ForegroundColor Red
    Done 1
}
if (-not (Test-Path (Join-Path $GameDir 'BattleTech_Data\Managed\Assembly-CSharp.dll'))) {
    Write-Host "No UCU install found at: $GameDir" -ForegroundColor Red
    Write-Host 'Run again with -GameDir "<your BATTLETECH-UCU folder>".'
    Done 1
}
if (Get-Process -Name BattleTech -ErrorAction SilentlyContinue) {
    Write-Host 'BATTLETECH is running. Close the game first, then run this again.' -ForegroundColor Red
    Done 1
}

Write-Host "Building $project"
Write-Host "Installing into $GameDir\Mods\Mods.BattletechUCU.MechCommander.BattleLog"
& dotnet build $project -t:Deploy -c Release "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Build failed. See the errors above.' -ForegroundColor Red
    Done $LASTEXITCODE
}

Write-Host "Mod zip: $PSScriptRoot\dist" -ForegroundColor Green
Write-Host 'Done. Start UCU with mods; the mod log is in' -ForegroundColor Green
Write-Host "  $GameDir\Mods\Mods.BattletechUCU.MechCommander.BattleLog\Mods.BattletechUCU.MechCommander.BattleLog.log"
Done 0
