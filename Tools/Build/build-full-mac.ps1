# Builds the FULL game's macOS player (Universal: Apple silicon + Intel, Mono; unsigned): Legit Enough, Steam app 5394180.
# The player scripts get the LE_FULL define, so GameRoot.DemoBuild is false in that player only (the Editor,
# the demo build and the harnesses are unchanged). Output: Builds/LegitEnoughMac/Legit Enough.app, with edition.json next to it.
# It raises ProjectSettings' Standalone buildNumber by one (or sets -BuildNumber), builds on a throwaway copy of the
# project, then checks the result with verify-edition.ps1. All the work is in build-edition.ps1.
# Usage:  powershell -ExecutionPolicy Bypass -File Tools/Build/build-full-mac.ps1 [-Work <short folder>] [-Out <folder>] [-BuildNumber <n>]
param(
    [string]$Work = "",
    [string]$Out = "",
    [int]$BuildNumber = 0,
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.0.85f1\Editor\Unity.exe",
    [int]$TimeoutMinutes = 40
)
& (Join-Path $PSScriptRoot "build-edition.ps1") -Edition full -Platform macos -Work $Work -Out $Out -BuildNumber $BuildNumber -UnityExe $UnityExe -TimeoutMinutes $TimeoutMinutes
exit $LASTEXITCODE
