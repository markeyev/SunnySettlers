[CmdletBinding()]
param(
    [string]$VmHost = "35.238.83.2",
    [string]$VmUser = "sunnysettlers",
    [string]$SshKey = "$env:USERPROFILE\.ssh\sunnysettlers_gcp_deploy",
    [switch]$SkipBuild,
    [switch]$CoordinatorOnly
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$ServerBuildDir = Join-Path $ProjectRoot "Builds\Server"
$ServerBinPath = Join-Path $ServerBuildDir "SunnySettlers.x86_64"
$CoordDir = Join-Path $ProjectRoot "ServerCoordinator"
$SetupScript = Join-Path $ProjectRoot "Deploy\gcp\setup-vm.sh"
$ServiceFile = Join-Path $ProjectRoot "Deploy\gcp\sunnysettlers-coordinator.service"
$CaddyFile = Join-Path $ProjectRoot "Deploy\gcp\Caddyfile"

if (-not (Test-Path $SshKey)) {
    throw "SSH private key not found at $SshKey"
}

if (-not $CoordinatorOnly -and -not $SkipBuild) {
    Write-Host "Building Linux Dedicated Server binary..."
    & unity build $ProjectRoot --target StandaloneLinux64 --execute-method SunnySettlers.Editor.SunnySettlersSceneBuilder.BuildLinuxDedicatedServerBatch --format json
    if ($LASTEXITCODE -ne 0) {
        throw "Linux Dedicated Server build failed with exit code $LASTEXITCODE"
    }
}

$target = "${VmUser}@${VmHost}"
$sshOpts = @(
    "-i", $SshKey,
    "-o", "BatchMode=yes",
    "-o", "ConnectTimeout=20",
    "-o", "ServerAliveInterval=15",
    "-o", "ServerAliveCountMax=4"
)
Write-Host "Uploading ServerCoordinator and systemd unit to $target..."
& ssh @sshOpts $target "rm -rf /tmp/ss-coord-stage && mkdir -p /tmp/ss-coord-stage"
if ($LASTEXITCODE -ne 0) { throw "SSH stage init failed" }

$coordItems = Get-ChildItem -Path $CoordDir | Where-Object { $_.Name -ne "data" }
& scp @sshOpts -r @($coordItems.FullName) "${target}:/tmp/ss-coord-stage/"
if ($LASTEXITCODE -ne 0) { throw "SCP coordinator upload failed" }

& scp @sshOpts $SetupScript $ServiceFile $CaddyFile "${target}:/tmp/"
if ($LASTEXITCODE -ne 0) { throw "SCP deploy unit upload failed" }

& ssh @sshOpts $target "sudo bash /tmp/setup-vm.sh && sudo cp -r /tmp/ss-coord-stage/* /opt/sunnysettlers/coordinator/ && rm -rf /tmp/ss-coord-stage"
if ($LASTEXITCODE -ne 0) { throw "Remote setup-vm failed" }

if (-not $CoordinatorOnly) {
    if (-not (Test-Path $ServerBinPath)) {
        throw "Linux Dedicated Server binary missing at $ServerBinPath"
    }
    Write-Host "Packaging and uploading Linux Dedicated Server build ($ServerBuildDir)..."
    $serverItems = Get-ChildItem -Path $ServerBuildDir | Where-Object {
        $_.Name -notlike "*_BackUpThisFolder_ButDontShipItWithYourGame" -and
        $_.Name -notlike "*_BurstDebugInformation_DoNotShip" -and
        $_.Extension -ne ".json"
    }
    $tmpTar = Join-Path $env:TEMP "sunnysettlers-server-stage.tar.gz"
    try {
        if (Test-Path $tmpTar) { Remove-Item -Force $tmpTar }
        & tar -czf $tmpTar -C $ServerBuildDir @($serverItems.Name)
        if ($LASTEXITCODE -ne 0) { throw "tar packaging of Linux Dedicated Server failed" }

        & scp @sshOpts $tmpTar "${target}:/tmp/sunnysettlers-server-stage.tar.gz"
        if ($LASTEXITCODE -ne 0) { throw "SCP server tarball upload failed" }

        & ssh @sshOpts $target "sudo mkdir -p /opt/sunnysettlers/server && sudo tar -xzf /tmp/sunnysettlers-server-stage.tar.gz -C /opt/sunnysettlers/server && sudo chmod +x /opt/sunnysettlers/server/SunnySettlers.x86_64 && rm -f /tmp/sunnysettlers-server-stage.tar.gz"
        if ($LASTEXITCODE -ne 0) { throw "Remote server tarball install failed" }
    }
    finally {
        if (Test-Path $tmpTar) { Remove-Item -Force $tmpTar }
    }
}

Write-Host "Restarting sunnysettlers-coordinator..."
& ssh @sshOpts $target "sudo systemctl restart sunnysettlers-coordinator && sudo systemctl status sunnysettlers-coordinator --no-pager -n 10"
if ($LASTEXITCODE -ne 0) { throw "Remote service restart failed" }

Start-Sleep -Seconds 2
$health = Invoke-RestMethod "http://${VmHost}:8080/health" -TimeoutSec 15
Write-Host ("LIVE_HEALTH=" + ($health | ConvertTo-Json -Compress))
