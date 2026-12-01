# Checks that a player build folder is the edition it says it is, before anything ships.
# Reads the built game assembly itself (LegitEnough.Game.dll, with the Unity editor's Cecil): the value
# GameRoot.DemoBuild starts with in that player (true = demo, false = full, set by the LE_FULL define at build
# time), and compares it with the folder's edition.json marker, the platform layout and (macOS) Info.plist.
# Also refuses a steam_appid.txt anywhere in the folder.
# Usage:  powershell -ExecutionPolicy Bypass -File Tools/Build/verify-edition.ps1 -Path Builds/LegitEnough [-Expect full|demo]
#   -Path    a platform output folder: the one holding "Legit Enough.exe" or "Legit Enough.app" and edition.json.
#   -Expect  fail unless the build is this edition.
# Exit: 0 = consistent (one "EDITION OK" line), 1 = mismatch or missing marker, 2 = not a build folder / no Cecil.
param(
    [Parameter(Mandatory = $true)][string]$Path,
    [ValidateSet("", "full", "demo")][string]$Expect = "",
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.0.85f1\Editor\Unity.exe"
)
$ErrorActionPreference = "Stop"
$AppIds = @{ "full" = 5394180; "demo" = 5493490 }
$BundleId = "com.mchunterstudio.legitenough"

if (-not (Test-Path $Path -PathType Container)) { Write-Host "Not a folder: $Path" -ForegroundColor Red; exit 2 }
$Path = (Resolve-Path $Path).Path
$exe = Join-Path $Path "Legit Enough.exe"
$app = Join-Path $Path "Legit Enough.app"
$problems = New-Object System.Collections.Generic.List[string]

if ((Test-Path $exe) -and (Test-Path $app)) { Write-Host "Both a Windows and a macOS player in $Path; one platform per folder." -ForegroundColor Red; exit 2 }
if (Test-Path $exe) { $platform = "windows"; $dll = Join-Path $Path "Legit Enough_Data\Managed\LegitEnough.Game.dll" }
elseif (Test-Path $app) { $platform = "macos"; $dll = Join-Path $app "Contents\Resources\Data\Managed\LegitEnough.Game.dll" }
else { Write-Host "No 'Legit Enough.exe' or 'Legit Enough.app' in $Path." -ForegroundColor Red; exit 2 }
if (-not (Test-Path $dll)) { Write-Host "No game assembly at $dll." -ForegroundColor Red; exit 2 }

# --- What the player really is: GameRoot's static constructor. Roslyn leaves out an initializer that sets the
# default value, so "DemoBuild = false" (full) has no store at all and "= true" (demo) is ldc.i4.1; stsfld DemoBuild.
$cecil = Join-Path (Split-Path $UnityExe) "Data\Managed\Unity.Cecil.dll"
if (-not (Test-Path $cecil)) { $cecil = Join-Path $env:LOCALAPPDATA "UnityPortable\6000.0.85f1\Editor\Data\Managed\Unity.Cecil.dll" }
if (-not (Test-Path $cecil)) { Write-Host "Unity.Cecil.dll not found (pass -UnityExe)." -ForegroundColor Red; exit 2 }
Add-Type -Path $cecil
$module = [Mono.Cecil.ModuleDefinition]::ReadModule($dll)
try {
    $type = $module.GetType("LegitEnough.Game.GameRoot")
    if ($null -eq $type -or -not ($type.Fields | Where-Object { $_.Name -eq "DemoBuild" -and $_.IsStatic })) {
        Write-Host "GameRoot.DemoBuild not found in $dll." -ForegroundColor Red; exit 2
    }
    $initial = $false
    $cctor = $type.Methods | Where-Object { $_.Name -eq ".cctor" } | Select-Object -First 1
    if ($cctor) {
        $ins = $cctor.Body.Instructions
        for ($i = 1; $i -lt $ins.Count; $i++) {
            $x = $ins[$i]
            if ($x.OpCode.Code -ne [Mono.Cecil.Cil.Code]::Stsfld -or $x.Operand.Name -ne "DemoBuild") { continue }
            switch ($ins[$i - 1].OpCode.Code.ToString()) {
                "Ldc_I4_1" { $initial = $true }
                "Ldc_I4_0" { $initial = $false }
                default { Write-Host ("GameRoot.DemoBuild is set from " + $ins[$i - 1].OpCode + ", not a constant; can't tell the edition.") -ForegroundColor Red; exit 2 }
            }
        }
    }
}
finally { $module.Dispose() }
$built = if ($initial) { "demo" } else { "full" }

# --- The marker.
$markerPath = Join-Path $Path "edition.json"
$marker = $null
if (-not (Test-Path $markerPath)) { $problems.Add("no edition.json in $Path") }
else {
    try { $marker = [IO.File]::ReadAllText($markerPath) | ConvertFrom-Json } catch { $problems.Add("edition.json isn't valid JSON") }
}
if ($marker) {
    if ($marker.edition -ne $built) { $problems.Add("edition.json says '$($marker.edition)', the game assembly is the $built edition") }
    if ($AppIds.ContainsKey([string]$marker.edition) -and [int64]$marker.appId -ne $AppIds[[string]$marker.edition]) {
        $problems.Add("edition.json pairs edition '$($marker.edition)' with app $($marker.appId)")
    }
    if ($marker.platform -ne $platform) { $problems.Add("edition.json says platform '$($marker.platform)', the folder holds a $platform player") }
    if (-not $marker.version) { $problems.Add("edition.json has no version") }
    if ($null -eq $marker.buildNumber -or -not ([string]$marker.buildNumber -match '^\d+$')) { $problems.Add("edition.json has no integer buildNumber") }
}
if ($Expect -ne "" -and $built -ne $Expect) { $problems.Add("expected the $Expect edition, this is the $built edition") }

# --- macOS: the bundle's own identity agrees with the marker.
if ($platform -eq "macos") {
    $plist = [IO.File]::ReadAllText((Join-Path $app "Contents\Info.plist"))
    function PlistValue([string]$key) { [regex]::Match($plist, "<key>$key</key>\s*<string>([^<]*)</string>").Groups[1].Value }
    $short = PlistValue "CFBundleShortVersionString"
    $bundleVersion = PlistValue "CFBundleVersion"
    $id = PlistValue "CFBundleIdentifier"
    if ($id -ne $BundleId) { $problems.Add("CFBundleIdentifier is '$id', not $BundleId") }
    if ($marker -and $short -ne [string]$marker.version) { $problems.Add("Info.plist version $short, edition.json $($marker.version)") }
    if ($marker -and $bundleVersion -ne [string]$marker.buildNumber) { $problems.Add("Info.plist CFBundleVersion $bundleVersion, edition.json buildNumber $($marker.buildNumber)") }
}

# --- Never shipped.
$appIdFiles = @(Get-ChildItem $Path -Recurse -Force -File -Filter "steam_appid.txt" -ErrorAction SilentlyContinue)
if ($appIdFiles.Count -gt 0) { $problems.Add("steam_appid.txt in the build: " + (($appIdFiles | ForEach-Object { $_.FullName }) -join ", ")) }

if ($problems.Count -gt 0) {
    Write-Host ("EDITION MISMATCH in ${Path}:") -ForegroundColor Red
    $problems | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}
Write-Host ("EDITION OK: {0} ({1}), {2}, version {3} build {4}, built {5} -> {6}" -f `
    $built, $marker.appId, $platform, $marker.version, $marker.buildNumber, $marker.builtAt, $Path) -ForegroundColor Green
exit 0
