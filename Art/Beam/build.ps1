# Draws the lens textures, synthesises the sounds and builds the bundle into Assets/Bundles/tightbeamfx, which the csproj embeds.
#   pwsh -File Art/Beam/build.ps1
param([string]$Unity = 'C:\Program Files\Unity\Hub\Editor\2022.3.32f1\Editor\Unity.exe')
$here = $PSScriptRoot
New-Item -ItemType Directory -Force (Join-Path $here 'Output') | Out-Null
python (Join-Path $here 'lens.py')
if ($LASTEXITCODE) { exit 1 }
python (Join-Path $here 'sounds.py')
if ($LASTEXITCODE) { exit 1 }
$report = Join-Path $here 'Output\bundle.txt'
Remove-Item $report -ErrorAction Ignore
$log = Join-Path $here 'Output\unity.log'
$p = Start-Process $Unity -ArgumentList '-batchmode', '-quit', '-projectPath', "`"$here`"", '-executeMethod', 'BuildBeam.Build', '-logFile', "`"$log`"" -PassThru -Wait -WindowStyle Hidden
if (Test-Path $report) { Get-Content $report }
else { "no report, exit $($p.ExitCode)"; Select-String -Path $log -Pattern 'error CS|Shader error|Exception|error:' | Select-Object -Last 25 | ForEach-Object Line }
if ($p.ExitCode) { exit $p.ExitCode }
# Unity packs a shader that does not compile and reports success; the errors stand in the log alone.
$broken = @(Select-String -Path $log -Pattern 'Shader error' | ForEach-Object Line | Sort-Object -Unique)
if ($broken) { $broken; 'FAILED: a shader does not compile, the embedded bundle stays as it was'; exit 1 }
$target = Join-Path $here '..\..\Assets\Bundles'
New-Item -ItemType Directory -Force $target | Out-Null
Copy-Item (Join-Path $here 'Output\tightbeamfx') $target -Force
