using PrintHistory.Contracts;

namespace PrintHistory.Api.Data;

public sealed class Printer
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public DateTime FirstSeenAt { get; set; }
    public DateTime LastSeenAt { get; set; }
    public List<Label> Labels { get; set; } = [];
}

/// <summary>One source document printed from one station.</summary>
public sealed class PrintJob
{
    public long Id { get; set; }
    public required string Station { get; set; }
    public string? ClientJobId { get; set; }
    public required string SourceName { get; set; }
    /// <summary>When the desktop app printed it (UTC).</summary>
    public DateTime SubmittedAt { get; set; }
    /// <summary>When this service stored it (UTC).</summary>
    public DateTime ReceivedAt { get; set; }
    public JobStatus Status { get; set; }
    /// <summary>True for rows written by the demo seeder, never for ingested ones.</summary>
    public bool IsDemo { get; set; }
    public List<Label> Labels { get; set; } = [];
}

/// <summary>One printed page region: a shipping label, or a document page.</summary>
public sealed class Label
{
    public long Id { get; set; }
    public long JobId { get; set; }
    public PrintJob Job { get; set; } = null!;
    public int PrinterId { get; set; }
    public Printer Printer { get; set; } = null!;
    public int PageIndex { get; set; }
    public int RegionIndex { get; set; }
    public LabelKind Kind { get; set; }
    public required string Carrier { get; set; }
    public string? Tracking { get; set; }
    public int Copies { get; set; }
    public int WidthPx { get; set; }
    public int HeightPx { get; set; }
    public int Dpi { get; set; }
    public LabelStatus Status { get; set; }
    public string? Error { get; set; }
    public bool HasThumbnail { get; set; }
    public LabelThumbnail? Thumbnail { get; set; }
}

/// <summary>Kept in its own table so list queries never read image bytes.</summary>
public sealed class LabelThumbnail
{
    public long LabelId { get; set; }
    public required byte[] Png { get; set; }
}
