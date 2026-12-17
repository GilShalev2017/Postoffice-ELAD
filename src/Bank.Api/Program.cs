using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Bank.Api.Endpoints;
using Bank.Api.Infrastructure;
using Bank.Application;
using Bank.Application.Onboarding;
using Bank.Application.Transfers;
using Bank.Infrastructure;
using Bank.Infrastructure.Audit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Business settings and use cases.
builder.Services.AddSingleton(config.GetSection(BankOptions.SectionName).Get<BankOptions>() ?? new BankOptions());
builder.Services.AddScoped<OnboardingService>();
builder.Services.AddScoped<TransferService>();
builder.Services.AddScoped<TransferLimitsService>();
builder.Services.AddScoped<RecipientLookupService>();
builder.Services.AddScoped<CurrentCustomer>();

// Request context for the audit log, then EF Core and the adapters.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IRequestContext, HttpRequestContext>();
builder.Services.AddBankInfrastructure(
    config.GetConnectionString("Bank") ?? throw new InvalidOperationException("ConnectionStrings:Bank is not set."));

// Authentication: JWTs from the Entra External ID tenant (D2). Everything requires a valid token with an oid.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    var authority = config["Auth:Authority"];
    if (!string.IsNullOrWhiteSpace(authority))
    {
        o.Authority = authority;
    }

    o.Audience = config["Auth:Audience"];
    o.MapInboundClaims = false; // keep short claim names such as "oid" and "scp"
    o.TokenValidationParameters.NameClaimType = "name";
});

var requiredScope = config["Auth:Scope"];
builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser()
    .RequireClaim("oid")
    .RequireAssertion(ctx => string.IsNullOrEmpty(requiredScope)
        || (ctx.User.FindFirst("scp")?.Value.Split(' ').Contains(requiredScope) ?? false))
    .Build());

// Per-customer rate limits on the sensitive endpoints (D7, E10).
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

// The SPA's origin only.
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

// Amounts travel as strings ("1500.00"); enums as names (AD4).
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new MoneyJsonConverter());
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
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

var app = builder.Build();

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
app.MapBankEndpoints();

app.Run();

/// <summary>Exposed for WebApplicationFactory in the integration tests.</summary>
public partial class Program;
