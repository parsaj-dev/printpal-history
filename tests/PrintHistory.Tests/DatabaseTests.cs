using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PrintHistory.Api.Data;
using PrintHistory.Api.Demo;
using PrintHistory.Contracts;

namespace PrintHistory.Tests;

[Collection(ApiCollection.Name)]
public sealed class DatabaseTests(ApiFixture api) : IAsyncLifetime
{
    public Task InitializeAsync() => api.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Migrations_build_the_whole_model_on_sql_server()
    {
        await api.WithDbAsync(async db =>
        {
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
            // The migrations and the model agree: nobody changed an entity without adding a migration.
            Assert.False(db.Database.HasPendingModelChanges());
            return 0;
        });
    }

    [Fact]
    public async Task Deleting_a_job_takes_its_labels_and_thumbnails_with_it()
    {
        var job = await api.PostJobAsync(Sample.Job(labels: Sample.Label(thumbnail: DemoLabelImage.Render(1))));

        await api.WithDbAsync(async db =>
        {
            await db.Jobs.Where(j => j.Id == job.Id).ExecuteDeleteAsync();
            Assert.Equal(0, await db.Labels.CountAsync());
            Assert.Equal(0, await db.Thumbnails.CountAsync());
            Assert.Equal(1, await db.Printers.CountAsync());
            return 0;
        });
    }

    [Fact]
    public async Task Demo_data_is_marked_seeds_once_and_can_be_removed()
    {
        using var scope = api.Scope();
        var seeder = scope.ServiceProvider.GetRequiredService<DemoSeeder>();
        var real = await api.PostJobAsync(Sample.Job());

        var written = await seeder.SeedAsync();
        Assert.True(written > 50);
        Assert.Equal(0, await seeder.SeedAsync());

        var demo = await api.GetAsync<PagedResponse<JobSummary>>("api/jobs?q=demo&pageSize=200");
        Assert.Equal(written, demo.TotalCount);
        Assert.All(demo.Items, j => Assert.True(j.IsDemo));
        Assert.All(demo.Items, j => Assert.StartsWith("DEMO-", j.Station));
        Assert.All(demo.Items, j => Assert.All(j.Printers, p => Assert.StartsWith("Demo ", p)));

        var stats = await api.GetAsync<StatsSummary>("api/stats/summary?q=demo");
        Assert.True(stats.Failed > 0);
        Assert.True(stats.ByCarrier.Count >= 5);

        Assert.Equal(written, await seeder.ClearAsync());
        var left = await api.GetAsync<PagedResponse<JobSummary>>("api/jobs");
        Assert.Equal([real.Id], left.Items.Select(j => j.Id));
        Assert.Equal(["Test Thermal"], (await api.GetAsync<List<PrinterDto>>("api/printers")).Select(p => p.Name));
    }
}
