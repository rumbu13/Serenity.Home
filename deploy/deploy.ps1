# Publishes Serenity.Host self-contained for linux-x64 and deploys it to the LXC.
# Usage: ./deploy/deploy.ps1 [-Target root@serenity.lan]
# Needs PowerShell 7+, plus ssh/scp/tar (built into Windows 10+, macOS and Linux).

param(
    [string] $Target = ($env:SERENITY_TARGET ?? 'root@serenity.lan')
)

$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'artifacts/deploy/publish'
$archive = Join-Path $root 'artifacts/deploy/serenity.tar.gz'

if (Test-Path $out) { Remove-Item $out -Recurse -Force }

dotnet publish (Join-Path $root 'src/Serenity.Host') -c Release -r linux-x64 --self-contained -o $out
if ($LASTEXITCODE) { throw 'dotnet publish failed' }

tar -czf $archive -C $out .
if ($LASTEXITCODE) { throw 'tar failed' }

scp $archive "${Target}:/tmp/serenity.tar.gz"
if ($LASTEXITCODE) { throw 'scp failed' }

$remote = @'
set -e
rm -rf /opt/serenity.new
mkdir -p /opt/serenity.new
tar -xzf /tmp/serenity.tar.gz -C /opt/serenity.new
chmod +x /opt/serenity.new/Serenity.Host
rm -rf /opt/serenity
mv /opt/serenity.new /opt/serenity
rm /tmp/serenity.tar.gz
systemctl restart serenity
'@

ssh $Target ($remote -replace "`r", '')
if ($LASTEXITCODE) { throw 'remote install failed' }

Write-Host "Deployed to $Target"
