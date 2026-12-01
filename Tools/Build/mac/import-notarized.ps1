# Brings the notarized Mac app (made on a Mac by notarize-mac.sh) back into the edition's build folder,
# so the upload uses the notarized one. The unsigned build is kept next to it (<folder>-unsigned).
#   -Edition full -> Builds/LegitEnoughMac      (Legit Enough, app 5394180; zip LegitEnoughMac-notarized.zip)
#   -Edition demo -> Builds/LegitEnoughDemoMac  (Legit Enough Demo, app 5493490; zip LegitEnoughDemoMac-notarized.zip)
# Without -Edition, the zip's name decides (one of the two above). Both editions' apps are called "Legit Enough.app",
# so the app is also checked against the folder's edition.json marker with verify-edition.ps1 (the edition its game
# assembly was built as, version, build number, bundle id); a mismatch is refused.
# Usage:  powershell -ExecutionPolicy Bypass -File Tools/Build/mac/import-notarized.ps1 [-Edition full|demo] -Zip <...-notarized.zip>
param(
    [Parameter(Mandatory = $true)][string]$Zip,
    [ValidateSet("", "full", "demo")][string]$Edition = "",
    [string]$Dest = ""
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$verify = Join-Path $PSScriptRoot "..\verify-edition.ps1"
if (-not (Test-Path $Zip)) { Write-Host "No such file: $Zip" -ForegroundColor Red; exit 2 }
if ($Edition -eq "") {
    switch -regex (Split-Path $Zip -Leaf) {
        "^LegitEnoughMac-notarized" { $Edition = "full"; break }
        "^LegitEnoughDemoMac-notarized" { $Edition = "demo"; break }
        default { Write-Host "Say which edition this is: -Edition full or -Edition demo." -ForegroundColor Red; exit 2 }
    }
}
$folder = if ($Edition -eq "full") { "LegitEnoughMac" } else { "LegitEnoughDemoMac" }
if ($Dest -eq "") { $Dest = Join-Path $root ("Builds\" + $folder) }
$marker = Join-Path $Dest "edition.json"
if (-not (Test-Path $marker)) {
    Write-Host "No edition.json in $Dest, so there's nothing to check the notarized app against." -ForegroundColor Red
    Write-Host ("Build the {0} Mac app first ({1}), notarize that one, then import it." -f $Edition,
        $(if ($Edition -eq "full") { "Tools/Build/build-full-mac.ps1" } else { "Tools/Build/build-demo-mac.ps1" })) -ForegroundColor Red
    exit 4
}
$markerEdition = ([IO.File]::ReadAllText($marker) | ConvertFrom-Json).edition
if ($markerEdition -ne $Edition) { Write-Host "$marker says $Dest holds the $markerEdition edition, not $Edition." -ForegroundColor Red; exit 4 }
Write-Host "Importing the $Edition edition into $Dest"

$tmp = Join-Path $env:TEMP ("le-notarized-" + [guid]::NewGuid().ToString("N"))
Expand-Archive -Path $Zip -DestinationPath $tmp
try {
    $app = Join-Path $tmp "Legit Enough.app"
    if (-not (Test-Path $app)) { Write-Host "The zip has no 'Legit Enough.app' at its top level." -ForegroundColor Red; exit 3 }

    # A zip made without ditto's --norsrc --noextattr carries extended attributes as "._name" AppleDouble
    # files (or a __MACOSX folder). Unpacked here they'd be extra files inside the sealed bundle, so drop them.
    $stray = @(Get-ChildItem $app -Recurse -Force -Filter "._*")
    if ($stray.Count -gt 0) {
        $stray | Remove-Item -Force
        Write-Host "Removed $($stray.Count) AppleDouble '._*' file(s) from the bundle."
    }

    # A Developer ID signature seals the bundle in _CodeSignature; stapling adds the ticket as Contents/CodeResources.
    $problems = @()
    if (-not (Test-Path (Join-Path $app "Contents\MacOS\Legit Enough"))) { $problems += "no executable in Contents/MacOS" }
    if (-not (Test-Path (Join-Path $app "Contents\_CodeSignature\CodeResources"))) { $problems += "not signed (no _CodeSignature)" }
    if (-not (Test-Path (Join-Path $app "Contents\CodeResources"))) { $problems += "no stapled notarization ticket (Contents/CodeResources)" }
    $plist = Get-Content (Join-Path $app "Contents\Info.plist") -Raw
    $appVersion = [regex]::Match($plist, "<key>CFBundleShortVersionString</key>\s*<string>([^<]+)</string>").Groups[1].Value
    $projVersion = (Select-String -Path (Join-Path $root "ProjectSettings\ProjectSettings.asset") -Pattern "^\s*bundleVersion: (.+)").Matches[0].Groups[1].Value.Trim()
    if ($appVersion -ne $projVersion) { $problems += "app version $appVersion, project version $projVersion" }
    if ($problems.Count -gt 0) {
        Write-Host ("Not imported: " + ($problems -join "; ")) -ForegroundColor Red
        exit 4
    }

    # Is this the edition (and the very build) the folder's marker describes? Checked with the marker beside the
    # unpacked app, before anything in $Dest moves.
    Copy-Item $marker (Join-Path $tmp "edition.json")
    & $verify -Path $tmp -Expect $Edition
    if ($LASTEXITCODE -ne 0) { Write-Host "Not imported: the notarized app doesn't match $marker (see above)." -ForegroundColor Red; exit 4 }
    Remove-Item (Join-Path $tmp "edition.json")

    $current = Join-Path $Dest "Legit Enough.app"
    if (Test-Path $current) {
        $backup = $Dest + "-unsigned"
        if (Test-Path $backup) { Remove-Item $backup -Recurse -Force }
        New-Item -ItemType Directory -Force -Path $backup | Out-Null
        Move-Item $current $backup
        Copy-Item $marker $backup
        Write-Host "Kept the unsigned build in $backup"
    }
    New-Item -ItemType Directory -Force -Path $Dest | Out-Null
    Move-Item $app $Dest
    & $verify -Path $Dest -Expect $Edition | Out-Null
    Write-Host "Imported the notarized Legit Enough.app ($Edition, $appVersion) into $Dest" -ForegroundColor Green
    if ($Edition -eq "full") {
        Write-Host "Next: upload Builds/LegitEnough + Builds/LegitEnoughMac to app 5394180 with the full-game upload script in"
        Write-Host "Tools/Build/steam (it checks edition.json), to a password-protected beta branch first. After the first notarized"
        Write-Host "upload, tick 'App Bundles Are Notarized' and macOS (Steamworks > Application > General > Supported Operating Systems)."
    }
    else {
        Write-Host "Next: upload both platforms with Tools/Build/steam/upload-demo.ps1, set the build live on 'default',"
        Write-Host "then tick 'App Bundles Are Notarized' (Steamworks > Application > General > Supported Operating Systems) and publish."
    }
}
finally {
    if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
}
