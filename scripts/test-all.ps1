# Runs unit and integration tests. Integration tests need SQL Server: run scripts/db.ps1 once first.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
dotnet test Bank.slnx
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
