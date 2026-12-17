using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Ambermoon.Data;

// Keep the Amiga pixel indices in the PNG. The release reader uses index 32 for
// an opaque palette-zero pixel when a different index was the source color key.
static class IndexedPng
{
    public static void Write(string path, int width, int height, byte[] pixels, Graphic palette,
        bool transparent, bool keepOpaqueZero, byte transparentIndex = 0)
    {
        using var file = File.Create(path);
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = 3;
        Chunk(file, "IHDR", header);
        int colors = keepOpaqueZero ? 33 : palette.Width;
        var rgb = new byte[colors * 3];
        for (int i = 0; i < colors; ++i)
            Array.Copy(palette.Data, (keepOpaqueZero && i == 32 ? 0 : i) * 4, rgb, i * 3, 3);
        Chunk(file, "PLTE", rgb);
        if (transparent)
        {
            var alpha = new byte[transparentIndex + 1];
            Array.Fill(alpha, (byte)255, 0, transparentIndex);
            Chunk(file, "tRNS", alpha);
        }
        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, true))
        {
            for (int y = 0; y < height; ++y)
            {
                z.WriteByte(0);
                z.Write(pixels.AsSpan(y * width, width));
            }
        }
        Chunk(file, "IDAT", compressed.ToArray());
        Chunk(file, "IEND", Array.Empty<byte>());
    }

    static void Chunk(Stream file, string tag, byte[] data)
    {
        byte[] type = Encoding.ASCII.GetBytes(tag);
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
        file.Write(word);
        file.Write(type);
        file.Write(data);
        uint crc = uint.MaxValue;
        foreach (byte value in type.Concat(data))
        {
            crc ^= value;
            for (int b = 0; b < 8; b++)
                crc = (crc >> 1) ^ ((crc & 1) == 1 ? 0xedb88320u : 0u);
        }
        BinaryPrimitives.WriteUInt32BigEndian(word, ~crc);
        file.Write(word);
    }
}
