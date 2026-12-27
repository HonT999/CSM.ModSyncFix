param(
    [switch]$NoDeploy
)
$ErrorActionPreference = 'Stop'

$proj = Split-Path -Parent $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v3.5\csc.exe'
$managed = 'C:\Program Files (x86)\Steam\steamapps\common\Cities_Skylines\Cities_Data\Managed'
$localMods = "$env:LOCALAPPDATA\Colossal Order\Cities_Skylines\Addons\Mods"
$harmonyApi = "$localMods\CSM.ModSyncFix\CitiesHarmony.API.dll"
$harmonyDll = "$localMods\Harmony\CitiesHarmony.Harmony.dll"
$csmDir = "$localMods\CSM"
$outDir = "$proj\build"
$outDll = "$outDir\CSM.ModSyncFix.dll"
$deployDir = "$localMods\CSM.ModSyncFix"

New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$refs = @(
    "$managed\mscorlib.dll",
    "$managed\System.dll",
    "$managed\System.Core.dll",
    "$managed\UnityEngine.dll",
    "$managed\ColossalManaged.dll",
    "$managed\ICities.dll",
    "$managed\Assembly-CSharp.dll",
    $harmonyApi,
    $harmonyDll,
    "$csmDir\CSM.API.dll",
    "$csmDir\CSM.BaseGame.dll",
    "$csmDir\CSM.dll",
    "$csmDir\protobuf-net.dll"
)

$args = @('/target:library', "/out:$outDll", '/optimize+', '/noconfig', '/nostdlib+', '/warn:3')
foreach ($r in $refs) { $args += "/reference:$r" }
$args += "$proj\src\CSM.ModSyncFix.cs"

& $csc @args
if ($LASTEXITCODE -ne 0) { throw "csc.exe failed with exit code $LASTEXITCODE" }
Write-Output "BUILD OK: $outDll"

if (-not $NoDeploy) {
    New-Item -ItemType Directory -Force -Path $deployDir | Out-Null
    Copy-Item $outDll "$deployDir\CSM.ModSyncFix.dll" -Force
    Write-Output "DEPLOYED to $deployDir"
}
