#!/usr/bin/env pwsh
# =============================================================================
# docker/start-informix.ps1
# Run this once to start the local Informix developer instance.
# Requires Docker Desktop to be installed and running.
# =============================================================================

$compose = "docker compose"

Write-Host "`n==================================" -ForegroundColor Cyan
Write-Host " Starting IBM Informix (local dev)" -ForegroundColor Cyan
Write-Host "==================================`n" -ForegroundColor Cyan

# Pull the image first (only downloads on first run)
Write-Host "Pulling IBM Informix Developer image..." -ForegroundColor Yellow
docker pull ibmcom/informix-developer-database:latest

# Start using compose
Write-Host "`nStarting container..." -ForegroundColor Yellow
Set-Location $PSScriptRoot\..
docker compose up -d

Write-Host "`nWaiting for Informix to become ready (this takes ~60s on first run)..." -ForegroundColor Yellow
$ready = $false
$attempts = 0
while (-not $ready -and $attempts -lt 24) {
    Start-Sleep -Seconds 5
    $attempts++
    $result = docker exec informix-local bash -c "echo 'SELECT 1 FROM systables WHERE tabname=''systables'';' | dbaccess sysmaster - 2>&1" 2>$null
    if ($result -match "1 row") {
        $ready = $true
    }
    Write-Host "  Attempt $attempts/24..." -NoNewline
    if ($ready) { Write-Host " Ready!" -ForegroundColor Green } else { Write-Host " (waiting)" }
}

if (-not $ready) {
    Write-Warning "Informix did not become ready within 2 minutes. Check logs: docker logs informix-local"
    exit 1
}

Write-Host "`n==================================" -ForegroundColor Green
Write-Host " Informix is UP and ready!" -ForegroundColor Green
Write-Host "==================================" -ForegroundColor Green
Write-Host " Host     : localhost" -ForegroundColor White
Write-Host " Port     : 9088" -ForegroundColor White
Write-Host " Database : migration_db" -ForegroundColor White
Write-Host " User     : informix" -ForegroundColor White
Write-Host " Password : in4mix" -ForegroundColor White
Write-Host ""
Write-Host " Connection string (for appsettings.json):" -ForegroundColor Yellow
Write-Host " Server=localhost:9088;Database=migration_db;UID=informix;PWD=in4mix;" -ForegroundColor Cyan
Write-Host ""
Write-Host " To view logs        : docker logs -f informix-local" -ForegroundColor Gray
Write-Host " To stop             : docker compose down" -ForegroundColor Gray
Write-Host " To connect via CLI  : docker exec -it informix-local dbaccess migration_db -" -ForegroundColor Gray
