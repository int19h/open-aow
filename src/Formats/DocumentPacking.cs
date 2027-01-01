using System.IO.Compression;

namespace Aow.Formats;

/// <summary>How the JSON of an own document lies in its file (own-formats.md 2.1).</summary>
public enum DocumentPacking
{
    /// <summary>The JSON itself.</summary>
    Open,
    Gzip,
    Zstandard,
}

/// <summary>
/// The compression of own documents. The content tells how a file is packed, never its name. Readers
/// accept every packing. The one writer is <see cref="Pack"/>.
/// </summary>
public static class PackedDocument
{
    // The algorithm and the level of every compressed save (#797). The readers need no change when
    // this line names another level, or gzip. The checksum finds damage that still unpacks.
    private static Stream Packer(Stream output) => new ZstandardStream(output, compressionOptions: new ZstandardCompressionOptions { Quality = 19, AppendChecksum = true }, leaveOpen: true);

    private static ReadOnlySpan<byte> GzipMark => [0x1F, 0x8B];

    private static ReadOnlySpan<byte> ZstandardMark => [0x28, 0xB5, 0x2F, 0xFD];

    /// <summary>
    /// The packing of an own document, or null for a file of another kind. The first bytes of a file
    /// are enough. JSON that is cut or damaged, and anything that is compressed, still counts as an
    /// own document, so that its reader reports the damage.
    /// </summary>
    public static DocumentPacking? PackingOf(ReadOnlySpan<byte> bytes)
        => bytes.StartsWith(GzipMark) ? DocumentPacking.Gzip
        : bytes.StartsWith(ZstandardMark) ? DocumentPacking.Zstandard
        : IsJson(bytes) ? DocumentPacking.Open
        : null;

    /// <summary>Whether the first non-whitespace character after an optional BOM is '{'.</summary>
    private static bool IsJson(ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<byte> text = bytes.StartsWith("\uFEFF"u8) ? bytes[3..] : bytes;
        return text.TrimStart(" \t\r\n"u8).StartsWith("{"u8);
    }

    /// <summary>The compressed form of the JSON of a document.</summary>
    public static byte[] Pack(byte[] text)
    {
        using MemoryStream output = new();
        using (Stream packer = Packer(output))
        {
            packer.Write(text);
        }

        return output.ToArray();
    }

    /// <summary>
    /// The JSON of a document in any packing. A damaged or cut file and a text over the limit fail
    /// with a diagnostic. The unpacker of gzip does not see that a file is cut, so the JSON reader
    /// refuses what is left of the text.
    /// </summary>
    public static byte[] Unpack(byte[] bytes, string? fileName = null, FormatLimits? limits = null)
    {
        DocumentPacking packing = PackingOf(bytes) ?? DocumentPacking.Open;
        if (packing == DocumentPacking.Open)
        {
            return bytes;
        }

        long limit = (limits ?? FormatLimits.Default).DecompressedBytes;
        try
        {
            using MemoryStream input = new(bytes, writable: false);
            using Stream unpacker = packing == DocumentPacking.Gzip
                ? new GZipStream(input, mode: CompressionMode.Decompress)
                : new ZstandardStream(input, mode: CompressionMode.Decompress);
            using MemoryStream output = new();
            byte[] buffer = new byte[81_920];
            int read;
            while ((read = unpacker.Read(buffer, offset: 0, count: buffer.Length)) > 0)
            {
                if (output.Length + read > limit)
                {
                    throw new ConversionException(new FormatDiagnostic(Codes.Limit, Message: $"The decompressed document exceeds {limit} bytes.") { File = fileName, Offset = 0 });
                }

                output.Write(buffer, offset: 0, count: read);
            }

            return output.ToArray();
        }
        catch (Exception error) when (error is InvalidDataException or IOException)
        {
            string name = packing == DocumentPacking.Gzip ? "gzip" : "Zstandard";
            throw new ConversionException(new FormatDiagnostic(Codes.Compression, Message: $"The {name} document is corrupt: {error.Message}") { File = fileName, Offset = 0 });
        }
    }
}
