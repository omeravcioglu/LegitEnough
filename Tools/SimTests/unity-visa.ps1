# Copies the project to a throwaway folder and runs a batch-mode Unity there: the FULL game's visa
# flow end to end (Tools/SimTests/UnityVisa/VisaSmoke.cs): the VISA LICENSE in the SHOP, a visa
# walk-in, the client sheet with their passport, the editor's visa form, PRINT STICKER, AFFIX, their
# passport with our sticker, hand over and get paid, the handbook's VISAS tab and a country's VISA
# page; then the settings card's new rows, FAST WAIT, and LARGER TEXT pictures at 1280x800. The
# import of the copy also compiles the Steam assembly (Steamworks.NET resolves from the manifest).
# No saves are written. Your open Editor and project are never touched.
# Usage:  powershell -ExecutionPolicy Bypass -File Tools/SimTests/unity-visa.ps1 -Out <short folder>
# Exit:   0 = all checks passed, 1 = errors (see <Out>/shots/errors.txt), 3 = Unity timed out.
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.0.85f1\Editor\Unity.exe",
    [int]$TimeoutMinutes = 30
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
Copy-Item (Join-Path $PSScriptRoot "UnityVisa\VisaSmoke.cs") $editorDir -Force
Remove-Item (Join-Path $shots "*") -Force -ErrorAction SilentlyContinue

$env:LE_VISA_OUT = $shots
$log = Join-Path $Out "unity.log"
$args = @("-batchmode", "-projectPath", "`"$ci`"", "-executeMethod", "LegitEnoughCI.VisaSmoke.Run", "-logFile", "`"$log`"")
$proc = Start-Process -FilePath $UnityExe -ArgumentList $args -PassThru
if (-not $proc.WaitForExit($TimeoutMinutes * 60 * 1000)) {
    Stop-Process -Id $proc.Id -Force
    Write-Host "TIMED OUT" -ForegroundColor Red
    exit 3
}
Get-Content (Join-Path $shots "log.txt") -ErrorAction SilentlyContinue | Where-Object { $_ -like "## *" }
# A compile error in the copy (the Steam assembly included) never reaches the script: show it.
Select-String -Path $log -Pattern "error CS\d+" -ErrorAction SilentlyContinue | Select-Object -First 20 | ForEach-Object { $_.Line }
Write-Host "Unity exit code: $($proc.ExitCode)"
exit $proc.ExitCode
