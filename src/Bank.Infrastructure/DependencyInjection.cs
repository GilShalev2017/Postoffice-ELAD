using Bank.Application.Abstractions;
using Bank.Application.Queries;
using Bank.Infrastructure.Audit;
using Bank.Infrastructure.Persistence;
using Bank.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bank.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBankInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<BankDbContext>(o => o.UseSqlServer(connectionString));
        services.AddScoped<IBankStore, EfBankStore>();
        services.AddScoped<IBankQueries, EfBankQueries>();
        services.AddScoped<IAuditLog, SqlAuditLog>();
        services.AddSingleton<IClock, SystemClock>();
        services.TryAddScoped<IRequestContext, NoRequestContext>(); // the API registers the real one first
        return services;
    }
}
