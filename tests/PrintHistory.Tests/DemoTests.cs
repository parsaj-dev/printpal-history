using System.Text;
using PrintHistory.Api.Demo;
using PrintHistory.Contracts;

namespace PrintHistory.Tests;

public sealed class DemoTests
{
    private static readonly DateTime Now = new(2026, 12, 11, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void The_same_day_always_builds_the_same_demo_jobs()
    {
        var a = DemoSeeder.Build(Now);
        var b = DemoSeeder.Build(Now);

        Assert.Equal(a.Count, b.Count);
        Assert.Equal(a.Select(j => (j.SourceName, j.SubmittedAt, j.Labels.Count)), b.Select(j => (j.SourceName, j.SubmittedAt, j.Labels.Count)));
        Assert.Equal(a.SelectMany(j => j.Labels).Select(l => l.Tracking), b.SelectMany(j => j.Labels).Select(l => l.Tracking));
    }

    [Fact]
    public void Every_demo_job_is_marked_and_in_the_past()
    {
        var jobs = DemoSeeder.Build(Now);

        Assert.All(jobs, j => Assert.True(j.IsDemo));
        Assert.All(jobs, j => Assert.StartsWith("demo-", j.SourceName));
        Assert.All(jobs, j => Assert.InRange(j.SubmittedAt, Now.Date.AddDays(-DemoSeeder.Days), Now));
        Assert.All(jobs, j => Assert.NotEmpty(j.Labels));
        Assert.Equal(jobs.Count, jobs.Select(j => j.ClientJobId).Distinct().Count());
        Assert.Contains(jobs, j => j.Status == JobStatus.PartiallyFailed || j.Status == JobStatus.Failed);
    }

    [Fact]
    public void Demo_labels_stay_inside_the_api_limits()
    {
        foreach (var label in DemoSeeder.Build(Now).SelectMany(j => j.Labels))
        {
            Assert.True(label.Carrier.Length <= Limits.Carrier);
            Assert.True(label.Tracking is null || label.Tracking.Length <= Limits.Tracking);
            Assert.Equal(label.Thumbnail is not null, label.HasThumbnail);
            Assert.True(label.Thumbnail is null || label.Thumbnail.Png.Length < Limits.ThumbnailBytes);
        }
    }

    [Fact]
    public void Crc32_matches_the_standard_check_value()
    {
        Assert.Equal(0xCBF43926u, DemoLabelImage.Crc32(Encoding.ASCII.GetBytes("123456789")));
    }

    [Fact]
    public void A_demo_label_is_a_well_formed_png_of_the_stated_size()
    {
        var png = DemoLabelImage.Render(3);

        Assert.Equal([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], png[..8]);
        Assert.Equal("IHDR", Encoding.ASCII.GetString(png, 12, 4));
        Assert.Equal(DemoLabelImage.Width, (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19]);
        Assert.Equal(DemoLabelImage.Height, (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23]);
        Assert.Equal("IEND", Encoding.ASCII.GetString(png, png.Length - 8, 4));
        Assert.NotEqual(png, DemoLabelImage.Render(4));
    }
}
