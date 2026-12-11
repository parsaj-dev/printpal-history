using Microsoft.EntityFrameworkCore;
using PrintHistory.Api.Data;
using PrintHistory.Contracts;

namespace PrintHistory.Api.Demo;

/// <summary>
/// Fills an empty database with made-up print history so the API and the web app have
/// something to show. Every job it writes has IsDemo = true, a station and printers whose
/// names start with "Demo", and tracking numbers that are random digits, not real shipments.
/// The same seed always produces the same jobs, spread over the days before "today".
/// </summary>
public sealed class DemoSeeder(PrintHistoryDbContext db, TimeProvider clock)
{
    public const int Days = 45;
    private const int Seed = 20261211;

    private static readonly string[] Stations = ["DEMO-FRONT-DESK", "DEMO-BACK-ROOM"];
    private const string LabelPrinter = "Demo Thermal 4x6";
    private const string DocTabPrinter = "Demo Thermal 4x6.75 (doc-tab)";
    private const string DocumentPrinter = "Demo Office Laser";

    private static readonly (string Carrier, int Weight)[] Carriers =
    [
        ("Canada Post", 30), ("UPS", 24), ("FedEx", 18), ("Purolator", 12), ("USPS", 8), ("DHL", 5), ("Unknown", 3),
    ];

    private static readonly string[] Errors =
    [
        "The printer is offline.",
        "The printer is out of labels.",
        "The print spooler did not accept the job.",
    ];

    /// <summary>Returns how many jobs were written; 0 when demo data is already there.</summary>
    public async Task<int> SeedAsync(CancellationToken ct = default)
    {
        if (await db.Jobs.AnyAsync(j => j.IsDemo, ct)) return 0;

        var jobs = Build(clock.GetUtcNow().UtcDateTime);
        db.Jobs.AddRange(jobs);
        await db.SaveChangesAsync(ct);
        return jobs.Count;
    }

    /// <summary>Removes every demo job, and any printer left with nothing printed on it.</summary>
    public async Task<int> ClearAsync(CancellationToken ct = default)
    {
        var removed = await db.Jobs.Where(j => j.IsDemo).ExecuteDeleteAsync(ct);
        await db.Printers.Where(p => !p.Labels.Any()).ExecuteDeleteAsync(ct);
        return removed;
    }

