using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using Aow.Formats.Original;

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
    /// The JSON of a document in any packing. A damaged or cut file, bytes after the end of the
    /// compressed data and a text over the limit fail with a diagnostic.
    /// </summary>
    public static byte[] Unpack(byte[] bytes, string? fileName = null, FormatLimits? limits = null)
    {
        DocumentPacking packing = PackingOf(bytes) ?? DocumentPacking.Open;
        if (packing == DocumentPacking.Open)
        {
            return bytes;
        }

        using UnpackedText text = new((limits ?? FormatLimits.Default).DecompressedBytes, fileName);
        try
        {
            if (packing == DocumentPacking.Gzip)
            {
                UnpackGzip(bytes, text);
            }
            else
            {
                UnpackZstandard(bytes, text);
            }

            return text.ToArray();
        }
        catch (Exception error) when (error is InvalidDataException or IOException)
        {
            string name = packing == DocumentPacking.Gzip ? "gzip" : "Zstandard";
            throw new ConversionException(new FormatDiagnostic(Codes.Compression, Message: $"The {name} document is corrupt: {error.Message}") { File = fileName, Offset = 0 });
        }
    }

    // GZipStream reads joined members as one text, ignores other bytes after the end, and ends a cut file
    // without an error. The last eight bytes of a whole file are the checksum and the length of its text.
    private static void UnpackGzip(byte[] bytes, UnpackedText text)
    {
        using MemoryStream input = new(bytes, writable: false);
        using GZipStream unpacker = new(input, mode: CompressionMode.Decompress);
        byte[] buffer = new byte[81_920];
        int read;
        while ((read = unpacker.Read(buffer, offset: 0, count: buffer.Length)) > 0)
        {
            text.Add(buffer.AsSpan(0, length: read));
        }

        byte[] unpacked = text.ToArray();
        ReadOnlySpan<byte> end = bytes.AsSpan(Math.Max(0, bytes.Length - 8));
        if (end.Length < 8 || BinaryPrimitives.ReadUInt32LittleEndian(end) != Crc32.Compute(unpacked) || BinaryPrimitives.ReadInt32LittleEndian(end[4..]) != unpacked.Length)
        {
            throw new InvalidDataException("The file is cut, or something follows the end of the compressed data.");
        }
    }

    private static void UnpackZstandard(byte[] bytes, UnpackedText text)
    {
        using ZstandardDecoder decoder = new();
        ReadOnlySpan<byte> input = bytes;
        byte[] buffer = new byte[81_920];
        OperationStatus status;
        do
        {
            status = decoder.Decompress(input, destination: buffer, bytesConsumed: out int consumed, bytesWritten: out int written);
            text.Add(buffer.AsSpan(0, length: written));
            input = input[consumed..];
        }
        while (status == OperationStatus.DestinationTooSmall);

        string? damage = status switch
        {
            OperationStatus.Done => input.IsEmpty ? null : "Something follows the end of the compressed data.",
            OperationStatus.NeedMoreData => "The file is cut.",
            OperationStatus.DestinationTooSmall or OperationStatus.InvalidData or _ => "The compressed data is damaged.",
        };
        if (damage is not null)
        {
            throw new InvalidDataException(damage);
        }
    }

    /// <summary>The text that comes out of a file, up to the limit.</summary>
    private sealed class UnpackedText(long limit, string? fileName) : IDisposable
    {
        private readonly MemoryStream _output = new();

        public void Add(ReadOnlySpan<byte> part)
        {
            if (_output.Length + part.Length > limit)
            {
                throw new ConversionException(new FormatDiagnostic(Codes.Limit, Message: $"The decompressed document exceeds {limit} bytes.") { File = fileName, Offset = 0 });
            }

            _output.Write(part);
        }

        public byte[] ToArray() => _output.ToArray();

        public void Dispose() => _output.Dispose();
    }
}
