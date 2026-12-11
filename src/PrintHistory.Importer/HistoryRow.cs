using Microsoft.Data.Sqlite;

namespace PrintHistory.Importer;

/// <summary>One row of the desktop app's `prints` table (see PrintPal's history.py).</summary>
public sealed record HistoryRow(
    long Id,
    double CreatedAt,
    string SourceName,
    string Carrier,
    string? Tracking,
    string Kind,
    int Copies,
    string Printer,
    int PageIndex,
    int RegionIndex,
    int WidthPx,
    int HeightPx,
    int Dpi,
    byte[]? ThumbPng);

/// <summary>Reads PrintPal's history.db. The file is opened read-only and never changed.</summary>
public static class HistoryDb
{
    public static List<HistoryRow> ReadAll(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException($"No history database at {path}", path);

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString();
        using var conn = new SqliteConnection(connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, created_at, source_name, carrier, tracking, kind, copies, printer,
                   page_index, region_index, width_px, height_px, dpi, thumb_png
            FROM prints ORDER BY created_at, id
            """;
        using var reader = cmd.ExecuteReader();
        var rows = new List<HistoryRow>();
        while (reader.Read())
        {
            rows.Add(new HistoryRow(
                Id: reader.GetInt64(0),
                CreatedAt: reader.GetDouble(1),
                SourceName: Text(reader, 2) ?? "",
                Carrier: Text(reader, 3) ?? "",
                Tracking: Text(reader, 4),
                Kind: Text(reader, 5) ?? "",
                Copies: Int(reader, 6, 1),
                Printer: Text(reader, 7) ?? "",
                PageIndex: Int(reader, 8, 0),
                RegionIndex: Int(reader, 9, 0),
                WidthPx: Int(reader, 10, 0),
                HeightPx: Int(reader, 11, 0),
                Dpi: Int(reader, 12, 300),
                ThumbPng: reader.IsDBNull(13) ? null : (byte[])reader[13]));
        }
        return rows;
    }

    private static string? Text(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
    private static int Int(SqliteDataReader r, int i, int fallback) => r.IsDBNull(i) ? fallback : r.GetInt32(i);
}
