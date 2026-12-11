using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PrintHistory.Api.Data;
using PrintHistory.Contracts;

namespace PrintHistory.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class StatsController(PrintHistoryDbContext db) : ControllerBase
{
    /// <summary>The values the filter controls can offer: carriers, stations and printers seen so far.</summary>
    [HttpGet("facets")]
    public async Task<FacetsResponse> Facets(CancellationToken ct)
    {
        var carriers = await db.Labels.Select(l => l.Carrier).Distinct().OrderBy(c => c).ToListAsync(ct);
        var stations = await db.Jobs.Select(j => j.Station).Distinct().OrderBy(s => s).ToListAsync(ct);
        var printers = await db.Printers.OrderBy(p => p.Name).Select(p => new PrinterRef(p.Id, p.Name)).ToListAsync(ct);
        return new FacetsResponse(carriers, stations, printers);
    }

    /// <summary>Counts for the labels matching the filters: totals, by carrier, by printer and by day.</summary>
    [HttpGet("stats/summary")]
    public async Task<StatsSummary> Summary([FromQuery] StatsFilter filter, CancellationToken ct)
    {
        var labels = db.Labels.AsNoTracking().Apply(filter);
        var offset = filter.UtcOffsetMinutes;

        var totals = await labels
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Labels = g.Count(),
                Failed = g.Count(l => l.Status == LabelStatus.Failed),
                Copies = g.Sum(l => l.Status == LabelStatus.Printed ? l.Copies : 0),
                Jobs = g.Select(l => l.JobId).Distinct().Count(),
            })
            .FirstOrDefaultAsync(ct);

        var byCarrier = await labels
            .GroupBy(l => l.Carrier)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => new NamedCount(g.Key, g.Count()))
            .ToListAsync(ct);

        var byPrinter = await labels
            .GroupBy(l => l.Printer.Name)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => new NamedCount(g.Key, g.Count()))
            .ToListAsync(ct);

        var byDay = await labels
            .GroupBy(l => l.Job.SubmittedAt.AddMinutes(offset).Date)
            .Select(g => new
            {
                Day = g.Key,
                Printed = g.Count(l => l.Status == LabelStatus.Printed),
                Failed = g.Count(l => l.Status == LabelStatus.Failed),
            })
            .OrderBy(d => d.Day)
            .ToListAsync(ct);

        return new StatsSummary(
            filter.From?.UtcDateTime, filter.To?.UtcDateTime,
            totals?.Jobs ?? 0, totals?.Labels ?? 0,
            (totals?.Labels ?? 0) - (totals?.Failed ?? 0), totals?.Failed ?? 0, totals?.Copies ?? 0,
            byCarrier, byPrinter,
            byDay.Select(d => new DayCount(DateOnly.FromDateTime(d.Day), d.Printed, d.Failed)).ToList());
    }
}
