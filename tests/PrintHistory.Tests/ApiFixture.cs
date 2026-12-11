using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PrintHistory.Api.Data;
using PrintHistory.Contracts;
using PrintHistory.Importer;
using Testcontainers.MsSql;

namespace PrintHistory.Tests;

/// <summary>
/// Starts a real SQL Server in a container, runs the real migrations against it and hosts the
/// API in memory on top. Nothing here is mocked: every test goes through HTTP to SQL Server.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string ApiKey = "test-only-key";
    public static readonly JsonSerializerOptions Json = ImportRunner.Json;

    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private WebApplicationFactory<Program> _factory = null!;

    public HttpClient Anonymous { get; private set; } = null!;
    public HttpClient Writer { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();
        var connection = _sql.GetConnectionString().Replace("Database=master", "Database=PrintHistoryTests");

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:PrintHistory", connection);
            b.UseSetting("Ingest:ApiKey", ApiKey);
            b.UseSetting("Database:MigrateOnStartup", "true");
            b.UseSetting("RateLimit:PermitsPerMinute", "100000");
        });
        Anonymous = _factory.CreateClient();
        Writer = _factory.CreateClient();
        Writer.DefaultRequestHeaders.Add("X-Api-Key", ApiKey);
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _sql.DisposeAsync();
    }

    public async Task<T> WithDbAsync<T>(Func<PrintHistoryDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<PrintHistoryDbContext>());
    }

    public IServiceScope Scope() => _factory.Services.CreateScope();

    /// <summary>Empties every table so each test starts clean.</summary>
    public Task ResetAsync() => WithDbAsync(async db =>
    {
        await db.Jobs.ExecuteDeleteAsync();
        await db.Printers.ExecuteDeleteAsync();
        return 0;
    });

    public async Task<JobDetail> PostJobAsync(CreateJobRequest job)
    {
        var response = await Writer.PostAsJsonAsync("api/jobs", job, Json);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<JobDetail>(body, Json)!;
    }

    public async Task<T> GetAsync<T>(string url)
    {
        var response = await Anonymous.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"GET {url} -> {(int)response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<T>(body, Json)!;
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}

public static class Sample
{
    public static readonly DateTimeOffset Noon = new(2026, 11, 20, 19, 0, 0, TimeSpan.Zero);

    public static CreateJobRequest Job(
        string source = "orders.pdf", string station = "TEST-PC", string? clientJobId = null,
        DateTimeOffset? at = null, params CreateLabelRequest[] labels) => new()
        {
            Station = station,
            ClientJobId = clientJobId,
            SourceName = source,
            SubmittedAt = at ?? Noon,
            Labels = labels.Length > 0 ? [.. labels] : [Label()],
        };

    public static CreateLabelRequest Label(
        string carrier = "UPS", string? tracking = "1Z999AA10123456784", string printer = "Test Thermal",
        LabelStatus status = LabelStatus.Printed, int page = 0, int copies = 1,
        LabelKind kind = LabelKind.Label, byte[]? thumbnail = null, string? error = null) => new()
        {
            PageIndex = page,
            Kind = kind,
            Carrier = carrier,
            Tracking = tracking,
            Printer = printer,
            Copies = copies,
            WidthPx = 1200,
            HeightPx = 1800,
            Dpi = 300,
            Status = status,
            Error = error,
            ThumbnailPng = thumbnail,
        };
}
