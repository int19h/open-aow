using System.IO.Compression;

namespace Aow.Formats.Original;

/// <summary>The CFS container of maps and saves (persistence.md 1.1): CFS\0, a level byte, then
/// the payload, raw for level 0 and a zlib stream otherwise.</summary>
public static class Cfs
{
    public static ReadOnlySpan<byte> Magic => "CFS\0"u8;

    public static bool HasMagic(ReadOnlySpan<byte> file) => file.Length >= 5 && file[..4].SequenceEqual(Magic);

    /// <summary>Inflates a zlib stream, refusing more than the limit before allocating it.</summary>
    public static byte[] Inflate(ReadOnlySpan<byte> zlib, long limit, Func<string, Exception> fail)
    {
        using MemoryStream input = new(zlib.ToArray(), writable: false);
        using ZLibStream zlibStream = new(input, mode: CompressionMode.Decompress);
        using MemoryStream output = new();
        byte[] buffer = new byte[81_920];
        try
        {
            int read;
            while ((read = zlibStream.Read(buffer, offset: 0, count: buffer.Length)) > 0)
            {
                if (output.Length + read > limit)
                {
                    throw fail($"The inflated payload exceeds {limit} bytes.");
                }

                output.Write(buffer, offset: 0, count: read);
            }
        }
        catch (InvalidDataException error)
        {
            throw fail($"The compressed stream is corrupt: {error.Message}");
        }
        return output.ToArray();
    }

    /// <summary>Inflates at most count leading bytes.</summary>
    public static byte[] InflatePrefix(ReadOnlySpan<byte> zlib, int count)
    {
        using MemoryStream input = new(zlib.ToArray(), writable: false);
        using ZLibStream zlibStream = new(input, mode: CompressionMode.Decompress);
        byte[] buffer = new byte[count];
        int total = 0, read;
        while (total < count && (read = zlibStream.Read(buffer, offset: total, count: count - total)) > 0)
        {
            total += read;
        }

        return buffer[..total];
    }

    public static byte[] Deflate(ReadOnlySpan<byte> payload, int level)
    {
        using MemoryStream output = new();
        using (ZLibStream zlibStream = new(output, compressionLevel: level switch
        {
            1 => CompressionLevel.Fastest,
            3 => CompressionLevel.SmallestSize,
            _ => CompressionLevel.Optimal,
        }, leaveOpen: true))
        {
            zlibStream.Write(payload);
        }

        return output.ToArray();
    }

    /// <summary>The five-byte prefix and the payload, compressed for levels 1 to 3.</summary>
    public static byte[] Wrap(ReadOnlySpan<byte> payload, int level)
    {
        byte[] body = level == 0 ? payload.ToArray() : Deflate(payload, level);
        byte[] result = new byte[5 + body.Length];
        Magic.CopyTo(result);
        result[4] = (byte)level;
        body.CopyTo(result, index: 5);
        return result;
    }
}

/// <summary>The CRC-32 of the original (Engine.GetCRC32), the reflected 0xEDB88320 polynomial.</summary>
public static class Crc32
{
    private static readonly uint[] s_table = Make();

    private static uint[] Make()
    {
        uint[] table = new uint[256];
        for (uint index = 0; index < 256; index++)
        {
            uint remainder = index;
            for (int k = 0; k < 8; k++)
            {
                remainder = (remainder & 1) != 0 ? 0b1110_1101_1011_1000_1000_0011_0010_0000u ^ (remainder >> 1) : remainder >> 1;
            }

            table[index] = remainder;
        }
        return table;
    }

    public static uint Compute(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte dataByte in data)
        {
            crc = s_table[(dataByte ^ crc) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFFu;
    }
}
