using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PrintHistory.Api.Data;
using PrintHistory.Contracts;

namespace PrintHistory.Api.Controllers;

[ApiController]
[Route("api/printers")]
public sealed class PrintersController(PrintHistoryDbContext db) : ControllerBase
{
    /// <summary>Every printer that has printed something, with its totals.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<PrinterDto>> List(CancellationToken ct) =>
        await Project(db.Printers.AsNoTracking().OrderBy(p => p.Name)).ToListAsync(ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<PrinterDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PrinterDto>> Get(int id, CancellationToken ct)
    {
        var printer = await Project(db.Printers.AsNoTracking().Where(p => p.Id == id)).FirstOrDefaultAsync(ct);
        return printer is null ? NotFound() : printer;
    }

    private static IQueryable<PrinterDto> Project(IQueryable<Printer> printers) =>
        printers.Select(p => new PrinterDto(
            p.Id, p.Name, p.FirstSeenAt, p.LastSeenAt,
            p.Labels.Count,
            p.Labels.Count(l => l.Status == LabelStatus.Failed)));
}
