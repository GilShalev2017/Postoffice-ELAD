# Builds the solution and runs the unit tests (no database needed).
# Projects already exist; package versions are resolved by your SDK.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

function Invoke-Dotnet {
    dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $args failed with exit code $LASTEXITCODE" }
}

Invoke-Dotnet build Bank.slnx
Invoke-Dotnet test tests/Bank.UnitTests/Bank.UnitTests.csproj --no-build
