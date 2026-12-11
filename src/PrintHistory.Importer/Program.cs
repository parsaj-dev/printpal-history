using PrintHistory.Importer;

// printhistory-import: sends PrintPal's local print history to the Print History API.
//
//   printhistory-import --api https://host/ [--db path/to/history.db] [--station NAME] [--key KEY] [--dry-run]
//
// The key can also come from PRINTHISTORY_API_KEY, which keeps it out of shell history.

string? Option(string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

if (args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine("""
        Sends PrintPal's local print history to the Print History API.

          --api URL        API base address (required unless --dry-run)
          --db PATH        history.db to read (default: %APPDATA%\PrintPal\history.db)
          --station NAME   name for this machine (default: the computer name)
          --key KEY        ingest key (or set PRINTHISTORY_API_KEY)
          --dry-run        show what would be sent, send nothing
        """);
    return 0;
}

var dbPath = Option("--db") ?? Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PrintPal", "history.db");
var station = Option("--station") ?? Environment.MachineName;
var dryRun = args.Contains("--dry-run");

List<HistoryRow> rows;
try
{
    rows = HistoryDb.ReadAll(dbPath);
}
catch (Exception ex) when (ex is FileNotFoundException or Microsoft.Data.Sqlite.SqliteException)
{
    Console.Error.WriteLine($"Could not read the history database: {ex.Message}");
    return 2;
}

var jobs = JobGrouper.Group(rows, station, DateTimeOffset.UtcNow);
Console.WriteLine($"{rows.Count} printed labels in {dbPath} -> {jobs.Count} jobs for station {station}");

if (dryRun)
{
    foreach (var job in jobs)
        Console.WriteLine($"  {job.SubmittedAt:u}  {job.Labels.Count,3} label(s)  {job.SourceName}");
    return 0;
}

var api = Option("--api");
var key = Option("--key") ?? Environment.GetEnvironmentVariable("PRINTHISTORY_API_KEY");
if (string.IsNullOrWhiteSpace(api) || string.IsNullOrWhiteSpace(key))
{
    Console.Error.WriteLine("Need --api and a key (--key or PRINTHISTORY_API_KEY). Use --dry-run to only look.");
    return 2;
}

using var http = new HttpClient { BaseAddress = new Uri(api.TrimEnd('/') + "/") };
http.DefaultRequestHeaders.Add("X-Api-Key", key);

try
{
    var summary = await new ImportRunner(http, Console.Error).RunAsync(jobs);
    Console.WriteLine($"Created {summary.Created}, already there {summary.AlreadyThere}, failed {summary.Failed}");
    return summary.Failed == 0 ? 0 : 1;
}
catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}
