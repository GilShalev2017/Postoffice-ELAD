using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Bank.Infrastructure.Persistence;

/// <summary>
/// Lets "dotnet ef" create and apply migrations from this project alone.
/// Uses ConnectionStrings__Bank when set, otherwise the local Docker SQL Server.
/// </summary>
public sealed class BankDbContextFactory : IDesignTimeDbContextFactory<BankDbContext>
{
    public const string LocalConnectionString =
        "Server=localhost,14333;Database=Bank;User Id=sa;Password=Local_Dev_Passw0rd!;TrustServerCertificate=True;Encrypt=True";

    public BankDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Bank") ?? LocalConnectionString;
        var options = new DbContextOptionsBuilder<BankDbContext>().UseSqlServer(connectionString).Options;
        return new BankDbContext(options);
    }
}
