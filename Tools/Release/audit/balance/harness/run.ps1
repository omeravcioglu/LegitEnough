# Runs seeds x styles campaigns for one variant in parallel processes.
param([string]$Variant = "base", [int]$Days = 90, [string]$Seeds = "101,202,303,404", [string]$Styles = "all,careful",
      [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.85f1\Editor\Data", [string]$Temp = "")
$B = Split-Path $PSScriptRoot -Parent
if (-not $Temp) { $Temp = Join-Path $B "tmp" }
$env:TEMP = $Temp; $env:TMP = $env:TEMP
$dotnet = Join-Path $Unity "NetCoreRuntime\dotnet.exe"
$dll = Join-Path $B "bin\$Variant\Campaign.dll"
$outDir = Join-Path $B "out\$Variant"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
Get-ChildItem $outDir -Filter *.txt -ErrorAction SilentlyContinue | Remove-Item
$procs = @()
foreach ($seed in $Seeds.Split(',')) {
  foreach ($style in $Styles.Split(',')) {
    $procs += Start-Process -FilePath $dotnet -ArgumentList @("`"$dll`"", $seed, $Days, $style, "`"$outDir`"", $Variant) -NoNewWindow -PassThru `
      -RedirectStandardOutput (Join-Path $outDir "stdout_${style}_$seed.out") -RedirectStandardError (Join-Path $outDir "stderr_${style}_$seed.out")
  }
}
$procs | Wait-Process
foreach ($p in $procs) { if ($p.ExitCode -ne 0) { Write-Host "exit $($p.ExitCode)" } }
Get-ChildItem $outDir -Filter "stdout_*.out" | ForEach-Object { Get-Content $_.FullName }
Get-ChildItem $outDir -Filter "stderr_*.out" | ForEach-Object { $t = Get-Content $_.FullName; if ($t) { Write-Host "STDERR $($_.Name): $t" } }
