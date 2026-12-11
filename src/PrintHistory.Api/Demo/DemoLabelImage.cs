using System.Buffers.Binary;
using System.IO.Compression;

namespace PrintHistory.Api.Demo;

/// <summary>
/// Draws a small stand-in label for demo rows: a border, a few text-like bars and a barcode.
/// It is a drawing, not a real carrier label, and encodes nothing.
/// </summary>
public static class DemoLabelImage
{
    public const int Width = 160;
    public const int Height = 240;

    public static byte[] Render(int seed)
    {
        var rng = new Random(seed);
        var px = new byte[Width * Height];
        Array.Fill(px, (byte)255);

        Rect(px, 0, 0, Width, Height, 0, fill: false, thickness: 2);
        // Sender block, top left.
        for (var i = 0; i < 3; i++) Rect(px, 10, 12 + i * 8, 40 + rng.Next(30), 4, 150);
        // Service box, top right.
        Rect(px, Width - 44, 10, 34, 26, 0);
        Rect(px, 2, 44, Width - 4, 2, 0);
        // Ship-to block.
        for (var i = 0; i < 4; i++) Rect(px, 22, 58 + i * 12, 70 + rng.Next(50), 6, 60);
        Rect(px, 2, 112, Width - 4, 2, 0);
        // Routing code.
        Rect(px, 12, 122, 50, 22, 0);
        for (var i = 0; i < 2; i++) Rect(px, 74, 124 + i * 10, 40 + rng.Next(30), 5, 120);
        Rect(px, 2, 152, Width - 4, 4, 0);
        // Barcode.
        var x = 14;
        while (x < Width - 16)
        {
            var bar = 1 + rng.Next(3);
            Rect(px, x, 166, Math.Min(bar, Width - 14 - x), 48, 0);
            x += bar + 1 + rng.Next(3);
        }
        Rect(px, 40, 220, 80, 5, 100);

        return EncodeGrayPng(px, Width, Height);
    }

    private static void Rect(byte[] px, int x, int y, int w, int h, byte shade, bool fill = true, int thickness = 1)
    {
        for (var yy = Math.Max(0, y); yy < Math.Min(Height, y + h); yy++)
            for (var xx = Math.Max(0, x); xx < Math.Min(Width, x + w); xx++)
                if (fill || xx < x + thickness || xx >= x + w - thickness || yy < y + thickness || yy >= y + h - thickness)
                    px[yy * Width + xx] = shade;
    }

    /// <summary>An 8-bit grayscale PNG, written by hand so the API needs no imaging library.</summary>
    internal static byte[] EncodeGrayPng(byte[] pixels, int width, int height)
    {
        using var raw = new MemoryStream();
        using (var z = new ZLibStream(raw, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            for (var y = 0; y < height; y++)
            {
                z.WriteByte(0); // filter: none
                z.Write(pixels, y * width, width);
            }
        }

        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8;  // bit depth
        header[9] = 0;  // grayscale
        Chunk(png, "IHDR", header);
        Chunk(png, "IDAT", raw.ToArray());
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void Chunk(Stream output, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        output.Write(length);

        var body = new byte[4 + data.Length];
        for (var i = 0; i < 4; i++) body[i] = (byte)type[i];
        data.CopyTo(body.AsSpan(4));
        output.Write(body);

        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32(body));
        output.Write(crc);
    }

    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    internal static uint Crc32(ReadOnlySpan<byte> data)
    {
        var c = 0xFFFFFFFF;
        foreach (var b in data) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFF;
    }
}
