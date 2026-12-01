# Copies the project to a throwaway folder and runs a batch-mode Unity there: the FULL game's
# save/load end to end (Tools/SimTests/UnitySave/SaveSmoke.cs): title without a save, NEW BUSINESS,
# the morning and night autosaves on disk under Application.persistentDataPath/Saves, CONTINUE
# resuming the exact campaign, the pause menu's SAVE & QUIT, the .bak fallback and a broken-save
# message. It writes to the real Saves folder but only to a slot of its own ("harness-<pid>"),
# deleted at the end; a player's slot1 is never touched. Your open Editor and project are never touched.
# Usage:  powershell -ExecutionPolicy Bypass -File Tools/SimTests/unity-save.ps1 -Out <short folder>
# Exit:   0 = all checks passed, 1 = errors (see <Out>/shots/errors.txt), 3 = Unity timed out.
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.0.85f1\Editor\Unity.exe",
    [int]$TimeoutMinutes = 20
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$ci = Join-Path $Out "project"
$shots = Join-Path $Out "shots"
New-Item -ItemType Directory -Force -Path $ci, $shots | Out-Null

foreach ($dir in @("Assets", "Packages", "ProjectSettings")) {
    robocopy (Join-Path $root $dir) (Join-Path $ci $dir) /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
}
$editorDir = Join-Path $ci "Assets\LegitEnoughCI\Editor"
New-Item -ItemType Directory -Force -Path $editorDir | Out-Null
Copy-Item (Join-Path $PSScriptRoot "UnitySave\SaveSmoke.cs") $editorDir -Force
Remove-Item (Join-Path $shots "*") -Force -ErrorAction SilentlyContinue

$env:LE_SAVE_OUT = $shots
$log = Join-Path $Out "unity.log"
$args = @("-batchmode", "-projectPath", "`"$ci`"", "-executeMethod", "LegitEnoughCI.SaveSmoke.Run", "-logFile", "`"$log`"")
$proc = Start-Process -FilePath $UnityExe -ArgumentList $args -PassThru
if (-not $proc.WaitForExit($TimeoutMinutes * 60 * 1000)) {
    Stop-Process -Id $proc.Id -Force
    Write-Host "TIMED OUT" -ForegroundColor Red
    exit 3
}
Get-Content (Join-Path $shots "log.txt") -ErrorAction SilentlyContinue | Where-Object { $_ -like "## *" }
Write-Host "Unity exit code: $($proc.ExitCode)"
exit $proc.ExitCode
