using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Bank.Api.Data;
using Bank.Api.Services;
using Bank.Api.Web;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---- Database and services -------------------------------------------------------------
builder.Services.AddDbContext<BankDbContext>(o => o.UseSqlServer(
    config.GetConnectionString("Bank") ?? throw new InvalidOperationException("ConnectionStrings:Bank is not set.")));

builder.Services.AddSingleton(config.GetSection(BankOptions.SectionName).Get<BankOptions>() ?? new BankOptions());
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditLog>();
builder.Services.AddScoped<OnboardingService>();
builder.Services.AddScoped<TransferService>();
builder.Services.AddScoped<BankQueries>();
builder.Services.AddScoped<CurrentCustomer>();

// ---- Authentication: JWTs from the Entra External ID tenant (D2) ------------------------
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    var authority = config["Auth:Authority"];
    if (!string.IsNullOrWhiteSpace(authority))
    {
        o.Authority = authority;
    }

    // Entra v2 access tokens carry the API's client id as audience; accept the api:// form too.
    var audience = config["Auth:Audience"];
    o.Audience = audience;
    if (!string.IsNullOrWhiteSpace(audience))
    {
        o.TokenValidationParameters.ValidAudiences = [audience, $"api://{audience}"];
    }

    o.MapInboundClaims = false; // keep short claim names such as "oid" and "scp"
    o.TokenValidationParameters.NameClaimType = "name";
});

// Every endpoint needs a valid token with an oid and the API scope, unless marked [AllowAnonymous].
var requiredScope = config["Auth:Scope"];
builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser()
    .RequireClaim("oid")
    .RequireAssertion(ctx => string.IsNullOrEmpty(requiredScope)
        || (ctx.User.FindFirst("scp")?.Value.Split(' ').Contains(requiredScope) ?? false))
    .Build());

// ---- Per-customer rate limits on lookup and transfer (D7, E10) --------------------------
var perMinute = config.GetValue("RateLimits:PerMinute", 10);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    foreach (var policy in new[] { RateLimitPolicies.Lookup, RateLimitPolicies.Transfer })
    {
        o.AddPolicy(policy, ctx => RateLimitPartition.GetFixedWindowLimiter(
            ctx.User.FindFirst("oid")?.Value ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) }));
    }
});

// ---- Web plumbing ------------------------------------------------------------------------
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

// Amounts travel as strings ("1500.00"); enums as names (AD4).
builder.Services.AddControllers().AddJsonOptions(o =>
{
    o.JsonSerializerOptions.Converters.Add(new MoneyJsonConverter());
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

// App Service terminates TLS in front of us; trust its forwarded client IP for the audit log.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// ---- Pipeline ------------------------------------------------------------------------------
var app = builder.Build();

// In Azure the API applies pending migrations at startup (single instance; see docs/DEPLOY.md).
// A database problem must not crash the process: log it, keep running, and let /health report it.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    try
    {
        using var scope = app.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<BankDbContext>().Database.Migrate();
    }
    catch (Exception ex)
    {
        app.Logger.LogCritical(ex, "Database migration at startup failed");
    }
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapOpenApi().AllowAnonymous();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();

app.Run();

/// <summary>Exposed for WebApplicationFactory in the integration tests.</summary>
public partial class Program;