    /// <summary>
    /// Demo dates are counted back from the day of seeding, so a demo left running drifts into
    /// the past. This rebuilds it when today's demo would differ from what is stored. It does
    /// nothing when there is no demo data, and never touches a job that is not demo data.
    /// Returns how many jobs were written; 0 when the stored demo is current.
    /// </summary>
    public async Task<int> RefreshIfStaleAsync(CancellationToken ct = default)
    {
        var stored = await db.Jobs.Where(j => j.IsDemo).MaxAsync(j => (DateTime?)j.SubmittedAt, ct);
        if (stored is null) return 0;

        var now = clock.GetUtcNow().UtcDateTime;
        if (stored == Build(now).Max(j => j.SubmittedAt)) return 0;

        // One transaction, so a reader sees the old demo or the new one, never the gap between.
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await ClearAsync(ct);
            var jobs = Build(now);
            db.Jobs.AddRange(jobs);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return jobs.Count;
        });
    }

    internal static List<PrintJob> Build(DateTime nowUtc)
    {
        var rng = new Random(Seed);
        var today = nowUtc.Date;
        var printers = new Dictionary<string, Printer>();
        var jobs = new List<PrintJob>();
        var order = 10_400;

        for (var back = Days; back >= 1; back--)
        {
            var day = today.AddDays(-back);
            var weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var count = weekend ? rng.Next(0, 3) : rng.Next(2, 8);
            var minutes = Enumerable.Range(0, count).Select(_ => rng.Next(16 * 60, 25 * 60)).Order().ToList();

            foreach (var minute in minutes)
            {
                var at = day.AddMinutes(minute).AddSeconds(rng.Next(60));
                var batch = rng.Next(100) < 12;
                var job = new PrintJob
                {
                    Station = Stations[rng.Next(100) < 70 ? 0 : 1],
                    ClientJobId = $"demo-{jobs.Count + 1:D5}",
                    SourceName = batch ? $"demo-batch-{at:yyyyMMdd}-{rng.Next(1, 9)}.pdf" : $"demo-order-{++order}.pdf",
                    SubmittedAt = at,
                    ReceivedAt = at.AddSeconds(2),
                    IsDemo = true,
                };

                var labelCount = batch ? rng.Next(3, 7) : 1;
                for (var page = 0; page < labelCount; page++)
                    job.Labels.Add(ShippingLabel(rng, printers, at, page));
                if (!batch && rng.Next(100) < 30)
                    job.Labels.Add(PackingSlip(rng, printers, at, labelCount));

                var failed = job.Labels.Count(l => l.Status == LabelStatus.Failed);
                job.Status = failed == 0 ? JobStatus.Completed
                    : failed == job.Labels.Count ? JobStatus.Failed
                    : JobStatus.PartiallyFailed;
                jobs.Add(job);
            }
        }
        return jobs;
    }

    private static Label ShippingLabel(Random rng, Dictionary<string, Printer> printers, DateTime at, int page)
    {
        var carrier = PickCarrier(rng);
        var docTab = carrier == "FedEx";
        var failed = rng.Next(100) < 7;
        return new Label
        {
            Printer = PrinterFor(printers, docTab ? DocTabPrinter : LabelPrinter, at),
            PageIndex = page,
            Kind = LabelKind.Label,
            Carrier = carrier,
            Tracking = carrier == "Unknown" ? null : Tracking(rng, carrier),
            Copies = 1,
            WidthPx = 1200,
            HeightPx = docTab ? 2025 : 1800,
            Dpi = 300,
            Status = failed ? LabelStatus.Failed : LabelStatus.Printed,
            Error = failed ? Errors[rng.Next(Errors.Length)] : null,
            HasThumbnail = true,
            Thumbnail = new LabelThumbnail { Png = DemoLabelImage.Render(rng.Next()) },
        };
    }

    private static Label PackingSlip(Random rng, Dictionary<string, Printer> printers, DateTime at, int page) => new()
    {
        Printer = PrinterFor(printers, DocumentPrinter, at),
        PageIndex = page,
        Kind = LabelKind.Document,
        Carrier = "Unknown",
        Copies = rng.Next(100) < 20 ? 2 : 1,
        WidthPx = 2550,
        HeightPx = 3300,
        Dpi = 300,
        Status = LabelStatus.Printed,
    };

    private static Printer PrinterFor(Dictionary<string, Printer> printers, string name, DateTime at)
    {
        if (!printers.TryGetValue(name, out var printer))
            printers[name] = printer = new Printer { Name = name, FirstSeenAt = at, LastSeenAt = at };
        printer.LastSeenAt = at;
        return printer;
    }

    private static string PickCarrier(Random rng)
    {
        var roll = rng.Next(Carriers.Sum(c => c.Weight));
        foreach (var (carrier, weight) in Carriers)
        {
            if (roll < weight) return carrier;
            roll -= weight;
        }
        return "Unknown";
    }

    /// <summary>Right length and shape for the carrier, random digits, no valid check digit on purpose.</summary>
    private static string Tracking(Random rng, string carrier) => carrier switch
    {
        "UPS" => "1ZDEMO" + Digits(rng, 12),
        "FedEx" => "0000" + Digits(rng, 8),
        "Canada Post" => "0000" + Digits(rng, 12),
        "Purolator" => "DEM" + Digits(rng, 9),
        "USPS" => "0000" + Digits(rng, 18),
        _ => "0000" + Digits(rng, 6),
    };

    private static string Digits(Random rng, int n) =>
        string.Concat(Enumerable.Range(0, n).Select(_ => (char)('0' + rng.Next(10))));
}
