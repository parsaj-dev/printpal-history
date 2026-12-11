using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PrintHistory.Api.Data;
using PrintHistory.Contracts;

namespace PrintHistory.Api.Controllers;

[ApiController]
[Route("api/labels")]
public sealed class LabelsController(PrintHistoryDbContext db) : ControllerBase
{
    /// <summary>Browse printed labels across all jobs: search by tracking number, filter by carrier, printer, status or date.</summary>
    [HttpGet]
    public async Task<PagedResponse<LabelDto>> List([FromQuery] LabelFilter filter, CancellationToken ct)
    {
        var labels = db.Labels.AsNoTracking().Apply(filter);
        if (filter.Status is { } status) labels = labels.Where(l => l.Status == status);

        var total = await labels.CountAsync(ct);
        labels = filter.Sort == SortOrder.Oldest
            ? labels.OrderBy(l => l.Job.SubmittedAt).ThenBy(l => l.Id)
            : labels.OrderByDescending(l => l.Job.SubmittedAt).ThenByDescending(l => l.Id);

        return await labels.ToDto().ToPageAsync(total, filter, ct);
    }

    [HttpGet("{id:long}")]
    [ProducesResponseType<LabelDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LabelDto>> Get(long id, CancellationToken ct)
    {
        var label = await db.Labels.AsNoTracking().Where(l => l.Id == id).ToDto().FirstOrDefaultAsync(ct);
        return label is null ? NotFound() : label;
    }

    /// <summary>The label's preview image, when the client sent one.</summary>
    [HttpGet("{id:long}/thumbnail")]
    [Produces("image/png")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Thumbnail(long id, CancellationToken ct)
    {
        var png = await db.Thumbnails.AsNoTracking()
            .Where(t => t.LabelId == id).Select(t => t.Png).FirstOrDefaultAsync(ct);
        if (png is null) return NotFound();

        // A stored thumbnail never changes, so browsers may keep it.
        Response.Headers.CacheControl = "public, max-age=86400, immutable";
        return File(png, "image/png");
    }
}
