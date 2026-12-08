[CmdletBinding()]
param(
    [string]$ItchTarget = "markeyev/sunny-settlers",
    [string]$Version = "",
    [switch]$SkipWindows,
    [switch]$SkipMacOS,
    [switch]$SkipWebGL,
    [switch]$InstallButler,
    [switch]$DryRun
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ProjectSettingsPath = Join-Path $ProjectRoot "ProjectSettings\ProjectSettings.asset"
$ReleasesDir = Join-Path $ProjectRoot "Builds\Releases"
$LocalButlerDir = Join-Path $env:LOCALAPPDATA "SunnySettlers\butler"
$LocalButlerExe = Join-Path $LocalButlerDir "butler.exe"
$ToolsButlerExe = Join-Path $ProjectRoot "Tools\butler\butler.exe"

function Resolve-OrInstallButler {
    param([switch]$ForceCheck)

    $onPath = Get-Command butler -ErrorAction SilentlyContinue
    if ($onPath) {
        return $onPath.Source
    }
    if (Test-Path $LocalButlerExe) {
        return $LocalButlerExe
    }
    if (Test-Path $ToolsButlerExe) {
        return $ToolsButlerExe
    }

    Write-Host "Installing itch.io butler CLI into $LocalButlerDir..."
    New-Item -ItemType Directory -Path $LocalButlerDir -Force | Out-Null
    $zipPath = Join-Path $LocalButlerDir "butler.zip"
    $downloadUrl = "https://broth.itch.zone/butler/windows-amd64/LATEST/archive/default"

    if ($DryRun) {
        Write-Host "[DryRun] Would download $downloadUrl -> $LocalButlerExe"
        return $LocalButlerExe
    }

    Invoke-WebRequest -Uri $downloadUrl -OutFile $zipPath -UseBasicParsing
    Expand-Archive -Path $zipPath -DestinationPath $LocalButlerDir -Force
    Remove-Item -Path $zipPath -Force -ErrorAction SilentlyContinue

    if (-not (Test-Path $LocalButlerExe)) {
        throw "Failed to extract butler.exe into $LocalButlerDir"
    }

    return $LocalButlerExe
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $settingsText = Get-Content -Raw -Path $ProjectSettingsPath
    if ($settingsText -match "(?m)^\s*bundleVersion:\s*([^\r\n]+)") {
        $Version = $Matches[1].Trim()
    }
    else {
        throw "Could not determine bundleVersion from $ProjectSettingsPath"
    }
}

$butlerBin = $null
if (-not $DryRun -or $InstallButler) {
    $butlerBin = Resolve-OrInstallButler
    if (-not $DryRun) {
        $verOut = & $butlerBin -V 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw "butler version check failed at ${butlerBin}: $verOut"
        }
        Write-Host "Using butler ($butlerBin): $verOut"
    }
}

if ([string]::IsNullOrWhiteSpace($ItchTarget)) {
    if ($InstallButler) {
        Write-Host "Butler is ready. Next, sign in once and publish:"
        Write-Host "  & `"$butlerBin`" login"
        Write-Host "  pwsh -File SunnySettlers/Scripts/publish-itch.ps1 -ItchTarget <your-itch-username>/<game-slug> -Version $Version"
        exit 0
    }
    throw "Specify -ItchTarget <your-itch-username>/<game-slug>, or pass -InstallButler to install butler first."
}

$channels = @()
if (-not $SkipWindows) {
    $channels += [pscustomobject]@{
        Channel = "win-64"
        ZipPath = Join-Path $ReleasesDir "SunnySettlers-v$Version-win64.zip"
        FixPermissions = $false
    }
}
if (-not $SkipMacOS) {
    $channels += [pscustomobject]@{
        Channel = "mac-universal"
        ZipPath = Join-Path $ReleasesDir "SunnySettlers-v$Version-macos-universal.zip"
        FixPermissions = $true
    }
}
if (-not $SkipWebGL) {
    $channels += [pscustomobject]@{
        Channel = "html5"
        ZipPath = Join-Path $ReleasesDir "SunnySettlers-v$Version-webgl.zip"
        FixPermissions = $false
    }
}

if ($channels.Count -eq 0) {
    throw "No itch.io channels selected."
}

foreach ($item in $channels) {
    if (-not (Test-Path $item.ZipPath)) {
        throw "Expected release archive not found: $($item.ZipPath). Run package-release.ps1 -Version $Version first."
    }

    $extraFlags = @()
    if ($item.FixPermissions) {
        $extraFlags += "--fix-permissions"
    }

    $targetSpec = "${ItchTarget}:$($item.Channel)"
    if ($DryRun) {
        $flagStr = if ($extraFlags.Count -gt 0) { " " + ($extraFlags -join " ") } else { "" }
        Write-Host "[DryRun] butler push `"$($item.ZipPath)`" `"$targetSpec`" --userversion $Version$flagStr"
    }
    else {
        Write-Host "Pushing $($item.ZipPath) -> $targetSpec (v$Version)..."
        & $butlerBin push $item.ZipPath $targetSpec --userversion $Version @extraFlags
        if ($LASTEXITCODE -ne 0) {
            throw "butler push failed for $targetSpec (exit $LASTEXITCODE). If not logged in yet, run: & `"$butlerBin`" login"
        }
    }
}

Write-Host "itch.io publish complete for $ItchTarget v$Version."
