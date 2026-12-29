param(
    [Parameter(Mandatory=$true)]
    [string[]]$Mod,
    [switch]$NoBuild,
    [switch]$NoTrigger,
    [int]$TimeoutSeconds = 15
)

$ErrorActionPreference = "Stop"
$RepoRoot = "C:\Users\Eric\ValheimMods"
$BepInExRoot = Join-Path $env:APPDATA "r2modmanPlus-local\Valheim\profiles\Default\BepInEx"
$ScriptsDir = Join-Path $BepInExRoot "scripts"
$TriggerFile = Join-Path $ScriptsDir ".reload"
$StatusFile = Join-Path $ScriptsDir ".reload_status.json"

New-Item -ItemType Directory -Force -Path $ScriptsDir | Out-Null

$ProjectMap = @{
    "MinimalOledHud"           = "MinimalOledHud\MinimalOledHud.csproj"
    "SmartStorageAndFactories" = "SmartStorageAndFactories\SmartStorageAndFactories.csproj"
    "BaseAndCraftingQoL"       = "Packs\BaseAndCraftingQoL\BaseAndCraftingQoL.csproj"
    "GameplayAndCombatQoL"     = "Packs\GameplayAndCombatQoL\GameplayAndCombatQoL.csproj"
    "MapAndMarkers"            = "Packs\MapAndMarkers\MapAndMarkers.csproj"
    "ModTestRunner"            = "ModTestRunner\ModTestRunner.csproj"
}

$copiedNames = @()
foreach ($m in $Mod) {
    $relProj = $ProjectMap[$m]
    if (-not $relProj) {
        $found = Get-ChildItem -Path $RepoRoot -Filter "$m.csproj" -Recurse -Depth 3 -ErrorAction SilentlyContinue | Select-Object -First 1
        if (-not $found) { throw "Unknown mod project: $m" }
        $projPath = $found.FullName
    } else {
        $projPath = Join-Path $RepoRoot $relProj
    }

    if (-not $NoBuild) {
        Write-Host "Building $m (Release)..."
        & dotnet build $projPath -c Release --nologo -v minimal
        if ($LASTEXITCODE -ne 0) { throw "Build failed for $m" }
    }

    $projDir = Split-Path $projPath -Parent
    $dllPath = Join-Path $projDir "bin\Release\net48\$m.dll"
    if (-not (Test-Path $dllPath)) { throw "Built DLL not found: $dllPath" }

    $destDll = Join-Path $ScriptsDir "$m.dll"
    Copy-Item -Path $dllPath -Destination $destDll -Force
    $copiedNames += "$m.dll"
    Write-Host "Staged $destDll"
}

if ($NoTrigger) {
    exit 0
}

$valheim = Get-Process -Name valheim -ErrorAction SilentlyContinue
if (-not $valheim) {
    Write-Host "Valheim is not running; DLL(s) staged in $ScriptsDir for next launch."
    exit 0
}

$prevTime = if (Test-Path $StatusFile) { (Get-Item $StatusFile).LastWriteTimeUtc } else { [DateTime]::MinValue }
Set-Content -Path $TriggerFile -Value ($copiedNames -join "`n") -Encoding UTF8
Write-Host "Triggered live reload for: $($copiedNames -join ', ')"

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while ((Get-Date) -lt $deadline) {
    if ((Test-Path $StatusFile) -and ((Get-Item $StatusFile).LastWriteTimeUtc -gt $prevTime)) {
        Start-Sleep -Milliseconds 100
        Get-Content $StatusFile -Raw | Write-Host
        exit 0
    }
    Start-Sleep -Milliseconds 150
}

Write-Warning "Timed out waiting for .reload_status.json (is LiveModReloader installed and loaded in this Valheim session?)"
exit 2
