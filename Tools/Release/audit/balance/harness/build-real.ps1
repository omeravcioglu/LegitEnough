# Builds the balance harness against the REAL Sim (Assets/LegitEnough/Scripts/Sim): copies it to
# ..\sim_<Variant>, adds the RepLog/HeatLog hooks to the copy (instrument.js), then runs build.ps1.
# Usage: build-real.ps1 [-Variant after]; then run.ps1 -Variant after -Seeds 101,...,808 -Styles all,mid,careful,lowkey
param([string]$Variant = "after", [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.85f1\Editor\Data", [string]$Temp = "")
$ErrorActionPreference = "Stop"
$B = Split-Path $PSScriptRoot -Parent
$root = Resolve-Path (Join-Path $B "..\..\..\..")
$sim = Join-Path $root "Assets\LegitEnough\Scripts\Sim"
$dst = Join-Path $B "sim_$Variant"
if (Test-Path $dst) { Remove-Item -Recurse -Force $dst }
New-Item -ItemType Directory -Force -Path $dst | Out-Null
Get-ChildItem -Recurse -Filter *.cs $sim | ForEach-Object {
    $rel = $_.FullName.Substring($sim.ToString().Length).TrimStart('\')
    $to = Join-Path $dst $rel
    New-Item -ItemType Directory -Force -Path (Split-Path $to -Parent) | Out-Null
    Copy-Item $_.FullName $to
}
& node (Join-Path $PSScriptRoot "instrument.js") (Join-Path $dst "Business\Standing.cs")
if ($LASTEXITCODE -ne 0) { exit 1 }
& (Join-Path $PSScriptRoot "build.ps1") -Variant $Variant -Unity $Unity -Temp $Temp
exit $LASTEXITCODE
