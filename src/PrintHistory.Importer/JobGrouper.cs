using PrintHistory.Contracts;

namespace PrintHistory.Importer;

/// <summary>
/// The desktop app logs one row per printed label. Rows from the same source document printed
/// close together are one job here: a multi-page PDF sent to print becomes one job with many labels.
/// </summary>
public static class JobGrouper
{
    /// <summary>Longest pause between two labels of the same job.</summary>
    public static readonly TimeSpan Gap = TimeSpan.FromSeconds(120);

    /// <summary>
    /// Groups rows into jobs. A group whose last label is newer than <see cref="Gap"/> before
    /// <paramref name="now"/> may still be printing, so it is left for the next run.
    /// </summary>
    public static List<CreateJobRequest> Group(IEnumerable<HistoryRow> rows, string station, DateTimeOffset now)
    {
        var jobs = new List<CreateJobRequest>();
        var open = new Dictionary<string, (CreateJobRequest Job, double LastAt)>();

        foreach (var row in rows.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id))
        {
            var source = string.IsNullOrWhiteSpace(row.SourceName) ? "(untitled)" : Clip(row.SourceName.Trim(), Limits.SourceName);
            if (!open.TryGetValue(source, out var current)
                || row.CreatedAt - current.LastAt > Gap.TotalSeconds
                || current.Job.Labels.Count >= Limits.LabelsPerJob)
            {
                var job = new CreateJobRequest
                {
                    Station = station,
                    // The first row's id names the job, so a re-run finds the same job again.
                    ClientJobId = $"printpal-{row.Id}",
                    SourceName = source,
                    SubmittedAt = FromEpoch(row.CreatedAt),
                };
                jobs.Add(job);
                current = (job, row.CreatedAt);
            }
            current.Job.Labels.Add(ToLabel(row));
            open[source] = (current.Job, row.CreatedAt);
        }

        var cutoff = now - Gap;
        return jobs
            .Where(j => open[j.SourceName].Job != j || FromEpoch(open[j.SourceName].LastAt) <= cutoff)
            .ToList();
    }

    private static CreateLabelRequest ToLabel(HistoryRow row) => new()
    {
        PageIndex = Math.Max(0, row.PageIndex),
        RegionIndex = Math.Max(0, row.RegionIndex),
        Kind = string.Equals(row.Kind, "document", StringComparison.OrdinalIgnoreCase) ? LabelKind.Document : LabelKind.Label,
        Carrier = string.IsNullOrWhiteSpace(row.Carrier) ? "Unknown" : Clip(row.Carrier.Trim(), Limits.Carrier),
        Tracking = string.IsNullOrWhiteSpace(row.Tracking) ? null : Clip(row.Tracking.Trim(), Limits.Tracking),
        Printer = string.IsNullOrWhiteSpace(row.Printer) ? "(default printer)" : Clip(row.Printer.Trim(), Limits.PrinterName),
        Copies = Math.Clamp(row.Copies, 1, 1000),
        WidthPx = Math.Max(0, row.WidthPx),
        HeightPx = Math.Max(0, row.HeightPx),
        Dpi = Math.Clamp(row.Dpi, 1, 4800),
        // The desktop app only logs a label after it printed.
        Status = LabelStatus.Printed,
        ThumbnailPng = row.ThumbPng is { Length: > 0 and <= Limits.ThumbnailBytes } ? row.ThumbPng : null,
    };

    private static DateTimeOffset FromEpoch(double seconds) =>
        DateTimeOffset.FromUnixTimeMilliseconds((long)Math.Round(seconds * 1000));

    private static string Clip(string s, int max) => s.Length <= max ? s : s[..max];
}
