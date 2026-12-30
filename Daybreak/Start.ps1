[CmdletBinding()]
param([switch]$CheckOnly,[switch]$Remove,[switch]$Verify)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$env:PSModulePath=[IO.Path]::Combine($PSHOME,'Modules')
$root=Split-Path -LiteralPath $PSScriptRoot
$log=Join-Path $PSScriptRoot 'last-run.log'
try {
    if (Get-Process -Name nightreign -ErrorAction SilentlyContinue) {throw 'Close Nightreign before using the patch.'}
    $launch=Join-Path $root 'Launch.ps1'
    if (!(Test-Path -LiteralPath (Join-Path $root 'install-receipt.json') -PathType Leaf) -or !(Test-Path -LiteralPath $launch -PathType Leaf)) {
        throw 'Extract the patch into your installed Tarnished folder alongside Launch.cmd.'
    }
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $launch).Hash -ne 'e03ea648e2e4e31090fca97fad5c02575e5f9e3a5249883d7708c9bdfaaf1280') {
        throw 'Requires the Tarnished 0.4.0 launch script.'
    }
    if (!$Remove) {
        $nr=& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launch -CheckOnly -ReportGame
        if ($LASTEXITCODE -ne 0 -or !$nr) {throw 'The base Nightreign check failed.'}
        $env:TARNISHED_DAYBREAK_GAME=[string]($nr | Select-Object -Last 1)
    }
    $engine=Join-Path $PSScriptRoot 'engine'
    $runtime=Join-Path $engine 'dotnet\dotnet.exe'
    $program=Join-Path $engine 'Compat.dll'
    if (!(Test-Path -LiteralPath $runtime -PathType Leaf) -or !(Test-Path -LiteralPath $program -PathType Leaf)) {throw 'Please extract the entire Daybreak patch.'}
    $action='prepare'
    if ($Verify) {$action='verify'}
    if ($Remove) {$action='remove'}
    Write-Host 'Tarnished + Daybreak 2.1.9 Hotfix 1'
    & $runtime $program $action
    if ($LASTEXITCODE -ne 0) {exit 1}
    if ($Remove -or $CheckOnly -or $Verify) {exit 0}
    # Only a successful, ordinary launch reaches the base game launcher.
    $ui=Join-Path $root 'ui\Tarnished.exe'
    if (Test-Path -LiteralPath $ui -PathType Leaf) {
        Start-Process -FilePath $ui -WorkingDirectory $root
        exit 0
    }
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launch
    exit $LASTEXITCODE
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}
