namespace PrintHistory.Contracts;

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public sealed record PrinterRef(int Id, string Name);

public sealed record JobSummary(
    long Id,
    string Station,
    string SourceName,
    DateTime SubmittedAt,
    JobStatus Status,
    bool IsDemo,
    int LabelCount,
    int FailedCount,
    IReadOnlyList<string> Carriers,
    IReadOnlyList<string> Printers);

public sealed record JobDetail(
    long Id,
    string Station,
    string? ClientJobId,
    string SourceName,
    DateTime SubmittedAt,
    DateTime ReceivedAt,
    JobStatus Status,
    bool IsDemo,
    IReadOnlyList<LabelDto> Labels);

public sealed record LabelDto(
    long Id,
    long JobId,
    string SourceName,
    string Station,
    DateTime SubmittedAt,
    bool IsDemo,
    int PageIndex,
    int RegionIndex,
    LabelKind Kind,
    string Carrier,
    string? Tracking,
    PrinterRef Printer,
    int Copies,
    int WidthPx,
    int HeightPx,
    int Dpi,
    LabelStatus Status,
    string? Error,
    bool HasThumbnail);

public sealed record PrinterDto(
    int Id,
    string Name,
    DateTime FirstSeenAt,
    DateTime LastSeenAt,
    int LabelCount,
    int FailedCount);

public sealed record FacetsResponse(
    IReadOnlyList<string> Carriers,
    IReadOnlyList<string> Stations,
    IReadOnlyList<PrinterRef> Printers);

public sealed record NamedCount(string Name, int Count);

public sealed record DayCount(DateOnly Date, int Printed, int Failed);

public sealed record StatsSummary(
    DateTime? From,
    DateTime? To,
    int Jobs,
    int Labels,
    int Printed,
    int Failed,
    int Copies,
    IReadOnlyList<NamedCount> ByCarrier,
    IReadOnlyList<NamedCount> ByPrinter,
    IReadOnlyList<DayCount> ByDay);
