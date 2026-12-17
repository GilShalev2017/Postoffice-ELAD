# Creates the .NET solution and projects with your installed SDK, so package
# versions come from the SDK templates instead of being hand-written.
# Safe to re-run: existing projects are skipped.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

if (-not (Get-ChildItem -Path . -Filter 'Bank.sln*' -File)) {
    dotnet new sln -n Bank
}
$sln = (Get-ChildItem -Path . -Filter 'Bank.sln*' -File | Select-Object -First 1).Name

function New-ProjectIfMissing($template, $name, $dir) {
    if (-not (Test-Path "$dir/$name.csproj")) {
        dotnet new $template -n $name -o $dir
    }
}

New-ProjectIfMissing 'classlib' 'Bank.Domain'      'src/Bank.Domain'
New-ProjectIfMissing 'classlib' 'Bank.Application' 'src/Bank.Application'
New-ProjectIfMissing 'xunit'    'Bank.UnitTests'   'tests/Bank.UnitTests'

# Remove template placeholder files.
Remove-Item 'src/Bank.Domain/Class1.cs', 'src/Bank.Application/Class1.cs', 'tests/Bank.UnitTests/UnitTest1.cs' -ErrorAction SilentlyContinue

# Dependencies point inward: Application -> Domain; tests -> both.
dotnet add src/Bank.Application/Bank.Application.csproj reference src/Bank.Domain/Bank.Domain.csproj
dotnet add tests/Bank.UnitTests/Bank.UnitTests.csproj reference src/Bank.Domain/Bank.Domain.csproj src/Bank.Application/Bank.Application.csproj
dotnet sln $sln add src/Bank.Domain/Bank.Domain.csproj src/Bank.Application/Bank.Application.csproj tests/Bank.UnitTests/Bank.UnitTests.csproj

dotnet build $sln
dotnet test $sln --no-build
