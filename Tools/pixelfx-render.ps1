param(
    [Parameter(Mandatory = $true)]
    [string]$Effect,

    [string]$OutDir = "Assets/AddressableResources/VFX/PixelFX",

    [string]$OptsJson = ""
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$pixelfxRoot = Join-Path $PSScriptRoot "pixelfx"
$renderScript = Join-Path $pixelfxRoot "tools\render.mjs"

if (-not (Test-Path $renderScript)) {
    throw "pixelfx render.mjs not found at: $renderScript"
}

$nodeCmd = Get-Command node -ErrorAction SilentlyContinue
if ($null -eq $nodeCmd) {
    $fnmRoot = Join-Path $env:LOCALAPPDATA "fnm_multishells"
    if (Test-Path $fnmRoot) {
        $candidate = Get-ChildItem -Path $fnmRoot -Filter "node.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -ne $candidate) { $nodeCmd = $candidate.FullName }
    }
}
if ($null -eq $nodeCmd) {
    throw "Node.js 18+ was not found in PATH."
}
$nodeExe = if ($nodeCmd -is [string]) { $nodeCmd } else { $nodeCmd.Source }

$safeEffect = ($Effect -replace '[^a-zA-Z0-9_\-/]', '')
$parts = $safeEffect.Split('/', [System.StringSplitOptions]::RemoveEmptyEntries)
$shortName = if ($parts.Length -ge 2) { $parts[$parts.Length - 1] } else { $safeEffect }

$tempOut = Join-Path $pixelfxRoot "records"
$argsList = @($renderScript, $Effect, "--bg", "none", "--sheet", "--out", $tempOut)
if (-not [string]::IsNullOrWhiteSpace($OptsJson)) {
    $argsList += @("--opts", $OptsJson)
}

& $nodeExe @argsList
if ($LASTEXITCODE -ne 0) {
    throw "pixelfx render failed with exit code $LASTEXITCODE"
}

$renderedDir = Join-Path $tempOut ($Effect -replace '/', '\')
$srcPng = Join-Path $renderedDir "$shortName.png"
$srcJson = Join-Path $renderedDir "$shortName.json"
$srcContact = Join-Path $renderedDir "contact.png"

if (-not (Test-Path $srcPng) -or -not (Test-Path $srcJson)) {
    throw "Expected rendered files were not produced: $srcPng / $srcJson"
}

$resolvedOutBase = if ([System.IO.Path]::IsPathRooted($OutDir)) { $OutDir } else { Join-Path $repoRoot $OutDir }
$targetDir = Join-Path $resolvedOutBase ($Effect -replace '/', '\')
New-Item -ItemType Directory -Path $targetDir -Force | Out-Null

$dstPng = Join-Path $targetDir "$shortName.png"
$dstJson = Join-Path $targetDir "$shortName.json"
Copy-Item -Path $srcPng -Destination $dstPng -Force
Copy-Item -Path $srcJson -Destination $dstJson -Force

Write-Host "EFFECT=$Effect"
Write-Host "PNG=$dstPng"
Write-Host "JSON=$dstJson"
if (Test-Path $srcContact) {
    Write-Host "CONTACT=$srcContact"
}
