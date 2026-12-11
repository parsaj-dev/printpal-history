using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using PrintHistory.Api.Auth;
using PrintHistory.Api.Data;
using PrintHistory.Api.Demo;
using PrintHistory.Api.Ingest;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("PrintHistory");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        "No database configured. Set ConnectionStrings__PrintHistory to a SQL Server connection string.");

builder.Services.AddDbContext<PrintHistoryDbContext>(options =>
    // Retries cover a serverless database waking up as well as brief network faults.
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(maxRetryCount: 6)));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<JobIngestService>();
builder.Services.AddScoped<DemoSeeder>();
if (builder.Configuration.GetValue("Demo:RefreshWhenStale", false) && args.Length == 0)
    builder.Services.AddHostedService<DemoRefresher>();

builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

builder.Services
    .AddAuthentication()
    .AddScheme<ApiKeyOptions, ApiKeyAuthenticationHandler>(ApiKeyOptions.Scheme,
        o => o.Key = builder.Configuration["Ingest:ApiKey"]);
builder.Services.AddAuthorization();

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(origins)
    .WithMethods("GET")
    .AllowAnyHeader()));

var permitsPerMinute = builder.Configuration.GetValue("RateLimit:PermitsPerMinute", 240);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitsPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// One-off commands: `migrate`, `seed-demo`, `clear-demo`. Each runs and exits.
if (args.FirstOrDefault() is "migrate" or "seed-demo" or "clear-demo")
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<PrintHistoryDbContext>();
    await db.Database.MigrateAsync();
    var seeder = scope.ServiceProvider.GetRequiredService<DemoSeeder>();
    switch (args[0])
    {
        case "seed-demo":
            Console.WriteLine($"Demo jobs written: {await seeder.SeedAsync()}");
            break;
        case "clear-demo":
            Console.WriteLine($"Demo jobs removed: {await seeder.ClearAsync()}");
            break;
        default:
            Console.WriteLine("Database is up to date.");
            break;
    }
    return;
}

if (app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<PrintHistoryDbContext>().Database.MigrateAsync();
    if (app.Configuration.GetValue("Demo:SeedOnStartup", false))
        await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.MapControllers();

// Live: the process answers. Ready: the database answers too.
app.MapGet("/health/live", () => Results.Ok(new { status = "ok" })).DisableRateLimiting().ExcludeFromDescription();
app.MapGet("/health/ready", async (PrintHistoryDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "ok" })
        : Results.Json(new { status = "database unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable))
    .DisableRateLimiting().ExcludeFromDescription();

app.Run();

public partial class Program;
