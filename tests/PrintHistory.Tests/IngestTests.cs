using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PrintHistory.Api.Demo;
using PrintHistory.Contracts;

namespace PrintHistory.Tests;

[Collection(ApiCollection.Name)]
public sealed class IngestTests(ApiFixture api) : IAsyncLifetime
{
    public Task InitializeAsync() => api.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Writing_needs_the_key_and_reading_does_not()
    {
        var job = Sample.Job();

        var noKey = await api.Anonymous.PostAsJsonAsync("api/jobs", job, ApiFixture.Json);
        Assert.Equal(HttpStatusCode.Unauthorized, noKey.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/jobs") { Content = JsonContent.Create(job, options: ApiFixture.Json) };
        request.Headers.Add("X-Api-Key", "not-the-key");
        var wrongKey = await api.Anonymous.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongKey.StatusCode);

        var read = await api.Anonymous.GetAsync("api/jobs");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(0, await api.WithDbAsync(db => db.Jobs.CountAsync()));
    }

    [Fact]
    public async Task A_posted_job_is_stored_with_its_labels_and_printers()
    {
        var response = await api.Writer.PostAsJsonAsync("api/jobs", Sample.Job(labels:
        [
            Sample.Label(carrier: "UPS", tracking: "1Z999AA10123456784", printer: "Thermal A", page: 0),
            Sample.Label(carrier: "Unknown", tracking: null, printer: "Office Laser", page: 1, kind: LabelKind.Document, copies: 2),
        ]), ApiFixture.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<JobDetail>(ApiFixture.Json))!;
        Assert.EndsWith($"/api/jobs/{created.Id}", response.Headers.Location!.ToString());

        var job = await api.GetAsync<JobDetail>($"api/jobs/{created.Id}");
        Assert.Equal("orders.pdf", job.SourceName);
        Assert.Equal("TEST-PC", job.Station);
        Assert.Equal(Sample.Noon.UtcDateTime, job.SubmittedAt);
        Assert.Equal(DateTimeKind.Utc, job.SubmittedAt.Kind);
        Assert.Equal(JobStatus.Completed, job.Status);
        Assert.False(job.IsDemo);
        Assert.Equal(2, job.Labels.Count);
        Assert.Equal(["Thermal A", "Office Laser"], job.Labels.Select(l => l.Printer.Name));
        Assert.Equal(LabelKind.Document, job.Labels[1].Kind);
        Assert.Null(job.Labels[1].Tracking);

        var printers = await api.GetAsync<List<PrinterDto>>("api/printers");
        Assert.Equal(["Office Laser", "Thermal A"], printers.Select(p => p.Name));
        Assert.All(printers, p => Assert.Equal(1, p.LabelCount));
    }

    [Fact]
    public async Task A_printer_is_reused_and_its_seen_dates_widen()
    {
        await api.PostJobAsync(Sample.Job(at: Sample.Noon, labels: Sample.Label(printer: "Thermal A")));
        await api.PostJobAsync(Sample.Job(at: Sample.Noon.AddDays(2), labels: Sample.Label(printer: "thermal a")));
        await api.PostJobAsync(Sample.Job(at: Sample.Noon.AddDays(-3), labels: Sample.Label(printer: "Thermal A")));

        var printer = Assert.Single(await api.GetAsync<List<PrinterDto>>("api/printers"));
        Assert.Equal(3, printer.LabelCount);
        Assert.Equal(Sample.Noon.AddDays(-3).UtcDateTime, printer.FirstSeenAt);
        Assert.Equal(Sample.Noon.AddDays(2).UtcDateTime, printer.LastSeenAt);
    }

    [Fact]
    public async Task Job_status_comes_from_its_labels()
    {
        var failed = Sample.Label(status: LabelStatus.Failed, error: "The printer is offline.");
        var mixed = await api.PostJobAsync(Sample.Job(labels: [Sample.Label(), failed]));
        var allFailed = await api.PostJobAsync(Sample.Job(labels: [failed]));

        Assert.Equal(JobStatus.PartiallyFailed, mixed.Status);
        Assert.Equal(JobStatus.Failed, allFailed.Status);
        Assert.Equal("The printer is offline.", allFailed.Labels[0].Error);
        // An error on a label that printed is dropped.
        var printed = await api.PostJobAsync(Sample.Job(labels: Sample.Label(error: "ignored")));
        Assert.Null(printed.Labels[0].Error);
    }

