using System.Net;
using PrintHistory.Contracts;

namespace PrintHistory.Tests;

[Collection(ApiCollection.Name)]
public sealed class BrowseTests(ApiFixture api) : IAsyncLifetime
{
    private JobDetail _ups = null!, _mixed = null!, _failed = null!;

    // Three jobs on three days, two stations, three printers.
    public async Task InitializeAsync()
    {
        await api.ResetAsync();
        _ups = await api.PostJobAsync(Sample.Job("ups-order-1.pdf", "FRONT", at: Sample.Noon, labels:
            Sample.Label("UPS", "1Z999AA10123456784", "Thermal A")));
        _mixed = await api.PostJobAsync(Sample.Job("batch-monday.pdf", "FRONT", at: Sample.Noon.AddDays(1), labels:
        [
            Sample.Label("FedEx", "794644790132", "Thermal B", page: 0),
            Sample.Label("Canada Post", "7023210039414604", "Thermal A", page: 1, copies: 2),
            Sample.Label("Unknown", null, "Office Laser", page: 2, kind: LabelKind.Document),
        ]));
        _failed = await api.PostJobAsync(Sample.Job("returns.pdf", "BACK", at: Sample.Noon.AddDays(2), labels:
            Sample.Label("FedEx", "794644790999", "Thermal B", status: LabelStatus.Failed, error: "The printer is offline.", copies: 5)));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<long[]> JobIds(string query) =>
        (await api.GetAsync<PagedResponse<JobSummary>>($"api/jobs?{query}")).Items.Select(j => j.Id).ToArray();

    private async Task<string[]> Trackings(string query) =>
        (await api.GetAsync<PagedResponse<LabelDto>>($"api/labels?{query}")).Items.Select(l => l.Tracking ?? "(none)").ToArray();

    [Fact]
    public async Task Jobs_list_newest_first_with_a_summary_of_each()
    {
        var page = await api.GetAsync<PagedResponse<JobSummary>>("api/jobs");

        Assert.Equal(3, page.TotalCount);
        Assert.Equal([_failed.Id, _mixed.Id, _ups.Id], page.Items.Select(j => j.Id));
        var mixed = page.Items[1];
        Assert.Equal(3, mixed.LabelCount);
        Assert.Equal(0, mixed.FailedCount);
        Assert.Equal(["Canada Post", "FedEx", "Unknown"], mixed.Carriers);
        Assert.Equal(["Office Laser", "Thermal A", "Thermal B"], mixed.Printers);
        Assert.Equal(1, page.Items[0].FailedCount);
    }

    [Fact]
    public async Task Jobs_page_and_sort()
    {
        var first = await api.GetAsync<PagedResponse<JobSummary>>("api/jobs?pageSize=2&sort=Oldest");
        var second = await api.GetAsync<PagedResponse<JobSummary>>("api/jobs?pageSize=2&page=2&sort=Oldest");

        Assert.Equal([_ups.Id, _mixed.Id], first.Items.Select(j => j.Id));
        Assert.Equal([_failed.Id], second.Items.Select(j => j.Id));
        Assert.Equal(3, second.TotalCount);
        Assert.Equal(2, second.TotalPages);
    }

    [Fact]
    public async Task Jobs_filter_by_search_status_carrier_printer_station_kind_and_date()
    {
        var thermalB = (await api.GetAsync<FacetsResponse>("api/facets")).Printers.Single(p => p.Name == "Thermal B").Id;

        Assert.Equal([_mixed.Id], await JobIds("q=7023210039"));          // part of a tracking number
        Assert.Equal([_mixed.Id], await JobIds("q=monday"));              // part of the source name
        Assert.Equal([_failed.Id], await JobIds("q=back"));               // station, any case
        Assert.Equal([_mixed.Id], await JobIds("q=laser"));               // printer name
        Assert.Equal([_failed.Id], await JobIds("status=Failed"));
        Assert.Equal([_failed.Id, _mixed.Id], await JobIds("carrier=FedEx"));
        Assert.Equal([_failed.Id, _mixed.Id], await JobIds($"printerId={thermalB}"));
        Assert.Equal([_mixed.Id, _ups.Id], await JobIds("station=FRONT"));
        Assert.Equal([_mixed.Id], await JobIds("kind=Document"));
        Assert.Equal([_mixed.Id], await JobIds("from=2026-11-21T00:00:00Z&to=2026-11-22T00:00:00Z"));
        Assert.Equal([_mixed.Id], await JobIds("carrier=FedEx&station=FRONT"));
        Assert.Empty(await JobIds("q=no-such-thing"));
    }

    [Fact]
    public async Task A_search_term_is_matched_literally()
    {
        // LIKE wildcards in the search box must not act as wildcards.
        Assert.Empty(await JobIds("q=%25"));
        Assert.Empty(await JobIds("q=_"));
        Assert.Empty(await JobIds("q=%27%20OR%201%3D1%20--"));
    }

    [Fact]
    public async Task Labels_list_across_jobs_and_filter()
    {
        var all = await api.GetAsync<PagedResponse<LabelDto>>("api/labels");
        Assert.Equal(5, all.TotalCount);
        Assert.Equal("returns.pdf", all.Items[0].SourceName);

        Assert.Equal(["794644790999", "794644790132"], await Trackings("carrier=FedEx"));
        Assert.Equal(["794644790999"], await Trackings("status=Failed"));
        Assert.Equal(["1Z999AA10123456784"], await Trackings("q=1z999"));
        Assert.Equal(["(none)"], await Trackings("kind=Document"));
        Assert.Equal(["1Z999AA10123456784"], await Trackings("to=2026-11-21T00:00:00Z"));

        var one = await api.GetAsync<LabelDto>($"api/labels/{_ups.Labels[0].Id}");
        Assert.Equal(_ups.Id, one.JobId);
        Assert.Equal("Thermal A", one.Printer.Name);
    }

    [Fact]
    public async Task Facets_list_what_can_be_filtered_on()
    {
        var facets = await api.GetAsync<FacetsResponse>("api/facets");

        Assert.Equal(["Canada Post", "FedEx", "Unknown", "UPS"], facets.Carriers);
        Assert.Equal(["BACK", "FRONT"], facets.Stations);
        Assert.Equal(["Office Laser", "Thermal A", "Thermal B"], facets.Printers.Select(p => p.Name));
    }

    [Fact]
    public async Task Printers_carry_their_totals()
    {
        var printers = await api.GetAsync<List<PrinterDto>>("api/printers");
        var b = printers.Single(p => p.Name == "Thermal B");

        Assert.Equal(2, b.LabelCount);
        Assert.Equal(1, b.FailedCount);
        Assert.Equal(b, await api.GetAsync<PrinterDto>($"api/printers/{b.Id}"));
    }

    [Fact]
    public async Task Stats_count_labels_jobs_and_copies()
    {
        var stats = await api.GetAsync<StatsSummary>("api/stats/summary");

        Assert.Equal(3, stats.Jobs);
        Assert.Equal(5, stats.Labels);
        Assert.Equal(4, stats.Printed);
        Assert.Equal(1, stats.Failed);
        Assert.Equal(5, stats.Copies); // 1 + 1 + 2 + 1; the failed label's five copies never printed
        Assert.Equal([new NamedCount("FedEx", 2), new NamedCount("Canada Post", 1), new NamedCount("Unknown", 1), new NamedCount("UPS", 1)], stats.ByCarrier);
        Assert.Equal(new NamedCount("Thermal A", 2), stats.ByPrinter[0]);
        Assert.Equal(
            [new DayCount(new(2026, 11, 20), 1, 0), new DayCount(new(2026, 11, 21), 3, 0), new DayCount(new(2026, 11, 22), 0, 1)],
            stats.ByDay);
    }

    [Fact]
    public async Task Stats_respect_filters_and_the_callers_time_zone()
    {
        var fedex = await api.GetAsync<StatsSummary>("api/stats/summary?carrier=FedEx");
        Assert.Equal(2, fedex.Labels);
        Assert.Equal(2, fedex.Jobs);

        // 19:00 UTC is already the next day at UTC+6.
        var shifted = await api.GetAsync<StatsSummary>("api/stats/summary?utcOffsetMinutes=360");
        Assert.Equal(new DateOnly(2026, 11, 21), shifted.ByDay[0].Date);

        var empty = await api.GetAsync<StatsSummary>("api/stats/summary?q=no-such-thing");
        Assert.Equal(0, empty.Labels);
        Assert.Empty(empty.ByDay);
    }

    [Fact]
    public async Task Out_of_range_paging_is_refused()
    {
        foreach (var url in new[] { "api/jobs?pageSize=0", "api/jobs?pageSize=100000", "api/labels?page=0", "api/jobs?status=Nope" })
            Assert.Equal(HttpStatusCode.BadRequest, (await api.Anonymous.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task The_api_describes_itself_and_reports_health()
    {
        var openApi = await (await api.Anonymous.GetAsync("openapi/v1.json")).Content.ReadAsStringAsync();
        Assert.Contains("/api/jobs", openApi);
        Assert.Contains("/api/stats/summary", openApi);

        Assert.Equal(HttpStatusCode.OK, (await api.Anonymous.GetAsync("health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.Anonymous.GetAsync("health/ready")).StatusCode);
    }
}
