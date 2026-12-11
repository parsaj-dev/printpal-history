using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using PrintHistory.Api.Data;
using PrintHistory.Contracts;

namespace PrintHistory.Api.Controllers;

/// <summary>Filters shared by the label list, the job list and the stats.</summary>
public class HistoryFilter
{
    /// <summary>Free text: matches tracking number, source name, station or printer name.</summary>
    [StringLength(200)]
    public string? Q { get; set; }

    [StringLength(Limits.Carrier)]
    public string? Carrier { get; set; }

    public int? PrinterId { get; set; }

    [StringLength(Limits.Station)]
    public string? Station { get; set; }

    public LabelKind? Kind { get; set; }

    /// <summary>Printed at or after this instant.</summary>
    public DateTimeOffset? From { get; set; }

    /// <summary>Printed before this instant.</summary>
    public DateTimeOffset? To { get; set; }
}

public class PagedHistoryFilter : HistoryFilter
{
    [Range(1, 1_000_000)]
    public int Page { get; set; } = 1;

    [Range(1, Limits.MaxPageSize)]
    public int PageSize { get; set; } = 25;

    public SortOrder Sort { get; set; } = SortOrder.Newest;
}

public sealed class LabelFilter : PagedHistoryFilter
{
    public LabelStatus? Status { get; set; }
}

public sealed class JobFilter : PagedHistoryFilter
{
    public JobStatus? Status { get; set; }
}

public sealed class StatsFilter : HistoryFilter
{
    /// <summary>Minutes east of UTC used to cut days, for example -420 for Calgary in winter.</summary>
    [Range(-14 * 60, 14 * 60)]
    public int UtcOffsetMinutes { get; set; }
}

internal static class QueryExtensions
{
    public static IQueryable<Label> Apply(this IQueryable<Label> labels, HistoryFilter f)
    {
        if (!string.IsNullOrWhiteSpace(f.Q))
        {
            var q = f.Q.Trim();
            labels = labels.Where(l =>
                (l.Tracking != null && l.Tracking.Contains(q))
                || l.Job.SourceName.Contains(q)
                || l.Job.Station.Contains(q)
                || l.Printer.Name.Contains(q));
        }
        if (!string.IsNullOrWhiteSpace(f.Carrier)) labels = labels.Where(l => l.Carrier == f.Carrier);
        if (f.PrinterId is { } printerId) labels = labels.Where(l => l.PrinterId == printerId);
        if (!string.IsNullOrWhiteSpace(f.Station)) labels = labels.Where(l => l.Job.Station == f.Station);
        if (f.Kind is { } kind) labels = labels.Where(l => l.Kind == kind);
        if (f.From is { } from) labels = labels.Where(l => l.Job.SubmittedAt >= from.UtcDateTime);
        if (f.To is { } to) labels = labels.Where(l => l.Job.SubmittedAt < to.UtcDateTime);
        return labels;
    }

    public static IQueryable<PrintJob> Apply(this IQueryable<PrintJob> jobs, HistoryFilter f)
    {
        if (!string.IsNullOrWhiteSpace(f.Q))
        {
            var q = f.Q.Trim();
            jobs = jobs.Where(j =>
                j.SourceName.Contains(q)
                || j.Station.Contains(q)
                || j.Labels.Any(l => (l.Tracking != null && l.Tracking.Contains(q)) || l.Printer.Name.Contains(q)));
        }
        if (!string.IsNullOrWhiteSpace(f.Carrier)) jobs = jobs.Where(j => j.Labels.Any(l => l.Carrier == f.Carrier));
        if (f.PrinterId is { } printerId) jobs = jobs.Where(j => j.Labels.Any(l => l.PrinterId == printerId));
        if (!string.IsNullOrWhiteSpace(f.Station)) jobs = jobs.Where(j => j.Station == f.Station);
        if (f.Kind is { } kind) jobs = jobs.Where(j => j.Labels.Any(l => l.Kind == kind));
        if (f.From is { } from) jobs = jobs.Where(j => j.SubmittedAt >= from.UtcDateTime);
        if (f.To is { } to) jobs = jobs.Where(j => j.SubmittedAt < to.UtcDateTime);
        return jobs;
    }

    public static IQueryable<LabelDto> ToDto(this IQueryable<Label> labels) =>
        labels.Select(l => new LabelDto(
            l.Id, l.JobId, l.Job.SourceName, l.Job.Station, l.Job.SubmittedAt, l.Job.IsDemo,
            l.PageIndex, l.RegionIndex, l.Kind, l.Carrier, l.Tracking,
            new PrinterRef(l.PrinterId, l.Printer.Name),
            l.Copies, l.WidthPx, l.HeightPx, l.Dpi, l.Status, l.Error, l.HasThumbnail));

    public static async Task<PagedResponse<T>> ToPageAsync<T>(
        this IQueryable<T> ordered, int totalCount, PagedHistoryFilter page, CancellationToken ct)
    {
        var items = await ordered.Skip((page.Page - 1) * page.PageSize).Take(page.PageSize).ToListAsync(ct);
        return new PagedResponse<T>(items, page.Page, page.PageSize, totalCount);
    }
}
