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
        throw 'Extract the patch into your installed Tarnished 0.3.8 folder alongside Launch.cmd.'
    }
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $launch).Hash -ne '946266e3066c5d6bb624a8b729ada4b5d2f3e5f49b516237c9efb27e64dbf137') {
        throw 'The version 0.3.8 launch script is missing or has changed.'
    }
    if (!$Remove) {
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launch -CheckOnly
        if ($LASTEXITCODE -ne 0) {throw 'The base Nightreign check failed.'}
    }
    $engine=Join-Path $PSScriptRoot 'engine'
    $runtime=Join-Path $engine 'dotnet\dotnet.exe'
    $program=Join-Path $engine 'Compat.dll'
    if (!(Test-Path -LiteralPath $runtime -PathType Leaf) -or !(Test-Path -LiteralPath $program -PathType Leaf)) {throw 'Please extract the entire MMV patch.'}
    $action='prepare'
    if ($Verify) {$action='verify'}
    if ($Remove) {$action='remove'}
    Write-Host 'Tarnished 0.3.8 + More Map Variations'
    & $runtime $program $action
    if ($LASTEXITCODE -ne 0) {exit 1}
    if ($Remove -or $CheckOnly -or $Verify) {exit 0}
    # Only a successful, ordinary launch reaches the base game launcher.
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $launch
    exit $LASTEXITCODE
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}
