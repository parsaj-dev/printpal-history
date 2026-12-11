using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using PrintHistory.Contracts;

namespace PrintHistory.Importer;

public sealed record ImportSummary(int Created, int AlreadyThere, int Failed);

/// <summary>Posts grouped jobs to the API. Safe to run again: jobs already stored come back as 200.</summary>
public sealed class ImportRunner(HttpClient http, TextWriter log)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public async Task<ImportSummary> RunAsync(IReadOnlyList<CreateJobRequest> jobs, CancellationToken ct = default)
    {
        int created = 0, existing = 0, failed = 0;
        foreach (var job in jobs)
        {
            using var response = await http.PostAsJsonAsync("api/jobs", job, Json, ct);
            switch (response.StatusCode)
            {
                case HttpStatusCode.Created:
                    created++;
                    break;
                case HttpStatusCode.OK:
                    existing++;
                    break;
                case HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden:
                    throw new InvalidOperationException("The API refused the key. Check --key or PRINTHISTORY_API_KEY.");
                default:
                    failed++;
                    var body = await response.Content.ReadAsStringAsync(ct);
                    log.WriteLine($"  {job.ClientJobId} ({job.SourceName}): {(int)response.StatusCode} {Shorten(body)}");
                    break;
            }
        }
        return new ImportSummary(created, existing, failed);
    }

    private static string Shorten(string s) => s.Length <= 300 ? s : s[..300] + "...";
}
