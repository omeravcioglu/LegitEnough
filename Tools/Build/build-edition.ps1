# Builds one edition of the player for one platform; build-full.ps1 and build-full-mac.ps1 call it.
# (build-demo.ps1 and build-demo-mac.ps1 stay as they were; this script can also build the demo, with the
# same checks and a raised build number, for the later demo 1.0 update.)
#   FULL (Steam app 5394180): the player scripts get the LE_FULL define, so GameRoot.DemoBuild is false in it.
#     Windows -> Builds/LegitEnough/Legit Enough.exe, macOS -> Builds/LegitEnoughMac/Legit Enough.app (unsigned).
#   DEMO (Steam app 5493490): as build-demo.ps1 -> Builds/LegitEnoughDemo, Builds/LegitEnoughDemoMac.
# Flow (like build-demo.ps1): raise the Standalone buildNumber in ProjectSettings/ProjectSettings.asset (CFBundleVersion
# on macOS; -BuildNumber sets it instead), copy the project to a throwaway folder, run a batch-mode Unity there with
# Assets/LegitEnough/Editor/BuildDemo.cs, then check the result with verify-edition.ps1: the game assembly's
# DemoBuild value, the edition.json marker next to the exe/.app, no steam_appid.txt.
# Your open Editor and the project's Assets are never touched (only the build number line in ProjectSettings).
# Keep -Work short (MAX_PATH): the default is %LOCALAPPDATA%\Temp\le_<edition><platform>.
# Usage:  powershell -ExecutionPolicy Bypass -File Tools/Build/build-edition.ps1 -Edition full|demo [-Platform windows|macos]
#           [-Work <folder>] [-Out <folder>] [-BuildNumber <n>] [-UnityExe <Unity.exe>] [-TimeoutMinutes 40]
# Exit: 0 built and verified, 1 build failed, 3 timed out, 4 refused before building, 5 built but the check failed.
param(
    [Parameter(Mandatory = $true)][ValidateSet("full", "demo")][string]$Edition,
    [ValidateSet("windows", "macos")][string]$Platform = "windows",
    [string]$Work = "",
    [string]$Out = "",
    [int]$BuildNumber = 0,
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.0.85f1\Editor\Unity.exe",
    [int]$TimeoutMinutes = 40
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$mac = $Platform -eq "macos"
$full = $Edition -eq "full"
function Refuse([string]$why) { Write-Host "REFUSED: $why" -ForegroundColor Red; exit 4 }

# --- The source must be able to make this edition (checked here so it fails in a second, not after the import).
$gameRoot = Join-Path $root "Assets\LegitEnough\Scripts\Game\Boot\GameRoot.cs"
$src = [IO.File]::ReadAllText($gameRoot)
if (-not $src.Contains("public static bool DemoBuild = true;")) { Refuse "GameRoot.DemoBuild's demo default ('= true') is missing in $gameRoot." }
if ($full -and -not ($src -match "(?m)^#if LE_FULL\s*\r?\n\s*public static bool DemoBuild = false;")) {
    Refuse "GameRoot.cs has no '#if LE_FULL ... DemoBuild = false;' block, so the LE_FULL define can't make the full game."
}

# --- Unity (macOS needs Mac Build Support; the Hub editor lacks it here, so the user-owned copy is used).
if ($mac) {
    $macModule = Join-Path (Split-Path $UnityExe) "Data\PlaybackEngines\MacStandaloneSupport"
    $portable = Join-Path $env:LOCALAPPDATA "UnityPortable\6000.0.85f1\Editor\Unity.exe"
    if (-not (Test-Path $macModule) -and (Test-Path (Join-Path (Split-Path $portable) "Data\PlaybackEngines\MacStandaloneSupport"))) {
        $UnityExe = $portable
        $macModule = Join-Path (Split-Path $UnityExe) "Data\PlaybackEngines\MacStandaloneSupport"
        Write-Host "Using the editor copy with Mac Build Support: $UnityExe"
    }
    if (-not (Test-Path $macModule)) { Refuse "Mac Build Support isn't installed for this Unity ($macModule missing)." }
}
if (-not (Test-Path $UnityExe)) { Refuse "No Unity at $UnityExe." }
$icon = Join-Path $root "Steam\store\client_icon.ico"
if (-not (Test-Path $icon)) { Refuse "App icon missing: $icon" }

# --- Where it goes. Nothing is emptied or written until every check has passed.
$folderName = $(if ($full) { "LegitEnough" } else { "LegitEnoughDemo" }) + $(if ($mac) { "Mac" } else { "" })
if ($Out -eq "") { $Out = Join-Path $root ("Builds\" + $folderName) }
$Out = [IO.Path]::GetFullPath($Out)
$leaf = Split-Path $Out -Leaf
if ($full -and $leaf -match "Demo") { Refuse "the full game never goes into a folder named like a demo one ($Out)." }
if (-not $full -and ($leaf -eq "LegitEnough" -or $leaf -eq "LegitEnoughMac")) { Refuse "the demo never goes into the full game's folder ($Out)." }
$marker = Join-Path $Out "edition.json"
if (Test-Path $marker) {
    $was = ([IO.File]::ReadAllText($marker) | ConvertFrom-Json).edition
    if ($was -and $was -ne $Edition) { Refuse "$marker says that folder holds the $was edition." }
}
$player = Join-Path $Out $(if ($mac) { "Legit Enough.app" } else { "Legit Enough.exe" })
$otherPlayer = Join-Path $Out $(if ($mac) { "Legit Enough.exe" } else { "Legit Enough.app" })
if (Test-Path $otherPlayer) { Refuse "$Out holds the other platform's player ($otherPlayer)." }
if ($Work -eq "") { $Work = Join-Path $env:LOCALAPPDATA ("Temp\le_" + $Edition + $(if ($mac) { "mac" } else { "win" })) }

# --- The build number: ProjectSettings' Standalone buildNumber, one higher per build (or -BuildNumber).
$settingsPath = Join-Path $root "ProjectSettings\ProjectSettings.asset"
$settings = [IO.File]::ReadAllText($settingsPath)
$rx = [regex]"(?m)^(  buildNumber:\r?\n(?:    \w+: \d+\r?\n)*?    Standalone: )(\d+)"
$m = $rx.Match($settings)
if (-not $m.Success) { Refuse "no 'buildNumber: Standalone:' entry in $settingsPath." }
$previous = [int]$m.Groups[2].Value
$number = if ($BuildNumber -gt 0) { $BuildNumber } else { $previous + 1 }
if ($number -ne $previous) {
    $settings = $settings.Substring(0, $m.Groups[2].Index) + $number + $settings.Substring($m.Groups[2].Index + $m.Groups[2].Length)
    [IO.File]::WriteAllText($settingsPath, $settings, (New-Object System.Text.UTF8Encoding($false)))
}
$version = ([regex]::Match($settings, "(?m)^  bundleVersion: (.+)$")).Groups[1].Value.Trim()
$label = "{0} {1} {2} build {3}" -f $(if ($full) { "Legit Enough (FULL, app 5394180)" } else { "Legit Enough Demo (app 5493490)" }), $Platform, $version, $number
Write-Host "Building $label -> $player"

# --- The throwaway copy keeps its Library between runs (same -Work folder), so only the first build imports everything.
$ci = Join-Path $Work "project"
New-Item -ItemType Directory -Force -Path $ci, $Out | Out-Null
foreach ($dir in @("Assets", "Packages", "ProjectSettings")) {
    robocopy (Join-Path $root $dir) (Join-Path $ci $dir) /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { Write-Host "Copying $dir into $ci failed (robocopy $LASTEXITCODE)." -ForegroundColor Red; exit 1 }
}

# A clean output folder: only one that holds an earlier build of this edition is emptied (checked above),
# so a mistyped -Out never wipes anything else.
if (Test-Path $player) { Get-ChildItem $Out -Force | Remove-Item -Recurse -Force }

$log = Join-Path $Work "build.log"
$unityArgs = @("-batchmode", "-projectPath", "`"$ci`"", "-buildTarget", $(if ($mac) { "OSXUniversal" } else { "Win64" }),
    "-executeMethod", "LegitEnough.EditorTools.BuildDemo.Run", "-logFile", "`"$log`"")
# These env vars are what BuildDemo.Run reads. They're put back afterwards, so nothing lingers in this
# PowerShell session for a later build-demo.ps1 run.
$envNames = @("LE_BUILD_EDITION", "LE_BUILD_TARGET", "LE_BUILD_OUT", "LE_BUILD_ICON")
$saved = @{}
foreach ($n in $envNames) { $saved[$n] = [Environment]::GetEnvironmentVariable($n, "Process") }
$started = Get-Date
try {
    $env:LE_BUILD_EDITION = $Edition
    $env:LE_BUILD_TARGET = $(if ($mac) { "mac" } else { "windows" })
    $env:LE_BUILD_OUT = $player
    $env:LE_BUILD_ICON = $icon
    $proc = Start-Process -FilePath $UnityExe -ArgumentList $unityArgs -PassThru
    if (-not $proc.WaitForExit($TimeoutMinutes * 60 * 1000)) {
        Stop-Process -Id $proc.Id -Force
        Write-Host "TIMED OUT (log: $log)" -ForegroundColor Red
        exit 3
    }
}
finally {
    foreach ($n in $envNames) { [Environment]::SetEnvironmentVariable($n, $saved[$n], "Process") }
}
$summary = Select-String -Path $log -Pattern "LEGIT ENOUGH BUILD:" | Select-Object -Last 1
if ($summary) { Write-Host $summary.Line }
$minutes = ((Get-Date) - $started).TotalMinutes
$binary = if ($mac) { Join-Path $player "Contents\MacOS\Legit Enough" } else { $player }
if ($proc.ExitCode -ne 0 -or -not (Test-Path $binary)) {
    Write-Host ("BUILD FAILED (exit {0}, {1:0.0} min, log: {2})" -f $proc.ExitCode, $minutes, $log) -ForegroundColor Red
    exit 1
}

# --- Is it what it says it is?
& (Join-Path $PSScriptRoot "verify-edition.ps1") -Path $Out -Expect $Edition -UnityExe $UnityExe
if ($LASTEXITCODE -ne 0) { Write-Host "BUILT, BUT THE EDITION CHECK FAILED: don't upload $Out." -ForegroundColor Red; exit 5 }

$kind = ""
if ($mac) {
    # A Universal binary starts with the fat-file magic CA FE BA BE.
    $head = [System.IO.File]::ReadAllBytes($binary)[0..3] | ForEach-Object { $_.ToString("X2") }
    $kind = if (($head -join "") -eq "CAFEBABE") { ", Universal (Apple silicon + Intel)" } else { ", single architecture (magic " + ($head -join "") + ")" }
}
$bytes = (Get-ChildItem $Out -Recurse -File | Measure-Object -Property Length -Sum).Sum
Write-Host ("Built {0}: {1} ({2:0.0} MB{3}, {4:0.0} min)" -f $label, $Out, ($bytes / 1MB), $kind, $minutes) -ForegroundColor Green
if ($mac) {
    Write-Host "Unsigned: notarize it on the Mac (Tools/Build/mac/notarize-mac.sh), then bring it back with"
    Write-Host ("  Tools/Build/mac/import-notarized.ps1 -Edition {0} -Zip <{1}-notarized.zip>" -f $Edition, $folderName)
}
exit 0
