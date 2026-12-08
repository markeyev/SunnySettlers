[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ItchTarget,
    [string]$Version,
    [switch]$SkipWindows,
    [switch]$SkipMacOS,
    [switch]$SkipWebGL,
    [switch]$DryRun
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ProjectSettingsPath = Join-Path $ProjectRoot "ProjectSettings\ProjectSettings.asset"
$ReleasesDir = Join-Path $ProjectRoot "Builds\Releases"

if ([string]::IsNullOrWhiteSpace($Version)) {
    $settingsText = Get-Content -Raw -Path $ProjectSettingsPath
    if ($settingsText -match "(?m)^\s*bundleVersion:\s*([^\r\n]+)") {
        $Version = $Matches[1].Trim()
    }
    else {
        throw "Could not determine bundleVersion from $ProjectSettingsPath"
    }
}

if (-not $DryRun) {
    $butlerCmd = Get-Command butler -ErrorAction SilentlyContinue
    if (-not $butlerCmd) {
        throw @"
'butler' CLI was not found on PATH.
Install it from https://itch.io/docs/butler/installing.html (or via itch app), run 'butler login', then re-run:
  pwsh -File SunnySettlers/Scripts/publish-itch.ps1 -ItchTarget $ItchTarget -Version $Version
"@
    }
}

$channels = @()
if (-not $SkipWindows) {
    $channels += [pscustomobject]@{
        Channel = "win-64"
        ZipPath = Join-Path $ReleasesDir "SunnySettlers-v$Version-win64.zip"
    }
}
if (-not $SkipMacOS) {
    $channels += [pscustomobject]@{
        Channel = "mac-universal"
        ZipPath = Join-Path $ReleasesDir "SunnySettlers-v$Version-macos-universal.zip"
    }
}
if (-not $SkipWebGL) {
    $channels += [pscustomobject]@{
        Channel = "html5"
        ZipPath = Join-Path $ReleasesDir "SunnySettlers-v$Version-webgl.zip"
    }
}

if ($channels.Count -eq 0) {
    throw "No itch.io channels selected."
}

foreach ($item in $channels) {
    if (-not (Test-Path $item.ZipPath)) {
        throw "Expected release archive not found: $($item.ZipPath). Run package-release.ps1 -Version $Version first."
    }

    $targetSpec = "${ItchTarget}:$($item.Channel)"
    if ($DryRun) {
        Write-Host "[DryRun] butler push `"$($item.ZipPath)`" `"$targetSpec`" --userversion $Version"
    }
    else {
        Write-Host "Pushing $($item.ZipPath) -> $targetSpec (v$Version)..."
        & butler push $item.ZipPath $targetSpec --userversion $Version
        if ($LASTEXITCODE -ne 0) {
            throw "butler push failed for $targetSpec with exit code $LASTEXITCODE"
        }
    }
}

Write-Host "itch.io publish complete for $ItchTarget v$Version."