    [Fact]
    public async Task The_same_client_job_id_is_stored_once()
    {
        var job = Sample.Job(clientJobId: "printpal-41");

        var first = await api.Writer.PostAsJsonAsync("api/jobs", job, ApiFixture.Json);
        var second = await api.Writer.PostAsJsonAsync("api/jobs", job, ApiFixture.Json);
        var otherStation = await api.Writer.PostAsJsonAsync("api/jobs", Sample.Job(station: "OTHER-PC", clientJobId: "printpal-41"), ApiFixture.Json);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otherStation.StatusCode);
        var a = await first.Content.ReadFromJsonAsync<JobDetail>(ApiFixture.Json);
        var b = await second.Content.ReadFromJsonAsync<JobDetail>(ApiFixture.Json);
        Assert.Equal(a!.Id, b!.Id);
        Assert.Equal(2, await api.WithDbAsync(db => db.Jobs.CountAsync()));
    }

    [Fact]
    public async Task Racing_posts_of_one_job_and_one_new_printer_store_one_of_each()
    {
        var job = Sample.Job(clientJobId: "printpal-race", labels: Sample.Label(printer: "Brand New Printer"));

        var responses = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => api.Writer.PostAsJsonAsync("api/jobs", job, ApiFixture.Json)));

        Assert.All(responses, r => Assert.True(r.IsSuccessStatusCode, r.StatusCode.ToString()));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, await api.WithDbAsync(db => db.Jobs.CountAsync()));
        Assert.Equal(1, await api.WithDbAsync(db => db.Printers.CountAsync()));
        Assert.Equal(1, await api.WithDbAsync(db => db.Labels.CountAsync()));
    }

    [Fact]
    public async Task Bad_input_is_refused_with_problem_details()
    {
        var noLabels = Sample.Job();
        noLabels.Labels.Clear();
        var notPng = Sample.Job(labels: Sample.Label(thumbnail: [1, 2, 3, 4, 5, 6, 7, 8, 9]));
        var future = Sample.Job(at: DateTimeOffset.UtcNow.AddDays(3));
        var noStation = Sample.Job(station: "");
        var zeroCopies = Sample.Job(labels: Sample.Label(copies: 0));

        foreach (var bad in new[] { noLabels, notPng, future, noStation, zeroCopies })
        {
            var response = await api.Writer.PostAsJsonAsync("api/jobs", bad, ApiFixture.Json);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
        Assert.Equal(0, await api.WithDbAsync(db => db.Jobs.CountAsync()));
    }

    [Theory]
    [InlineData("""{"station":"PC","sourceName":"a.pdf","submittedAt":"2026-11-20T19:00:00Z","labels":[null]}""")]
    [InlineData("""{"station":"PC","sourceName":"a.pdf","submittedAt":"2026-11-20T19:00:00Z","labels":[{"carrier":"UPS","printer":"P","status":99}]}""")]
    [InlineData("""{"station":"PC","sourceName":"a.pdf","submittedAt":"2026-11-20T19:00:00Z","labels":[{"carrier":"UPS","printer":"P","kind":7}]}""")]
    [InlineData("""{"station":"PC","sourceName":"a.pdf","submittedAt":"0001-01-01T00:00:00Z","labels":[{"carrier":"UPS","printer":"P"}]}""")]
    public async Task Malformed_labels_and_impossible_dates_are_refused(string json)
    {
        var response = await api.Writer.PostAsync("api/jobs", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await api.WithDbAsync(db => db.Jobs.CountAsync()));
        Assert.Equal(0, await api.WithDbAsync(db => db.Printers.CountAsync()));
    }

    [Fact]
    public async Task A_thumbnail_comes_back_byte_for_byte()
    {
        var png = DemoLabelImage.Render(7);
        var job = await api.PostJobAsync(Sample.Job(labels: [Sample.Label(thumbnail: png), Sample.Label(page: 1)]));

        Assert.True(job.Labels[0].HasThumbnail);
        Assert.False(job.Labels[1].HasThumbnail);

        var response = await api.Anonymous.GetAsync($"api/labels/{job.Labels[0].Id}/thumbnail");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("max-age", response.Headers.CacheControl?.ToString());
        Assert.Equal(png, await response.Content.ReadAsByteArrayAsync());

        var missing = await api.Anonymous.GetAsync($"api/labels/{job.Labels[1].Id}/thumbnail");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Unknown_ids_are_404()
    {
        foreach (var url in new[] { "api/jobs/999999", "api/labels/999999", "api/printers/999999" })
            Assert.Equal(HttpStatusCode.NotFound, (await api.Anonymous.GetAsync(url)).StatusCode);
    }
}
