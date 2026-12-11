using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PrintHistory.Api.Demo;
using PrintHistory.Contracts;
using PrintHistory.Importer;

namespace PrintHistory.Tests;

/// <summary>Builds a history.db with the desktop app's own schema (PrintPal's history.py).</summary>
internal sealed class PrintPalHistoryFile : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"printpal-history-{Guid.NewGuid():N}.db");

    public PrintPalHistoryFile()
    {
        Exec("""
            CREATE TABLE IF NOT EXISTS prints (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                created_at REAL NOT NULL,
                source_name TEXT,
                carrier TEXT,
                tracking TEXT,
                kind TEXT,
                copies INTEGER,
                printer TEXT,
                page_index INTEGER,
                region_index INTEGER,
                width_px INTEGER,
                height_px INTEGER,
                dpi INTEGER,
                image_name TEXT,
                thumb_png BLOB
            )
            """);
    }

    public void Add(double createdAt, string source, string carrier = "UPS", string? tracking = "1Z999AA10123456784",
        string kind = "label", string printer = "DYMO 4XL", int page = 0, byte[]? thumb = null) =>
        Exec("""
            INSERT INTO prints (created_at, source_name, carrier, tracking, kind, copies, printer,
                page_index, region_index, width_px, height_px, dpi, image_name, thumb_png)
            VALUES ($at, $source, $carrier, $tracking, $kind, 1, $printer, $page, 0, 1200, 1800, 300, 'x.png', $thumb)
            """,
            ("$at", createdAt), ("$source", source), ("$carrier", carrier), ("$tracking", (object?)tracking ?? DBNull.Value),
            ("$kind", kind), ("$printer", printer), ("$page", page), ("$thumb", (object?)thumb ?? DBNull.Value));

    private void Exec(string sql, params (string Name, object Value)[] parameters)
    {
        using var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path, Pooling = false }.ToString());
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in parameters) cmd.Parameters.AddWithValue(name, value);
        cmd.ExecuteNonQuery();
    }

    public void Dispose() => File.Delete(Path);
}

public sealed class JobGrouperTests
{
    private const double T0 = 1_797_000_000; // an arbitrary moment, epoch seconds
    private static readonly DateTimeOffset Later = DateTimeOffset.FromUnixTimeSeconds((long)T0).AddDays(1);

    private static HistoryRow Row(long id, double at, string source = "orders.pdf", string kind = "label", string? tracking = "T") =>
        new(id, at, source, "UPS", tracking, kind, 1, "DYMO 4XL", (int)id, 0, 1200, 1800, 300, null);

    [Fact]
    public void Pages_of_one_document_printed_together_are_one_job()
    {
        var jobs = JobGrouper.Group([Row(1, T0), Row(2, T0 + 3), Row(3, T0 + 7)], "PC", Later);

        var job = Assert.Single(jobs);
        Assert.Equal(3, job.Labels.Count);
        Assert.Equal("printpal-1", job.ClientJobId);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds((long)T0), job.SubmittedAt);
        Assert.Equal("PC", job.Station);
    }

    [Fact]
    public void A_long_pause_or_another_document_starts_a_new_job()
    {
        var jobs = JobGrouper.Group(
            [Row(1, T0), Row(2, T0 + 5, "other.pdf"), Row(3, T0 + 10), Row(4, T0 + 10 + 121)], "PC", Later);

        Assert.Equal(["printpal-1", "printpal-2", "printpal-4"], jobs.Select(j => j.ClientJobId));
        Assert.Equal([2, 1, 1], jobs.Select(j => j.Labels.Count));
    }

    [Fact]
    public void A_job_that_may_still_be_printing_waits_for_the_next_run()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds((long)T0 + 1000);
        var jobs = JobGrouper.Group([Row(1, T0), Row(2, T0 + 990), Row(3, T0 + 995, "fresh.pdf")], "PC", now);

        Assert.Equal(["printpal-1"], jobs.Select(j => j.ClientJobId));
    }

    [Fact]
    public void Odd_rows_are_cleaned_up_to_fit_the_api()
    {
        var odd = new HistoryRow(9, T0, "  ", "", "  ", "document", 0, "", -1, -1, -5, -5, 0, [1, 2, 3]);

        var label = Assert.Single(Assert.Single(JobGrouper.Group([odd], "PC", Later)).Labels);
        Assert.Equal(LabelKind.Document, label.Kind);
        Assert.Equal("Unknown", label.Carrier);
        Assert.Null(label.Tracking);
        Assert.Equal("(default printer)", label.Printer);
        Assert.Equal(1, label.Copies);
        Assert.Equal((0, 0, 0, 0, 1), (label.PageIndex, label.RegionIndex, label.WidthPx, label.HeightPx, label.Dpi));
    }
}

