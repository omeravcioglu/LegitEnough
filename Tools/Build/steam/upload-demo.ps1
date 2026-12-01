# The demo's upload, kept for the commands in Steam/store/DEMO_RELEASE.md. It's the same as
#   upload.ps1 -Edition demo
# which explains what it does and its options (-Check, -Preview, -WindowsOnly, -Native, -AllowUnsigned).
param(
    [Parameter(Mandatory = $true)][string]$User,
    [switch]$Check,
    [switch]$Preview,
    [switch]$WindowsOnly,
    [switch]$Native,
    [switch]$AllowUnsigned,
    [string]$SteamCmd = "C:\steamcmd\steamcmd.exe"
)
& (Join-Path $PSScriptRoot "upload.ps1") -Edition demo @PSBoundParameters
exit $LASTEXITCODE
