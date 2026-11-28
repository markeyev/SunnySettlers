[CmdletBinding()]
param(
    [string]$Version,
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ProjectSettingsPath = Join-Path $ProjectRoot "ProjectSettings\ProjectSettings.asset"
$ReleaseNotesPath = Join-Path $ProjectRoot "RELEASE_NOTES.md"
$WindowsBuildDir = Join-Path $ProjectRoot "Builds\Windows"
$ExePath = Join-Path $WindowsBuildDir "SunnySettlers.exe"
$ReleasesDir = Join-Path $ProjectRoot "Builds\Releases"
$StageParent = Join-Path $ProjectRoot "Temp\ReleaseStage"

if (-not (Test-Path $ProjectSettingsPath)) {
    throw "ProjectSettings.asset not found at $ProjectSettingsPath"
}
if (-not (Test-Path $ReleaseNotesPath)) {
    throw "RELEASE_NOTES.md not found at $ReleaseNotesPath"
}

$settingsText = Get-Content -Raw -Path $ProjectSettingsPath
if ([string]::IsNullOrWhiteSpace($Version)) {
    if ($settingsText -match "(?m)^\s*bundleVersion:\s*([^\r\n]+)") {
        $Version = $Matches[1].Trim()
    }
    else {
        throw "Could not read bundleVersion from $ProjectSettingsPath"
    }
}
else {
    if ($Version -notmatch "^\d+\.\d+\.\d+$") {
        throw "Version '$Version' must follow SemVer MAJOR.MINOR.PATCH (e.g. 0.3.0)."
    }
    $updatedText = [regex]::Replace($settingsText, "(?m)^(\s*bundleVersion:\s*)[^\r\n]+", "`${1}$Version", 1)
    Set-Content -Path $ProjectSettingsPath -Value $updatedText -NoNewline
}

if ($Version -notmatch "^\d+\.\d+\.\d+$") {
    throw "Resolved bundleVersion '$Version' does not match SemVer MAJOR.MINOR.PATCH."
}

if (-not $SkipBuild) {
    Write-Host "Building SunnySettlers v$Version (StandaloneWindows64)..."
    & unity build $ProjectRoot --target StandaloneWindows64 --output $ExePath --format json
    if ($LASTEXITCODE -ne 0) {
        throw "Unity build failed with exit code $LASTEXITCODE"
    }
}

if (-not (Test-Path $ExePath)) {
    throw "Built executable not found at $ExePath"
}

New-Item -ItemType Directory -Path $ReleasesDir -Force | Out-Null
$FolderName = "SunnySettlers-v$Version-win64"
$StageDir = Join-Path $StageParent $FolderName
$ZipPath = Join-Path $ReleasesDir "$FolderName.zip"

if (Test-Path $StageDir) {
    Remove-Item -Path $StageDir -Recurse -Force
}
New-Item -ItemType Directory -Path $StageDir -Force | Out-Null

$ExcludeDirPatterns = @(
    "*_BackUpThisFolder_ButDontShipItWithYourGame",
    "*_BurstDebugInformation_DoNotShip"
)
$ExcludeFilePatterns = @(
    "*.provenance.json",
    "*.pdb"
)

Get-ChildItem -Path $WindowsBuildDir -Force | ForEach-Object {
    $item = $_
    if ($item.PSIsContainer) {
        foreach ($pat in $ExcludeDirPatterns) {
            if ($item.Name -like $pat) { return }
        }
        Copy-Item -Path $item.FullName -Destination (Join-Path $StageDir $item.Name) -Recurse -Force
    }
    else {
        foreach ($pat in $ExcludeFilePatterns) {
            if ($item.Name -like $pat) { return }
        }
        Copy-Item -Path $item.FullName -Destination (Join-Path $StageDir $item.Name) -Force
    }
}

Copy-Item -Path $ReleaseNotesPath -Destination (Join-Path $StageDir "RELEASE_NOTES.md") -Force

if (Test-Path $ZipPath) {
    Remove-Item -Path $ZipPath -Force
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $StageDir,
    $ZipPath,
    [System.IO.Compression.CompressionLevel]::Optimal,
    $true
)

# Read entry count and remove staging folder
$zip = [System.IO.Compression.ZipFile]::OpenRead($ZipPath)
try {
    $entryCount = $zip.Entries.Count
}
finally {
    $zip.Dispose()
}

Remove-Item -Path $StageParent -Recurse -Force -ErrorAction SilentlyContinue

$sizeMb = [Math]::Round((Get-Item $ZipPath).Length / 1MB, 2)
Write-Host "Release archive created: $ZipPath ($sizeMb MB, $entryCount entries)"