[Collection(ApiCollection.Name)]
public sealed class ImportEndToEndTests(ApiFixture api) : IAsyncLifetime
{
    public Task InitializeAsync() => api.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_printpal_history_file_lands_in_sql_server_and_a_second_run_adds_nothing()
    {
        const double t0 = 1_797_000_000;
        var thumb = DemoLabelImage.Render(11);
        using var file = new PrintPalHistoryFile();
        file.Add(t0, "batch.pdf", "UPS", "1Z999AA10123456784", page: 0, thumb: thumb);
        file.Add(t0 + 4, "batch.pdf", "FedEx", "794644790132", page: 1, printer: "DYMO 4XL doc-tab");
        file.Add(t0 + 9, "batch.pdf", "Unknown", null, kind: "document", page: 2, printer: "Office Laser");
        file.Add(t0 + 600, "single.pdf", "Canada Post", "7023210039414604");

        var rows = HistoryDb.ReadAll(file.Path);
        var jobs = JobGrouper.Group(rows, "SHOP-PC", DateTimeOffset.FromUnixTimeSeconds((long)t0).AddDays(1));
        var runner = new ImportRunner(api.Writer, TextWriter.Null);

        Assert.Equal(new ImportSummary(Created: 2, AlreadyThere: 0, Failed: 0), await runner.RunAsync(jobs));
        Assert.Equal(new ImportSummary(Created: 0, AlreadyThere: 2, Failed: 0), await runner.RunAsync(jobs));

        var stored = await api.GetAsync<PagedResponse<JobSummary>>("api/jobs?station=SHOP-PC&sort=Oldest");
        Assert.Equal(["batch.pdf", "single.pdf"], stored.Items.Select(j => j.SourceName));
        Assert.Equal(3, stored.Items[0].LabelCount);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds((long)t0).UtcDateTime, stored.Items[0].SubmittedAt);
        Assert.All(stored.Items, j => Assert.False(j.IsDemo));

        var batch = await api.GetAsync<JobDetail>($"api/jobs/{stored.Items[0].Id}");
        Assert.Equal(["UPS", "FedEx", "Unknown"], batch.Labels.Select(l => l.Carrier));
        Assert.Equal(LabelKind.Document, batch.Labels[2].Kind);
        var png = await api.Anonymous.GetByteArrayAsync($"api/labels/{batch.Labels[0].Id}/thumbnail");
        Assert.Equal(thumb, png);
        Assert.Equal(4, await api.WithDbAsync(db => db.Labels.CountAsync()));
    }

    [Fact]
    public async Task A_wrong_key_stops_the_import()
    {
        var jobs = JobGrouper.Group([new HistoryRow(1, 1_797_000_000, "a.pdf", "UPS", "T", "label", 1, "P", 0, 0, 1, 1, 300, null)],
            "SHOP-PC", DateTimeOffset.UtcNow);

        await Assert.ThrowsAsync<InvalidOperationException>(() => new ImportRunner(api.Anonymous, TextWriter.Null).RunAsync(jobs));
    }
}
