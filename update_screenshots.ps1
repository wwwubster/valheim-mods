$ErrorActionPreference = "Stop"
$root = "C:\Users\Eric\ValheimMods"

if (Get-Process -Name "valheim" -ErrorAction SilentlyContinue) {
    Write-Error "Valheim is already running! Close Valheim first before updating screenshots."
    exit 1
}

dotnet build "$root\Packs\MapAndMarkers\MapAndMarkers.csproj" -c Release
dotnet build "$root\Packs\GameplayAndCombatQoL\GameplayAndCombatQoL.csproj" -c Release
dotnet build "$root\Packs\BaseAndCraftingQoL\BaseAndCraftingQoL.csproj" -c Release
dotnet build "$root\SleepTimeSkip\SleepTimeSkip.csproj" -c Release
dotnet build "$root\ModTestRunner\ModTestRunner.csproj" -c Release

$pluginsRoot = "C:\Users\Eric\AppData\Roaming\r2modmanPlus-local\Valheim\profiles\Default\BepInEx\plugins"
$tempDir = "$pluginsRoot\Temp-ModTestRunner"
New-Item -ItemType Directory -Path $tempDir -Force | Out-Null

$pairs = @(
    @{ Name = "MapAndMarkers"; Dll = "$root\Packs\MapAndMarkers\bin\Release\net48\MapAndMarkers.dll" },
    @{ Name = "GameplayAndCombatQoL"; Dll = "$root\Packs\GameplayAndCombatQoL\bin\Release\net48\GameplayAndCombatQoL.dll" },
    @{ Name = "BaseAndCraftingQoL"; Dll = "$root\Packs\BaseAndCraftingQoL\bin\Release\net48\BaseAndCraftingQoL.dll" }
)

foreach ($p in $pairs) {
    $installed = "$pluginsRoot\wwwubster-$($p.Name)\$($p.Name).dll"
    if (Test-Path (Split-Path $installed)) {
        Copy-Item $p.Dll $installed -Force
    } else {
        Copy-Item $p.Dll $tempDir -Force
    }
}
Copy-Item "$root\SleepTimeSkip\bin\Release\net48\SleepTimeSkip.dll" $tempDir -Force
Copy-Item "$root\ModTestRunner\bin\Release\net48\ModTestRunner.dll" $tempDir -Force

$saveDir = "$root\test_save"
Remove-Item "$saveDir\worlds_local\TestWorld*" -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item "$env:USERPROFILE\AppData\LocalLow\IronGate\Valheim\worlds_local\TestWorld*" -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item "$root\docs\screenshots\_frames_*" -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item "$root\docs\screenshots\*.png" -Force -ErrorAction SilentlyContinue
Remove-Item "$root\docs\screenshots\*.gif" -Force -ErrorAction SilentlyContinue
$valheimExe = "C:\Program Files (x86)\Steam\steamapps\common\Valheim\valheim.exe"
$preloader = "C:\Users\Eric\AppData\Roaming\r2modmanPlus-local\Valheim\profiles\Default\BepInEx\core\BepInEx.Preloader.dll"
$argList = "--doorstop-enable true --doorstop-target-assembly `"$preloader`" -savedir `"$saveDir`" -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -console"

$proc = Start-Process -FilePath $valheimExe -ArgumentList $argList -WorkingDirectory "C:\Program Files (x86)\Steam\steamapps\common\Valheim" -PassThru
$exited = $proc.WaitForExit(180000)
if (-not $exited) {
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    Write-Warning "TIMEOUT"
} else {
    Start-Sleep -Seconds 1
    Write-Output "Valheim exited with code $($proc.ExitCode)"
}

if (Test-Path $tempDir) { Remove-Item $tempDir -Recurse -Force }

python -c "
import glob, os, shutil
from PIL import Image

shots_dir = r'C:\Users\Eric\ValheimMods\docs\screenshots'
for frame_dir in sorted(glob.glob(os.path.join(shots_dir, '_frames_*'))):
    gif_name = os.path.basename(frame_dir).replace('_frames_', '') + '.gif'
    frame_paths = sorted(glob.glob(os.path.join(frame_dir, '*.png')))
    if frame_paths:
        frames = [Image.open(p).resize((640, 360), Image.Resampling.LANCZOS).convert('P', palette=Image.Palette.ADAPTIVE, colors=128) for p in frame_paths]
        step_ms = 350 if 'attack_cancel' in gif_name else 550
        durations = [step_ms] * len(frames)
        durations[-1] = 1200
        frames[0].save(os.path.join(shots_dir, gif_name), save_all=True, append_images=frames[1:], duration=durations, loop=0, optimize=True)
    shutil.rmtree(frame_dir, ignore_errors=True)

for path in sorted(glob.glob(os.path.join(shots_dir, '*.png'))):
    img = Image.open(path)
    if img.size != (960, 540):
        img = img.resize((960, 540), Image.Resampling.LANCZOS)
    img.save(path, optimize=True)
"

Get-ChildItem "$root\docs\screenshots" | Select-Object Name, Length, LastWriteTime
Select-String -Path "C:\Users\Eric\AppData\Roaming\r2modmanPlus-local\Valheim\profiles\Default\BepInEx\LogOutput.log" -Pattern "\[MODTEST" | ForEach-Object { $_.Line }
