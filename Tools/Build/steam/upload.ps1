# Uploads one edition of Legit Enough to Steam as a new build with both depots:
#   -Edition full   Legit Enough (5394180)       5394181 Windows <- Builds/LegitEnough      5394182 macOS <- Builds/LegitEnoughMac
#   -Edition demo   Legit Enough Demo (5493490)  5493491 Windows <- Builds/LegitEnoughDemo  5493492 macOS <- Builds/LegitEnoughDemoMac
# Both editions build an identical "Legit Enough.exe" and "Legit Enough.app", so every build folder must carry the
# edition.json the build scripts write next to the .exe or the .app (never inside the .app):
#   {"edition", "appId", "platform", "version", "buildNumber", "unity", "builtAt"}
# The upload refuses a folder without one, or with one for another edition, app or platform, so a full build can't
# land on the free demo app. Tools/Build/verify-edition.ps1 then reads each build's game assembly to confirm the
# edition behind the marker. edition.json and steam_appid.txt never go into a depot.
# You run this yourself: SteamCMD asks for your Steam password and Steam Guard code in this window.
# Nothing goes live: the build lands in Steamworks > SteamPipe > Builds, where you set it live on a branch.
#
# By default it uploads from a Linux container (Docker Desktop must be running). Windows can't store the
# "executable" permission, so a Mac app uploaded with the Windows SteamCMD can't launch on players' Macs;
# the container copies the builds into Linux, sets the permissions and uploads with Linux SteamCMD
# (Tools/Build/steam/docker). The image is rebuilt whenever its Dockerfile or upload.sh changes. The login is
# remembered in a Docker volume (legitenough-steamcmd), so Steam Guard asks only the first time.
# Without Docker, the Mac kit (Tools/Build/mac/make_mac_kit.py, then run-on-mac.sh on a Mac) uploads both depots.
#
# Usage:  powershell -ExecutionPolicy Bypass -File Tools/Build/steam/upload.ps1 -Edition full|demo -User <steam login> [options]
#   -Check        check the markers, build the image, copy and set permissions, list the Mac binaries; upload nothing (no login).
#   -Preview      SteamCMD logs in and scans, but uploads nothing.
#   -WindowsOnly  only the Windows depot.
#   -Native       Windows SteamCMD instead of Docker (-SteamCmd <path>); Windows depot only, because a Mac
#                 depot uploaded from Windows wouldn't launch.
#   -AllowUnsigned  upload the Mac app even though it isn't notarized (only for testing on a private branch;
#                 Steam requires notarized Mac apps, see Tools/Build/mac/notarize-mac.sh).
#   -Builds <dir> the folder holding the build folders (default: the project's Builds).
param(
    [Parameter(Mandatory = $true)][ValidateSet("full", "demo")][string]$Edition,
    [Parameter(Mandatory = $true)][string]$User,
    [switch]$Check,
    [switch]$Preview,
    [switch]$WindowsOnly,
    [switch]$Native,
    [switch]$AllowUnsigned,
    [string]$SteamCmd = "C:\steamcmd\steamcmd.exe",
    [string]$Builds = ""
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
if (-not $Builds) { $Builds = Join-Path $root "Builds" }
$Builds = (Resolve-Path $Builds).Path.TrimEnd("\")

$editions = @{
    full = @{ Name = "Legit Enough"; App = 5394180; WinDepot = 5394181; MacDepot = 5394182; Win = "LegitEnough"; Mac = "LegitEnoughMac" }
    demo = @{ Name = "Legit Enough Demo"; App = 5493490; WinDepot = 5493491; MacDepot = 5493492; Win = "LegitEnoughDemo"; Mac = "LegitEnoughDemoMac" }
}
$E = $editions[$Edition]
$exe = Join-Path $Builds "$($E.Win)\Legit Enough.exe"
$app = Join-Path $Builds "$($E.Mac)\Legit Enough.app"
$withMac = -not ($WindowsOnly -or $Native)

function Fail([string]$message) { Write-Host $message -ForegroundColor Red; exit 4 }

if (-not (Test-Path $exe)) { Fail "No Windows build at $exe. Build the $Edition edition first (Tools/Build)." }
if ($withMac -and -not (Test-Path (Join-Path $app "Contents\MacOS\Legit Enough"))) {
    Fail "No Mac build at $app. Build the $Edition edition for Mac first, or pass -WindowsOnly."
}

# Read-Edition <build folder> <platform>: the folder's edition.json, refused unless it names this edition, app and platform.
function Read-Edition([string]$folder, [string]$platform) {
    $file = Join-Path $Builds "$folder\edition.json"
    if (-not (Test-Path $file)) { Fail "No edition.json in Builds\$folder, so nothing proves which edition it is. Rebuild it with the current build scripts, which write one." }
    try { $m = Get-Content $file -Raw | ConvertFrom-Json } catch { Fail "Builds\$folder\edition.json isn't valid JSON." }
    if ($m.edition -ne $Edition -or "$($m.appId)" -ne "$($E.App)" -or $m.platform -ne $platform) {
        Fail ("Builds\$folder\edition.json says edition '$($m.edition)', app $($m.appId), platform '$($m.platform)', " +
              "but this upload is edition '$Edition' (app $($E.App)), platform '$platform'. Nothing was uploaded.")
    }
    $m
}
$winMark = Read-Edition $E.Win "windows"
$macMark = $null
if ($withMac) {
    $macMark = Read-Edition $E.Mac "macos"
    if ("$($macMark.version)" -ne "$($winMark.version)") {
        Fail "Windows is version $($winMark.version) but macOS is version $($macMark.version). Build both from the same version, or pass -WindowsOnly."
    }
}
# verify-edition.ps1 (from the build pipeline) reads the built game assembly itself, so a hand-edited marker can't pass.
$verify = Join-Path $root "Tools\Build\verify-edition.ps1"
if (-not (Test-Path $verify)) { Fail "Tools\Build\verify-edition.ps1 is missing, so the builds can't be verified. Nothing was uploaded." }
foreach ($folder in @($E.Win) + $(if ($withMac) { @($E.Mac) } else { @() })) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File $verify -Path (Join-Path $Builds $folder) -Expect $Edition
    if ($LASTEXITCODE -ne 0) { Fail "verify-edition.ps1 refused Builds\$folder (exit $LASTEXITCODE). Nothing was uploaded." }
}

# Steam requires new macOS apps to be notarized (partner.steamgames.com/doc/store/application/platforms).
# A notarized app has the Developer ID seal (_CodeSignature) and the stapled ticket (Contents/CodeResources):
# notarize-mac.sh makes one on a Mac and Tools/Build/mac/import-notarized.ps1 brings it back here.
if ($withMac -and -not ($Check -or $Preview -or $AllowUnsigned)) {
    $notarized = (Test-Path (Join-Path $app "Contents\_CodeSignature\CodeResources")) -and (Test-Path (Join-Path $app "Contents\CodeResources"))
    if (-not $notarized) {
        Write-Host "The Mac app isn't notarized (no stapled ticket in $app), and Steam requires notarized Mac apps." -ForegroundColor Red
        Fail "Notarize it first (Steam/store/DEMO_RELEASE.md, 'Signing and notarizing'), or pass -WindowsOnly."
    }
}

# The build description shows in Steamworks > SteamPipe > Builds.
$builtFrom = "Windows build $($winMark.buildNumber)" + $(if ($withMac) { " + macOS build $($macMark.buildNumber)" } else { "" })
$desc = "$($E.Name) $($winMark.version) ($builtFrom)"

function Depot([string]$id, [string]$folder, [bool]$mac) {
    if ($mac) {
        # Only the app goes into the Mac depot: notarize-mac.sh leaves its zip next to it, and edition.json stays out.
        return @"
		"$id"
		{
			"FileMapping"
			{
				"LocalPath" "$folder/Legit Enough.app/*"
				"DepotPath" "Legit Enough.app"
				"recursive" "1"
			}
			"FileExclusion" "*.DS_Store"
		}
"@
    }
    @"
		"$id"
		{
			"FileMapping"
			{
				"LocalPath" "$folder/*"
				"DepotPath" "."
				"recursive" "1"
			}
			"FileExclusion" "*.pdb"
			"FileExclusion" "*_BurstDebugInformation_DoNotShip*"
			"FileExclusion" "*_BackUpThisFolder_ButDontShipItWithYourGame*"
			"FileExclusion" "*edition.json"
			"FileExclusion" "*steam_appid.txt"
		}
"@
}

function BuildScript([string]$contentRoot, [string]$output) {
    $depots = (Depot "$($E.WinDepot)" $E.Win $false)
    if ($withMac) { $depots += "`n" + (Depot "$($E.MacDepot)" $E.Mac $true) }
    @"
"AppBuild"
{
	"AppID" "$($E.App)"
	"Desc" "$desc"
	"ContentRoot" "$contentRoot"
	"BuildOutput" "$output"
	"SetLive" ""
	"Preview" "$(if ($Preview) { '1' } else { '0' })"
	"Depots"
	{
$depots
	}
}
"@
}

if ($Native) {
    $vdf = BuildScript ($Builds + "\") (Join-Path $Builds "SteamPipeOutput\")
    if ($Check) { $vdf; Write-Host "Check finished: nothing was uploaded." -ForegroundColor Green; exit 0 }
    if (-not (Test-Path $SteamCmd)) {
        Fail "SteamCMD not found at $SteamCmd. Get it from https://developer.valvesoftware.com/wiki/SteamCMD#Windows"
    }
    $script = Join-Path $PSScriptRoot "app_build_$($E.App).generated.vdf"
    Set-Content -Path $script -Value $vdf -Encoding ASCII
    Write-Host "Uploading (Windows SteamCMD): $desc" -ForegroundColor Cyan
    & $SteamCmd +login $User +run_app_build "$script" +quit
    $code = $LASTEXITCODE
    Remove-Item $script -ErrorAction SilentlyContinue
} else {
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        Fail "Docker isn't installed. Install Docker Desktop, upload from a Mac with the Mac kit (Tools/Build/mac), or pass -Native for a Windows-only upload."
    }
    # Docker writes progress to stderr, which Windows PowerShell would turn into terminating errors under "Stop".
    $ErrorActionPreference = "Continue"
    docker info *> $null
    if ($LASTEXITCODE -ne 0) { Fail "Docker isn't running. Start Docker Desktop and run this again (or pass -Native for a Windows-only upload)." }
    $image = "legitenough-steamcmd"
    $dockerDir = Join-Path $PSScriptRoot "docker"
    # The image carries a hash of its Dockerfile and upload.sh as a label, so a changed upload.sh rebuilds it.
    $hash = ((Get-FileHash (Join-Path $dockerDir "Dockerfile")).Hash + (Get-FileHash (Join-Path $dockerDir "upload.sh")).Hash).ToLower()
    $have = $null
    $labels = docker image inspect --format "{{json .Config.Labels}}" $image 2>$null
    if ($LASTEXITCODE -eq 0 -and $labels -and "$labels" -ne "null") { $have = ("$labels" | ConvertFrom-Json)."legitenough.hash" }
    if ($have -ne $hash) {
        Write-Host "Building the $image image (first run, or its Dockerfile or upload.sh changed)..." -ForegroundColor Cyan
        docker build --label "legitenough.hash=$hash" -t $image $dockerDir
        if ($LASTEXITCODE -ne 0) { Write-Host "Image build failed." -ForegroundColor Red; exit 1 }
    }
    $scripts = Join-Path $env:TEMP "legitenough-steampipe"
    New-Item -ItemType Directory -Force -Path $scripts | Out-Null
    $vdf = (BuildScript "/work/Builds/" "/work/output/") -replace "`r`n", "`n"
    [System.IO.File]::WriteAllText((Join-Path $scripts "app_build.vdf"), $vdf, (New-Object System.Text.UTF8Encoding($false)))
    $mode = if ($Check) { "check" } else { "upload" }
    Write-Host $(if ($Check) { "Checking (no upload): $desc" } else { "Uploading (Linux SteamCMD in Docker): $desc" }) -ForegroundColor Cyan
    $tty = if ($Check) { @() } else { @("-it") }
    $macFolder = if ($withMac) { $E.Mac } else { "" }
    docker run --rm @tty -e "LE_EDITION=$Edition" -e "LE_APP=$($E.App)" -e "LE_WIN=$($E.Win)" -e "LE_MAC=$macFolder" `
        -v "${Builds}:/builds:ro" -v "${scripts}:/scripts:ro" -v "legitenough-steamcmd:/root/Steam" $image $User app_build.vdf $mode
    $code = $LASTEXITCODE
}

if ($code -ne 0) { Write-Host "Upload failed (exit $code)." -ForegroundColor Red; exit $code }
if ($Check) { Write-Host "Check finished: nothing was uploaded." -ForegroundColor Green; exit 0 }
if ($Preview) { Write-Host "Preview finished: nothing was uploaded." -ForegroundColor Green; exit 0 }
$branch = if ($Edition -eq "full") { "on your password-protected beta branch ('default' only at release)" } else { "on 'default'" }
Write-Host "Uploaded. Next: Steamworks > $($E.Name) > SteamPipe > Builds, set this build live $branch." -ForegroundColor Green
if ($withMac) {
    Write-Host "Then tick 'App Bundles Are Notarized' (Application > General > Supported Operating Systems) and, in" -ForegroundColor Green
    Write-Host "Steamworks Settings > Publish, publish the macOS settings (depot, launch option, supported OS)." -ForegroundColor Green
}
