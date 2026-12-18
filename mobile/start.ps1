param([string]$Origin,[string]$Owner)
$ErrorActionPreference='Stop'
if (-not ($Origin -and $Owner)) {
  $status = tailscale status --json | ConvertFrom-Json
  if ($status.BackendState -ne 'Running') { throw 'Connect Tailscale first.' }
  $dns = $status.Self.DNSName.TrimEnd('.')
  $Owner = $status.User.([string]$status.Self.UserID).LoginName
  $Origin = "https://$dns"
}
if (-not $Owner -or -not $Origin) {throw 'Missing Tailscale owner or origin.'}
$env:CALSORTED_ORIGIN=$Origin
$env:CALSORTED_OWNER=$Owner
if (!(Test-Path "$PSScriptRoot/../build/CalSorted.dll")) {throw 'Publish the Windows backend first.'}
Write-Host "CalSorted mobile: $Origin"
& node "$PSScriptRoot/server.cjs"

