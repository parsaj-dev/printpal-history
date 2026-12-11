using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PrintHistory.Api.Auth;
using PrintHistory.Api.Data;
using PrintHistory.Api.Ingest;
using PrintHistory.Contracts;

namespace PrintHistory.Api.Controllers;

[ApiController]
[Route("api/jobs")]
public sealed class JobsController(PrintHistoryDbContext db) : ControllerBase
{
    /// <summary>Browse print jobs, newest first unless asked otherwise.</summary>
    [HttpGet]
    public async Task<PagedResponse<JobSummary>> List([FromQuery] JobFilter filter, CancellationToken ct)
    {
        var jobs = db.Jobs.AsNoTracking().Apply(filter);
        if (filter.Status is { } status) jobs = jobs.Where(j => j.Status == status);

        var total = await jobs.CountAsync(ct);
        jobs = filter.Sort == SortOrder.Oldest
            ? jobs.OrderBy(j => j.SubmittedAt).ThenBy(j => j.Id)
            : jobs.OrderByDescending(j => j.SubmittedAt).ThenByDescending(j => j.Id);

        return await jobs
            .Select(j => new JobSummary(
                j.Id, j.Station, j.SourceName, j.SubmittedAt, j.Status, j.IsDemo,
                j.Labels.Count,
                j.Labels.Count(l => l.Status == LabelStatus.Failed),
                j.Labels.Select(l => l.Carrier).Distinct().OrderBy(c => c).ToList(),
                j.Labels.Select(l => l.Printer.Name).Distinct().OrderBy(n => n).ToList()))
            .AsSplitQuery()
            .ToPageAsync(total, filter, ct);
    }

    /// <summary>One job with every label it printed.</summary>
    [HttpGet("{id:long}")]
    [ProducesResponseType<JobDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobDetail>> Get(long id, CancellationToken ct)
    {
        var job = await db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id, ct);
        if (job is null) return NotFound();

        var labels = await db.Labels.AsNoTracking()
            .Where(l => l.JobId == id)
            .OrderBy(l => l.PageIndex).ThenBy(l => l.RegionIndex).ThenBy(l => l.Id)
            .ToDto()
            .ToListAsync(ct);

        return new JobDetail(job.Id, job.Station, job.ClientJobId, job.SourceName,
            job.SubmittedAt, job.ReceivedAt, job.Status, job.IsDemo, labels);
    }

    /// <summary>
    /// Record a finished job. Needs the ingest key in X-Api-Key. Sending the same station and
    /// clientJobId twice returns the stored job with 200 instead of creating another.
    /// </summary>
    [HttpPost]
    [Authorize(AuthenticationSchemes = ApiKeyOptions.Scheme)]
    [RequestSizeLimit(32 * 1024 * 1024)]
    [ProducesResponseType<JobDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<JobDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<JobDetail>> Create(
        [FromBody] CreateJobRequest request, [FromServices] JobIngestService ingest, CancellationToken ct)
    {
        IngestResult result;
        try
        {
            result = await ingest.IngestAsync(request, ct);
        }
        catch (IngestValidationException ex)
        {
            ModelState.AddModelError(ex.Field, ex.Message);
            return ValidationProblem(ModelState);
        }

        var detail = (await Get(result.JobId, ct)).Value!;
        return result.Created
            ? CreatedAtAction(nameof(Get), new { id = result.JobId }, detail)
            : Ok(detail);
    }
}
