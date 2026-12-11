using System.ComponentModel.DataAnnotations;

namespace PrintHistory.Contracts;

/// <summary>One source document sent to print from one station, with every label it produced.</summary>
public sealed class CreateJobRequest
{
    /// <summary>The machine the desktop app runs on.</summary>
    [Required, StringLength(Limits.Station, MinimumLength = 1)]
    public string Station { get; set; } = "";

    /// <summary>
    /// The client's own id for this job. Sending the same station and id again returns the
    /// stored job instead of creating a second one, so an import can be re-run safely.
    /// </summary>
    [StringLength(Limits.ClientJobId, MinimumLength = 1)]
    public string? ClientJobId { get; set; }

    /// <summary>The file or queue title the labels came from.</summary>
    [Required, StringLength(Limits.SourceName, MinimumLength = 1)]
    public string SourceName { get; set; } = "";

    /// <summary>When the job was printed.</summary>
    [Required]
    public DateTimeOffset? SubmittedAt { get; set; }

    [Required, MinLength(1), MaxLength(Limits.LabelsPerJob)]
    public List<CreateLabelRequest> Labels { get; set; } = [];
}

public sealed class CreateLabelRequest
{
    [Range(0, 100_000)]
    public int PageIndex { get; set; }

    [Range(0, 1_000)]
    public int RegionIndex { get; set; }

    /// <summary>What the page was: a shipping label or a plain document.</summary>
    public LabelKind Kind { get; set; } = LabelKind.Label;

    /// <summary>Carrier name as decoded from the barcode, or "Unknown".</summary>
    [Required, StringLength(Limits.Carrier, MinimumLength = 1)]
    public string Carrier { get; set; } = "Unknown";

    [StringLength(Limits.Tracking, MinimumLength = 1)]
    public string? Tracking { get; set; }

    [Required, StringLength(Limits.PrinterName, MinimumLength = 1)]
    public string Printer { get; set; } = "";

    [Range(1, 1_000)]
    public int Copies { get; set; } = 1;

    [Range(0, 100_000)]
    public int WidthPx { get; set; }

    [Range(0, 100_000)]
    public int HeightPx { get; set; }

    [Range(1, 4_800)]
    public int Dpi { get; set; } = 300;

    public LabelStatus Status { get; set; } = LabelStatus.Printed;

    /// <summary>Why it failed. Only kept when the status is Failed.</summary>
    [StringLength(Limits.Error)]
    public string? Error { get; set; }

    /// <summary>A small PNG preview of the printed label, base64 in JSON.</summary>
    [MaxLength(Limits.ThumbnailBytes)]
    public byte[]? ThumbnailPng { get; set; }
}

public static class Limits
{
    public const int Station = 100;
    public const int ClientJobId = 100;
    public const int SourceName = 400;
    public const int Carrier = 50;
    public const int Tracking = 100;
    public const int PrinterName = 200;
    public const int Error = 1000;
    public const int LabelsPerJob = 500;
    public const int ThumbnailBytes = 256 * 1024;
    public const int MaxPageSize = 200;
}
