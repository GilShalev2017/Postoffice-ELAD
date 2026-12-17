# Creates the .NET solution and projects with your installed SDK, so package
# versions come from the SDK templates instead of being hand-written.
# Safe to re-run: existing projects are skipped.
$ErrorActionPreference = 'Stop'

# PowerShell does not stop on a failing native command, so check exit codes ourselves.
function Invoke-Dotnet {
    dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $args failed with exit code $LASTEXITCODE" }
}
Set-Location (Split-Path $PSScriptRoot -Parent)

if (-not (Get-ChildItem -Path . -Filter 'Bank.sln*' -File)) {
    Invoke-Dotnet new sln -n Bank
}
$sln = (Get-ChildItem -Path . -Filter 'Bank.sln*' -File | Select-Object -First 1).Name

function New-ProjectIfMissing($template, $name, $dir) {
    if (-not (Test-Path "$dir/$name.csproj")) {
        Invoke-Dotnet new $template -n $name -o $dir
        $csproj = "$dir/$name.csproj"
        (Get-Content $csproj) | Where-Object { $_ -notmatch '<TargetFramework>' } | Set-Content $csproj
    }
}

New-ProjectIfMissing 'classlib' 'Bank.Domain'      'src/Bank.Domain'
New-ProjectIfMissing 'classlib' 'Bank.Application' 'src/Bank.Application'
New-ProjectIfMissing 'classlib' 'Bank.Infrastructure' 'src/Bank.Infrastructure'
New-ProjectIfMissing 'xunit'    'Bank.UnitTests'   'tests/Bank.UnitTests'

# Remove template placeholder files.
Remove-Item 'src/Bank.Domain/Class1.cs', 'src/Bank.Application/Class1.cs', 'tests/Bank.UnitTests/UnitTest1.cs' -ErrorAction SilentlyContinue

# Dependencies point inward: Application -> Domain; tests -> both.
Invoke-Dotnet add src/Bank.Application/Bank.Application.csproj reference src/Bank.Domain/Bank.Domain.csproj
Invoke-Dotnet add tests/Bank.UnitTests/Bank.UnitTests.csproj reference src/Bank.Domain/Bank.Domain.csproj src/Bank.Application/Bank.Application.csproj
dotnet sln $sln add src/Bank.Domain/Bank.Domain.csproj src/Bank.Application/Bank.Application.csproj src/Bank.Infrastructure/Bank.Infrastructure.csproj src/Bank.Api/Bank.Api.csproj tests/Bank.UnitTests/Bank.UnitTests.csproj tests/Bank.IntegrationTests/Bank.IntegrationTests.csproj

Invoke-Dotnet build $sln
# Unit tests only here; integration tests need SQL Server (scripts/test-all.ps1).
Invoke-Dotnet test tests/Bank.UnitTests/Bank.UnitTests.csproj --no-build
