# Builds the balance harness against a scratch copy of the Sim (sim_<Variant>).
param([string]$Variant = "base", [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.85f1\Editor\Data", [string]$Temp = "")
$ErrorActionPreference = "Stop"
$B = Split-Path $PSScriptRoot -Parent
# -Temp: a private temp folder (parallel sessions); the default is the harness's own tmp folder.
if (-not $Temp) { $Temp = Join-Path $B "tmp" }
$env:TEMP = $Temp; $env:TMP = $env:TEMP
$out = Join-Path $B "bin\$Variant"
New-Item -ItemType Directory -Force -Path $out | Out-Null
$dotnet = Join-Path $Unity "NetCoreRuntime\dotnet.exe"
$csc = Join-Path $Unity "DotNetSdkRoslyn\csc.dll"
$netstandard = Join-Path $Unity "NetStandard\ref\2.1.0\netstandard.dll"
$sources = @()
$sources += Get-ChildItem -Recurse -Filter *.cs (Join-Path $B "sim_$Variant") | ForEach-Object { $_.FullName }
$sources += Get-ChildItem -Filter *.cs $PSScriptRoot | ForEach-Object { $_.FullName }
$rsp = Join-Path $out "build.rsp"
$lines = @("-nologo", "-nostdlib", "-langversion:9.0", "-nullable:disable", "-warn:0",
    "-target:exe", "-optimize+", "-out:`"$out\Campaign.dll`"", "-r:`"$netstandard`"")
$lines += $sources | ForEach-Object { "`"$_`"" }
Set-Content -Path $rsp -Value $lines -Encoding UTF8
& $dotnet $csc -noconfig "@$rsp"
if ($LASTEXITCODE -ne 0) { Write-Host "BUILD FAILED" -ForegroundColor Red; exit 1 }
$cfg = '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"6.0.21"},"rollForward":"LatestMajor"}}'
Set-Content -Path (Join-Path $out "Campaign.runtimeconfig.json") -Value $cfg -Encoding ASCII
Write-Host "built $out\Campaign.dll"
