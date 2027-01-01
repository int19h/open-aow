using System.IO.Compression;
using System.Text;
using Aow.Convert;
using Aow.Formats.Json;

namespace Aow.Formats.Tests;

/// <summary>
/// The compressed forms of an own document (own-formats.md 2.1, issue 797): open JSON, gzip and
/// Zstandard read to the same document on every host, and a damaged file fails with a diagnostic.
/// </summary>
public sealed class PackedDocumentTests : FormatsTest, IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"aowconv-packed-{Guid.NewGuid():N}");

    public PackedDocumentTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static byte[] Text { get; } = HeroList(OwnFormat.CurrentVersion);

    private static byte[] HeroList(int version) => JsonWriter.ToUtf8(new JsonObject()
        .Add("$format", new JsonString(OwnFormat.FormatName))
        .Add("$version", new JsonInteger(version))
        .Add("$kind", new JsonString("hero-list"))
        .Add("$container", new JsonObject().Add("profile", new JsonString("hero-list")).Add("compression", new JsonString("none")))
        .Add("root", new JsonObject().Add("LibraryName", new JsonString("Packed"))));

    private static byte[] Gzip(byte[] text)
    {
        using MemoryStream output = new();
        using (GZipStream packer = new(output, compressionLevel: CompressionLevel.Optimal, leaveOpen: true))
        {
            packer.Write(text);
        }

        return output.ToArray();
    }

    private static byte[] Packed(DocumentPacking packing, byte[] text) => packing switch
    {
        DocumentPacking.Open => text,
        DocumentPacking.Gzip => Gzip(text),
        DocumentPacking.Zstandard => PackedDocument.Pack(text),
        _ => throw new ArgumentOutOfRangeException(nameof(packing)),
    };

    private string In(string name) => Path.Combine(_directory, name);

    private static (int Code, string Output, string Errors) Run(params string[] arguments)
    {
        StringWriter output = new();
        StringWriter errors = new();
        int code = Program.Run(arguments, output, errors);
        return (code, output.ToString(), errors.ToString());
    }

    [Theory]
    [InlineData(DocumentPacking.Open, DetectedFormat.OwnJson)]
    [InlineData(DocumentPacking.Gzip, DetectedFormat.GzipOwnJson)]
    [InlineData(DocumentPacking.Zstandard, DetectedFormat.ZstandardOwnJson)]
    public void EachFormReadsToTheSameDocument(DocumentPacking packing, DetectedFormat format)
    {
        byte[] bytes = Packed(packing, Text);
        Assert.Equal(packing, PackedDocument.PackingOf(bytes));
        Assert.True(GameFiles.IsOwnDocument(bytes.AsSpan(0, length: 4)));
        ReadResult read = GameFiles.Read(bytes);
        Assert.Equal(packing, read.Packing);
        Assert.Equal(Text, GameFiles.Write(read.Document));
        Assert.Equal(format, GameFiles.Classify(bytes, extension: ".oahl").Format);
    }

    // A reader of another program knows the form by this mark, and the checksum flag finds damage that still unpacks.
    [Fact]
    public void TheWriterEmitsZstandardWithAChecksum()
    {
        byte[] bytes = PackedDocument.Pack(Text);
        Assert.Equal([0x28, 0xB5, 0x2F, 0xFD], bytes[..4]);
        Assert.NotEqual(0, bytes[4] & 0b0000_0100);
    }

    [Fact]
    public void AnOriginalIsNoOwnDocument()
    {
        Assert.False(GameFiles.IsOwnDocument("CFS\0\u0001"u8));
        Assert.False(GameFiles.IsOwnDocument([0x28, 0xB5, 0x2F]));
        Assert.False(GameFiles.IsOwnDocument([]));
        Assert.False(GameFiles.IsOwnDocument(" \r\n"u8));
        Assert.True(GameFiles.IsOwnDocument("\uFEFF \r\n\t{"u8));
    }

    [Fact]
    public void ACutFileFailsAtEveryLength()
    {
        byte[] bytes = PackedDocument.Pack(Text);
        for (int length = 4; length < bytes.Length; length++)
        {
            ConversionException error = Assert.Throws<ConversionException>(() => GameFiles.Read(bytes[..length], fileName: "cut.oasg"));
            Assert.Equal(Codes.Compression, error.Diagnostic.Code);
            Assert.StartsWith("The Zstandard document is corrupt: ", error.Diagnostic.Message);
            Assert.Equal("cut.oasg", error.Diagnostic.File);
        }
    }

    // .NET reads a cut gzip file to its end without an error.
    [Fact]
    public void ACutGzipFileFailsAtEveryLength()
    {
        byte[] bytes = Gzip(Text);
        for (int length = 2; length < bytes.Length; length++)
        {
            ConversionException error = Assert.Throws<ConversionException>(() => GameFiles.Read(bytes[..length]));
            Assert.Equal(Codes.Compression, error.Diagnostic.Code);
        }
    }

    // .NET ignores other bytes after the end, and it reads joined files as one text.
    [Theory]
    [InlineData(DocumentPacking.Gzip)]
    [InlineData(DocumentPacking.Zstandard)]
    public void WhatFollowsTheCompressedDataIsDamage(DocumentPacking packing)
    {
        byte[] bytes = Packed(packing, Text);
        foreach (byte[] rest in (byte[][])[[0], new byte[40], "garbage"u8.ToArray(), bytes, Packed(packing, text: [])])
        {
            byte[] joined = [.. bytes, .. rest];
            File.WriteAllBytes(In("joined.oahl"), bytes: joined);
            ConversionException error = Assert.Throws<ConversionException>(() => GameFiles.Read(joined));
            Assert.Equal(Codes.Compression, error.Diagnostic.Code);
            (int code, _, string errors) = Run("decompress", In("joined.oahl"), In("out.oahl"));
            Assert.Equal(Program.Error, code);
            Assert.Contains(Codes.Compression, errors);
            Assert.False(File.Exists(In("out.oahl")));
        }
    }

    // Damage in the mark itself. The file starts as no document and as no original.
    [Theory]
    [InlineData(DocumentPacking.Open, 1)]
    [InlineData(DocumentPacking.Gzip, 2)]
    [InlineData(DocumentPacking.Zstandard, 4)]
    public void ADamagedMarkIsADamagedFileUnderAnOwnName(DocumentPacking packing, int markLength)
    {
        byte[] bytes = [.. Packed(packing, Text)];
        string message = GameFiles.Damaged(null).Message;
        for (int at = 0; at < markLength; at++)
        {
            for (int change = 1; change <= 0xFF; change++)
            {
                byte[] damaged = [.. bytes];
                damaged[at] ^= (byte)change;
                if (!GameFiles.IsOwnDocument(damaged))
                {
                    Assert.Equal(message, GameBoundary.PrepareLoad(damaged, fileName: "hero.oahl", use: GameProfile.HeroList, validators: []).Report.Error?.Message);
                    Assert.Equal(message, GameBoundary.PrepareLoad(damaged, fileName: "campaign.oacg", use: GameProfile.Campaign, validators: []).Report.Error?.Message);
                    Assert.Equal(message, GameBoundary.PrepareLoad(damaged, fileName: "game.oasg", use: GameProfile.WorldMap, validators: []).Report.Error?.Message);
                }
            }
        }

        bytes[0] ^= 0xFF;
        _ = Directory.CreateDirectory(In("saves"));
        foreach (string name in (string[])["a.oahl", "b.oasg", "c.ohsm", "d.oacg"])
        {
            string path = Path.Combine(In("saves"), name);
            File.WriteAllBytes(path, bytes: bytes);
            foreach (string command in (string[])["to-original", "to-own", "normalize", "compress", "decompress"])
            {
                Assert.Contains(message, Run(command, path, In("out.oahl")).Errors);
            }

            Assert.Contains(message, Run("info", path).Errors);
        }

        (int code, string output, _) = Run("to-original", "--dir", In("saves"), "--out", In("originals"));
        Assert.Equal(Program.Error, code);
        Assert.Contains("0 converted, 4 failed, 0 skipped", output);
    }

    // An original with damage behind its start keeps the report of its own format, under either name.
    [Fact]
    public void ADamagedOriginalKeepsItsReport()
    {
        byte[] original = [.. "CFS\0"u8, 2, 0x78, 0x01, 0xFF, 0xFF];
        Assert.Equal(Codes.Compression, GameBoundary.PrepareLoad(original, fileName: "game.oasg", use: GameProfile.WorldMap, validators: []).Report.Error?.Code);
        string? message = GameBoundary.PrepareLoad([99, 1, 2], fileName: "hero.ahl", use: GameProfile.HeroList, validators: []).Report.Error?.Message;
        Assert.NotNull(message);
        Assert.NotEqual(GameFiles.Damaged(null).Message, message);
    }

    // Every value of every byte after the mark. A change either fails with the diagnostic or leaves the text
    // as it was (a bit of the header that means nothing), and it never reads as another text.
    [Fact]
    public void ADamagedFileFailsOrReadsTheSameText()
    {
        byte[] bytes = PackedDocument.Pack(Text);
        int refused = 0;
        for (int at = 4; at < bytes.Length; at++)
        {
            for (int change = 1; change <= 0xFF; change++)
            {
                byte[] damaged = [.. bytes];
                damaged[at] ^= (byte)change;
                try
                {
                    Assert.Equal(Text, PackedDocument.Unpack(damaged));
                }
                catch (ConversionException error)
                {
                    Assert.Equal(Codes.Compression, error.Diagnostic.Code);
                    refused++;
                }
            }
        }

        Assert.True(refused > (bytes.Length - 5) * 0xFF, userMessage: $"{refused} changes were refused");
    }

    [Theory]
    [InlineData(DocumentPacking.Gzip)]
    [InlineData(DocumentPacking.Zstandard)]
    public void ATextOverTheLimitIsRefused(DocumentPacking packing)
    {
        byte[] bytes = Packed(packing, text: new byte[300_000]);
        Assert.Equal(300_000, PackedDocument.Unpack(bytes, limits: new FormatLimits { DecompressedBytes = 300_000 }).Length);
        ConversionException error = Assert.Throws<ConversionException>(() => GameFiles.Read(bytes, fileName: "big.oasg", limits: new FormatLimits { DecompressedBytes = 299_999 }));
        Assert.Equal(Codes.Limit, error.Diagnostic.Code);
        Assert.Equal("The decompressed document exceeds 299999 bytes.", error.Diagnostic.Message);
    }

    [Fact]
    public void ASyntaxErrorInsideNamesTheLineOfTheText()
    {
        byte[] text = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Text).Replace("\"Packed\"", "Packed"));
        ConversionException error = Assert.Throws<ConversionException>(() => GameFiles.Read(PackedDocument.Pack(text), fileName: "edited.oahl"));
        Assert.Equal(Codes.Syntax, error.Diagnostic.Code);
        Assert.True(error.Diagnostic.Decompressed);
        Assert.Equal(Encoding.UTF8.GetString(text).Split('\n').ToList().FindIndex(static line => line.Contains("Packed")) + 1, error.Diagnostic.Span.Line);
    }

    [Theory]
    [InlineData(DocumentPacking.Gzip)]
    [InlineData(DocumentPacking.Zstandard)]
    public void TheConverterOpensACompressedFileAndPacksItAgain(DocumentPacking packing)
    {
        File.WriteAllBytes(In("phone.oahl"), bytes: Packed(packing, Text));
        Assert.Equal(Program.Success, Run("decompress", In("phone.oahl"), In("open.oahl")).Code);
        Assert.Equal(Text, File.ReadAllBytes(In("open.oahl")));
        (int code, string output, _) = Run("compress", In("open.oahl"), In("again.oahl"));
        Assert.Equal(Program.Success, code);
        Assert.Contains($"{Text.Length} to {new FileInfo(In("again.oahl")).Length} bytes", output);
        Assert.Equal(PackedDocument.Pack(Text), File.ReadAllBytes(In("again.oahl")));
        Assert.Contains("Format: Zstandard own JSON", Run("info", In("again.oahl")).Output);
        Assert.Equal(Program.Success, Run("normalize", In("again.oahl"), In("normal.oahl")).Code);
        Assert.Equal(DocumentPacking.Open, PackedDocument.PackingOf(File.ReadAllBytes(In("normal.oahl"))));
    }

    [Fact]
    public void TheConverterTakesACompressedFileWhereItTakesAnOpenOne()
    {
        File.WriteAllBytes(In("open.oahl"), bytes: Text);
        File.WriteAllBytes(In("packed.oahl"), bytes: PackedDocument.Pack(Text));
        Assert.Equal(Program.Success, Run("to-original", In("open.oahl"), In("open.ahl")).Code);
        Assert.Equal(Program.Success, Run("to-original", In("packed.oahl"), In("packed.ahl")).Code);
        Assert.Equal(File.ReadAllBytes(In("open.ahl")), File.ReadAllBytes(In("packed.ahl")));
        (int code, _, string errors) = Run("to-own", In("packed.oahl"), In("again.oahl"));
        Assert.Equal(Program.Error, code);
        Assert.Contains("The input is an own document", errors);
    }

    [Fact]
    public void TheConverterRefusesWhatIsNoDocumentAndWritesNothing()
    {
        File.WriteAllBytes(In("original.ahl"), bytes: [1, 0, 0]);
        File.WriteAllBytes(In("other.gz"), bytes: Gzip("other text"u8.ToArray()));
        File.WriteAllBytes(In("cut.oahl"), bytes: PackedDocument.Pack(Text)[..^3]);
        File.WriteAllBytes(In("wrong.oahl"), bytes: "{\n  \"$format\": OpenAoW\n}\n"u8.ToArray());
        File.WriteAllBytes(In("foreign.json"), bytes: "{\"hello\": 1}"u8.ToArray());
        File.WriteAllBytes(In("foreign.gz"), bytes: Gzip("{\"hello\": 1}"u8.ToArray()));
        File.WriteAllBytes(In("foreign.oasg"), bytes: PackedDocument.Pack("{\"$format\": \"Other\"}"u8.ToArray()));
        foreach (string name in (string[])["original.ahl", "other.gz", "cut.oahl", "foreign.json", "foreign.gz", "foreign.oasg"])
        {
            Assert.Equal(Program.Error, Run("decompress", In(name), In("out.oahl")).Code);
            Assert.Equal(Program.Error, Run("compress", In(name), In("out.oahl")).Code);
        }

        (int code, _, string errors) = Run("compress", In("wrong.oahl"), In("out.oahl"));
        Assert.Equal(Program.Error, code);
        Assert.Contains("wrong.oahl:2:", errors);
        Assert.False(File.Exists(In("out.oahl")));
        File.WriteAllBytes(In("open.oahl"), bytes: Text);
        Assert.Equal(Program.Error, Run("compress", In("open.oahl"), In("open.oahl"), "--overwrite").Code);
        Assert.Equal(Text, File.ReadAllBytes(In("open.oahl")));
    }

    // A save of an older version opens for a look, although the game does not read it.
    [Fact]
    public void DecompressOpensAnotherVersion()
    {
        byte[] older = HeroList(OwnFormat.CurrentVersion - 1);
        File.WriteAllBytes(In("older.oahl"), bytes: PackedDocument.Pack(older));
        Assert.Equal(Program.Success, Run("decompress", In("older.oahl"), In("open.oahl")).Code);
        Assert.Equal(older, File.ReadAllBytes(In("open.oahl")));
        Assert.Equal(Program.Error, Run("compress", In("open.oahl"), In("again.oahl")).Code);
    }
}
