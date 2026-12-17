# Starts local SQL Server in Docker, creates the first migration if needed, and applies it.
# Safe to re-run. Use -Reset to drop the local database first (e.g. after migrations were recreated).
param([switch]$Reset)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

function Invoke-Checked {
    $exe, $rest = $args
    & $exe @rest
    if ($LASTEXITCODE -ne 0) { throw "$exe $rest failed with exit code $LASTEXITCODE" }
}

Write-Host '1/4 Starting SQL Server container...'
Invoke-Checked docker compose up -d sqlserver
for ($i = 0; $i -lt 60; $i++) {
    $status = docker inspect -f '{{.State.Health.Status}}' bank-sql
    if ($status -eq 'healthy') { break }
    Start-Sleep -Seconds 2
}
if ($status -ne 'healthy') { throw "SQL Server did not become healthy (status: $status)." }

Write-Host '2/4 Installing the EF Core tool (10.x) in a local tool manifest...'
# Newer SDKs put the manifest at the repo root, older ones in .config/.
$manifest = @('dotnet-tools.json', '.config/dotnet-tools.json') | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $manifest) {
    Invoke-Checked dotnet new tool-manifest
    $manifest = @('dotnet-tools.json', '.config/dotnet-tools.json') | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not (Select-String -Path $manifest -Pattern 'dotnet-ef' -Quiet)) {
    Invoke-Checked dotnet tool install dotnet-ef --version '10.*'
}
Invoke-Checked dotnet tool restore

Write-Host '3/4 Creating the initial migration if missing...'
if (-not (Test-Path 'src/Bank.Api/Data/Migrations')) {
    Invoke-Checked dotnet ef migrations add InitialCreate --project src/Bank.Api --output-dir Data/Migrations
}

Write-Host '4/4 Applying migrations...'
if ($Reset) { Invoke-Checked dotnet ef database drop --force --project src/Bank.Api }
Invoke-Checked dotnet ef database update --project src/Bank.Api

Write-Host 'Tables and seeded equity account:'
docker exec bank-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P 'Local_Dev_Passw0rd!' -C -d Bank -W `
    -Q "SET NOCOUNT ON; SELECT name FROM sys.tables ORDER BY name; SELECT AccountNumber, Type, Currency, Balance FROM Accounts;"
