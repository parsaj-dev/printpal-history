using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PrintHistory.Api.Data;
using PrintHistory.Contracts;

namespace PrintHistory.Api.Ingest;

public sealed record IngestResult(long JobId, bool Created);

public sealed class IngestValidationException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}

/// <summary>Stores one job with its labels, creating printers the first time they are seen.</summary>
public sealed class JobIngestService(PrintHistoryDbContext db, TimeProvider clock)
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromDays(1);
    // Keeps day arithmetic in the stats queries well inside what datetime2 can hold.
    private static readonly DateTime EarliestSubmittedAt = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private const int PrinterAttempts = 4;

    public async Task<IngestResult> IngestAsync(CreateJobRequest request, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var submittedAt = request.SubmittedAt!.Value.UtcDateTime;
        if (submittedAt > now + MaxClockSkew)
            throw new IngestValidationException(nameof(request.SubmittedAt), "SubmittedAt is in the future.");

        if (submittedAt < EarliestSubmittedAt)
            throw new IngestValidationException(nameof(request.SubmittedAt), "SubmittedAt is too far in the past.");

        for (var i = 0; i < request.Labels.Count; i++)
        {
            var label = request.Labels[i];
            if (label is null)
                throw new IngestValidationException($"Labels[{i}]", "A label is missing.");
            if (!Enum.IsDefined(label.Status))
                throw new IngestValidationException($"Labels[{i}].Status", "Unknown status.");
            if (!Enum.IsDefined(label.Kind))
                throw new IngestValidationException($"Labels[{i}].Kind", "Unknown kind.");
            var png = label.ThumbnailPng;
            if (png is { Length: > 0 } && !png.AsSpan().StartsWith(PngSignature))
                throw new IngestValidationException($"Labels[{i}].ThumbnailPng", "ThumbnailPng is not a PNG image.");
        }

        var station = request.Station.Trim();
        var clientJobId = string.IsNullOrWhiteSpace(request.ClientJobId) ? null : request.ClientJobId.Trim();

        if (await FindExistingAsync(station, clientJobId, ct) is { } existing)
            return new IngestResult(existing, Created: false);

        var printers = await ResolvePrintersAsync(request, submittedAt, ct);

        var job = new PrintJob
        {
            Station = station,
            ClientJobId = clientJobId,
            SourceName = request.SourceName.Trim(),
            SubmittedAt = submittedAt,
            ReceivedAt = now,
            Status = StatusOf(request.Labels),
            IsDemo = false,
        };
        foreach (var l in request.Labels)
        {
            var failed = l.Status == LabelStatus.Failed;
            var hasThumb = l.ThumbnailPng is { Length: > 0 };
            job.Labels.Add(new Label
            {
                Printer = printers[l.Printer.Trim()],
                PageIndex = l.PageIndex,
                RegionIndex = l.RegionIndex,
                Kind = l.Kind,
                Carrier = l.Carrier.Trim(),
                Tracking = string.IsNullOrWhiteSpace(l.Tracking) ? null : l.Tracking.Trim(),
                Copies = l.Copies,
                WidthPx = l.WidthPx,
                HeightPx = l.HeightPx,
                Dpi = l.Dpi,
                Status = l.Status,
                Error = failed && !string.IsNullOrWhiteSpace(l.Error) ? l.Error.Trim() : null,
                HasThumbnail = hasThumb,
                Thumbnail = hasThumb ? new LabelThumbnail { Png = l.ThumbnailPng! } : null,
            });
        }

        db.Jobs.Add(job);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex) && clientJobId is not null)
        {
            // Another request stored the same station and client id first; hand back that one.
            db.ChangeTracker.Clear();
            if (await FindExistingAsync(station, clientJobId, ct) is { } winner)
                return new IngestResult(winner, Created: false);
            throw;
        }
        return new IngestResult(job.Id, Created: true);
    }

    public static JobStatus StatusOf(IReadOnlyCollection<CreateLabelRequest> labels)
    {
        var failed = labels.Count(l => l.Status == LabelStatus.Failed);
        return failed == 0 ? JobStatus.Completed
            : failed == labels.Count ? JobStatus.Failed
            : JobStatus.PartiallyFailed;
    }

    private async Task<long?> FindExistingAsync(string station, string? clientJobId, CancellationToken ct)
    {
        if (clientJobId is null) return null;
        var id = await db.Jobs
            .Where(j => j.Station == station && j.ClientJobId == clientJobId)
            .Select(j => (long?)j.Id)
            .FirstOrDefaultAsync(ct);
        return id;
    }

    private async Task<Dictionary<string, Printer>> ResolvePrintersAsync(
        CreateJobRequest request, DateTime submittedAt, CancellationToken ct)
    {
        var names = request.Labels.Select(l => l.Printer.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        for (var attempt = 0; ; attempt++)
        {
            var known = await db.Printers.Where(p => names.Contains(p.Name)).ToListAsync(ct);
            var byName = known.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var name in names)
            {
                if (byName.TryGetValue(name, out var printer))
                {
                    if (submittedAt > printer.LastSeenAt) printer.LastSeenAt = submittedAt;
                    if (submittedAt < printer.FirstSeenAt) printer.FirstSeenAt = submittedAt;
                }
                else
                {
                    printer = new Printer { Name = name, FirstSeenAt = submittedAt, LastSeenAt = submittedAt };
                    db.Printers.Add(printer);
                    byName[name] = printer;
                }
            }
            try
            {
                await db.SaveChangesAsync(ct);
                return byName;
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex) && attempt < PrinterAttempts - 1)
            {
                // Another job introduced one of these printers first; read again and reuse its row.
                db.ChangeTracker.Clear();
            }
        }
    }

    // 2601: duplicate key in a unique index. 2627: unique constraint violation.
    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };
}
