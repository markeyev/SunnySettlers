[CmdletBinding()]
param(
    [string]$Version,
    [switch]$SkipBuild,
    [switch]$SkipWindows,
    [switch]$SkipMacOS,
    [switch]$SkipWebGL
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ProjectSettingsPath = Join-Path $ProjectRoot "ProjectSettings\ProjectSettings.asset"
$ReleaseNotesPath = Join-Path $ProjectRoot "RELEASE_NOTES.md"
$ReleasesDir = Join-Path $ProjectRoot "Builds\Releases"
$StageParent = Join-Path $ProjectRoot "Temp\ReleaseStage"

$ExcludeDirPatterns = @(
    "*_BackUpThisFolder_ButDontShipItWithYourGame",
    "*_BurstDebugInformation_DoNotShip"
)
$ExcludeFilePatterns = @(
    "*.provenance.json",
    "*.pdb"
)

function Test-ExcludedName {
    param([string]$Name, [bool]$IsContainer)
    $patterns = if ($IsContainer) { $ExcludeDirPatterns } else { $ExcludeFilePatterns }
    foreach ($pat in $patterns) {
        if ($Name -like $pat) { return $true }
    }
    return $false
}

function Copy-FilteredTree {
    param([string]$SourceDir, [string]$DestDir)
    New-Item -ItemType Directory -Path $DestDir -Force | Out-Null
    Get-ChildItem -Path $SourceDir -Force | ForEach-Object {
        $item = $_
        if (Test-ExcludedName -Name $item.Name -IsContainer $item.PSIsContainer) { return }
        $target = Join-Path $DestDir $item.Name
        if ($item.PSIsContainer) {
            Copy-FilteredTree -SourceDir $item.FullName -DestDir $target
        }
        else {
            Copy-Item -Path $item.FullName -Destination $target -Force
        }
    }
}

function New-PosixZipFromDirectory {
    param(
        [string]$SourceRootDir,
        [string]$BaseParentDir,
        [string]$ZipPath
    )

    if (Test-Path $ZipPath) { Remove-Item -Path $ZipPath -Force }

    $fs = [System.IO.File]::Open($ZipPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
    try {
        $archive = New-Object System.IO.Compression.ZipArchive($fs, [System.IO.Compression.ZipArchiveMode]::Create, $false, [System.Text.Encoding]::UTF8)
        try {
            $files = Get-ChildItem -Path $SourceRootDir -Recurse -File -Force
            foreach ($file in $files) {
                $relPath = $file.FullName.Substring($BaseParentDir.Length).TrimStart('\', '/').Replace('\', '/')
                $entry = $archive.CreateEntry($relPath, [System.IO.Compression.CompressionLevel]::Optimal)
                $isExec = ($relPath -match '/Contents/MacOS/') -or ($file.Extension -in '.dylib', '.so', '.sh')
                $unixMode = if ($isExec) { 0x81ED } else { 0x81A4 }
                $entry.ExternalAttributes = ($unixMode -shl 16)

                $entryStream = $entry.Open()
                try {
                    $inStream = [System.IO.File]::OpenRead($file.FullName)
                    try {
                        $inStream.CopyTo($entryStream)
                    }
                    finally {
                        $inStream.Dispose()
                    }
                }
                finally {
                    $entryStream.Dispose()
                }
            }
        }
        finally {
            $archive.Dispose()
        }
    }
    finally {
        $fs.Dispose()
    }

    # Patch Central Directory 'version made by' host-OS byte to 3 (Unix) so macOS preserves POSIX modes
    $rw = [System.IO.File]::Open($ZipPath, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite)
    try {
        $len = $rw.Length
        $searchStart = [Math]::Max(0L, $len - 65557L)
        $tailLen = [int]($len - $searchStart)
        $tail = New-Object byte[] $tailLen
        $rw.Position = $searchStart
        [void]$rw.Read($tail, 0, $tailLen)

        $eocdOffset = -1L
        for ($i = $tailLen - 22; $i -ge 0; $i--) {
            if ($tail[$i] -eq 0x50 -and $tail[$i + 1] -eq 0x4B -and $tail[$i + 2] -eq 0x05 -and $tail[$i + 3] -eq 0x06) {
                $eocdOffset = $searchStart + $i
                break
            }
        }
        if ($eocdOffset -lt 0) {
            throw "Failed to locate ZIP End of Central Directory in $ZipPath"
        }

        $br = New-Object System.IO.BinaryReader($rw, [System.Text.Encoding]::UTF8, $true)
        $rw.Position = $eocdOffset + 12
        $cdSize = [long]$br.ReadUInt32()
        $cdOffset = [long]$br.ReadUInt32()

        $pos = $cdOffset
        $cdEnd = $cdOffset + $cdSize
        while ($pos -lt $cdEnd) {
            $rw.Position = $pos
            $sig = $br.ReadUInt32()
            if ($sig -ne 0x02014B50) {
                throw "Invalid ZIP Central Directory header at offset $pos"
            }
            $rw.Position = $pos + 5
            $rw.WriteByte(3)

            $rw.Position = $pos + 28
            $nameLen = [long]$br.ReadUInt16()
            $extraLen = [long]$br.ReadUInt16()
            $commentLen = [long]$br.ReadUInt16()
            $pos += 46 + $nameLen + $extraLen + $commentLen
        }
    }
    finally {
        $rw.Dispose()
    }
}

function Write-ArchiveSummary {
    param([string]$ZipPath)
    $zip = [System.IO.Compression.ZipFile]::OpenRead($ZipPath)
    try {
        $entryCount = $zip.Entries.Count
    }
    finally {
        $zip.Dispose()
    }
    $sizeMb = [Math]::Round((Get-Item $ZipPath).Length / 1MB, 2)
    $sha = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash
    Write-Host "Release archive created: $ZipPath ($sizeMb MB, $entryCount entries, SHA256: $sha)"
}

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

New-Item -ItemType Directory -Path $ReleasesDir -Force | Out-Null

# 1. Windows 64-bit
if (-not $SkipWindows) {
    $WindowsBuildDir = Join-Path $ProjectRoot "Builds\Windows"
    $ExePath = Join-Path $WindowsBuildDir "SunnySettlers.exe"

    if (-not $SkipBuild) {
        Write-Host "Building SunnySettlers v$Version (StandaloneWindows64)..."
        & unity build $ProjectRoot --target StandaloneWindows64 --output $ExePath --format json
        if ($LASTEXITCODE -ne 0) {
            throw "Windows Unity build failed with exit code $LASTEXITCODE"
        }
    }
    if (-not (Test-Path $ExePath)) {
        throw "Built Windows executable not found at $ExePath"
    }

    $winFolder = "SunnySettlers-v$Version-win64"
    $winStage = Join-Path $StageParent $winFolder
    $winZip = Join-Path $ReleasesDir "$winFolder.zip"
    if (Test-Path $winStage) { Remove-Item -Path $winStage -Recurse -Force }
    Copy-FilteredTree -SourceDir $WindowsBuildDir -DestDir $winStage
    Copy-Item -Path $ReleaseNotesPath -Destination (Join-Path $winStage "RELEASE_NOTES.md") -Force
    Set-Content -Path (Join-Path $winStage ".itch.toml") -Value "[[actions]]`nname = `"play`"`npath = `"SunnySettlers.exe`"`n" -NoNewline

    if (Test-Path $winZip) { Remove-Item -Path $winZip -Force }
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $winStage,
        $winZip,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $true
    )
    Write-ArchiveSummary -ZipPath $winZip
}

# 2. macOS Universal (Apple Silicon + Intel)
if (-not $SkipMacOS) {
    $MacBuildDir = Join-Path $ProjectRoot "Builds\macOS"
    $MacAppPath = Join-Path $MacBuildDir "SunnySettlers.app"

    if (-not $SkipBuild) {
        Write-Host "Building SunnySettlers v$Version (StandaloneOSX)..."
        & unity build $ProjectRoot --target StandaloneOSX --output $MacAppPath --format json
        if ($LASTEXITCODE -ne 0) {
            throw "macOS Unity build failed with exit code $LASTEXITCODE"
        }
    }
    if (-not (Test-Path $MacAppPath)) {
        throw "Built macOS app bundle not found at $MacAppPath"
    }

    $macFolder = "SunnySettlers-v$Version-macos-universal"
    $macStage = Join-Path $StageParent $macFolder
    $macZip = Join-Path $ReleasesDir "$macFolder.zip"
    if (Test-Path $macStage) { Remove-Item -Path $macStage -Recurse -Force }
    New-Item -ItemType Directory -Path $macStage -Force | Out-Null
    Copy-FilteredTree -SourceDir $MacAppPath -DestDir (Join-Path $macStage "SunnySettlers.app")
    Copy-Item -Path $ReleaseNotesPath -Destination (Join-Path $macStage "RELEASE_NOTES.md") -Force
    Set-Content -Path (Join-Path $macStage ".itch.toml") -Value "[[actions]]`nname = `"play`"`npath = `"SunnySettlers.app`"`n" -NoNewline

    New-PosixZipFromDirectory -SourceRootDir $macStage -BaseParentDir $StageParent -ZipPath $macZip
    Write-ArchiveSummary -ZipPath $macZip
}

# 3. WebGL (itch.io HTML5 Solo vs AI)
if (-not $SkipWebGL) {
    $WebGLBuildDir = Join-Path $ProjectRoot "Builds\WebGL"
    $WebIndex = Join-Path $WebGLBuildDir "index.html"

    if (-not $SkipBuild) {
        Write-Host "Building SunnySettlers v$Version (WebGL)..."
        & unity build $ProjectRoot --target WebGL --execute-method SunnySettlers.Editor.SunnySettlersSceneBuilder.BuildWebGLBatch --format json
        if ($LASTEXITCODE -ne 0) {
            throw "WebGL Unity build failed with exit code $LASTEXITCODE"
        }
    }
    if (-not (Test-Path $WebIndex)) {
        throw "Built WebGL index.html not found at $WebIndex"
    }

    $webFolder = "SunnySettlers-v$Version-webgl"
    $webStage = Join-Path $StageParent $webFolder
    $webZip = Join-Path $ReleasesDir "$webFolder.zip"
    if (Test-Path $webStage) { Remove-Item -Path $webStage -Recurse -Force }
    Copy-FilteredTree -SourceDir $WebGLBuildDir -DestDir $webStage

    if (Test-Path $webZip) { Remove-Item -Path $webZip -Force }
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $webStage,
        $webZip,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false
    )
    Write-ArchiveSummary -ZipPath $webZip
}

Remove-Item -Path $StageParent -Recurse -Force -ErrorAction SilentlyContinue
