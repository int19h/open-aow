using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Aow.Formats;
using Aow.Formats.Original;
using Aow.Rtl.Host;

namespace Aow.Convert;

internal static class Commands
{
    private static int Fail(TextWriter errors, ConversionException error)
    {
        errors.WriteLine(error.Diagnostic.ToString());
        return Program.Error;
    }

    private static int Fail(TextWriter errors, string message)
    {
        errors.WriteLine(message);
        return Program.Error;
    }

    /// <summary>Imports one original file. Own input is refused: normalize handles it.</summary>
    internal static ImportResult ImportOriginal(byte[] bytes, string path, string? kind, string? profile)
    {
        if (GameFiles.IsOwnDocument(bytes))
        {
            throw new ConversionException(new FormatDiagnostic(Codes.Format, Message: "The input is an own document, not an original file. Use normalize.") { File = path });
        }

        Classification classification = GameFiles.Classify(bytes, extension: Path.GetExtension(path), kind, profileName: profile);
        return classification.Format != DetectedFormat.Original || classification.Profile is null || classification.Kind is null
            ? throw new ConversionException((classification.Error ?? new FormatDiagnostic(Codes.Unknown,
                Message: "The input is not a recognized original file. Give --kind and --profile for headerless or ambiguous input.")) with
            { File = path })
            : GameFiles.ImportFile(bytes, classification.Profile, classification.Kind, fileName: path);
    }

    // A map with a level less gets new level numbers, and a place on no level is lost.
    private static void ReportRenumbering(ImportResult imported, string path, TextWriter errors)
    {
        foreach (string finding in imported.Renumbered?.Findings ?? [])
        {
            errors.WriteLine($"{path}: {finding}");
        }
    }

    internal static int ToOwn(Options options, TextWriter output, TextWriter errors)
    {
        if (options.Directory is not null)
        {
            return ToOwnDirectory(options, output, errors);
        }

        if (options.Positional.Count != 2)
        {
            throw new UsageException("to-own needs <in> and <out>.");
        }

        string input = options.Positional[0], target = options.Positional[1];
        if (SafeOutput.CheckFile(input, output: target, options.Overwrite) is { } refusal)
        {
            return Fail(errors, message: refusal);
        }

        try
        {
            ImportResult imported = ImportOriginal(File.ReadAllBytes(input), path: input, options.Kind, options.Profile);
            ReportRenumbering(imported, path: input, errors);
            SafeOutput.Replace(target, bytes: GameFiles.Write(imported.Document));
            output.WriteLine($"{input}: {Describe(imported.Document)} -> {target}");
            return Program.Success;
        }
        catch (ConversionException error)
        {
            return Fail(errors, error);
        }
    }

    internal static int ToOriginal(Options options, TextWriter output, TextWriter errors)
    {
        if (options.Directory is not null)
        {
            return ToOriginalDirectory(options, output, errors);
        }

        if (options.Positional.Count != 2)
        {
            throw new UsageException("to-original needs <in> and <out>.");
        }

        string input = options.Positional[0], target = options.Positional[1];
        if (SafeOutput.CheckFile(input, output: target, options.Overwrite) is { } refusal)
        {
            return Fail(errors, message: refusal);
        }

        try
        {
            ReadResult read = GameFiles.Read(File.ReadAllBytes(input), fileName: input);
            ExportResult exported = ExportDocument(options, read.Document, fileName: input);
            SafeOutput.Replace(target, exported.Bytes);
            return ReportLosses(output, prefix: $"{input}: {Describe(read.Document)} -> {target}", losses: exported.Losses);
        }
        catch (ConversionException error)
        {
            return Fail(errors, error);
        }
    }

    internal static int Normalize(Options options, TextWriter output, TextWriter errors)
    {
        if (options.Positional.Count != 2)
        {
            throw new UsageException("normalize needs <in> and <out>.");
        }

        string input = options.Positional[0], target = options.Positional[1];
        if (SafeOutput.CheckFile(input, output: target, options.Overwrite) is { } refusal)
        {
            return Fail(errors, message: refusal);
        }

        try
        {
            byte[] bytes = GameFiles.Normalize(File.ReadAllBytes(input), fileName: input);
            SafeOutput.Replace(target, bytes);
            output.WriteLine($"{input}: normalized -> {target}");
            return Program.Success;
        }
        catch (ConversionException error)
        {
            return Fail(errors, error);
        }
    }

    /// <summary>Writes a document in the compressed form of the saves of a phone. The JSON inside is the one of the input.</summary>
    internal static int Compress(Options options, TextWriter output, TextWriter errors)
        => Repack(options, output, errors, verb: "compressed", repack: static (bytes, input) =>
        {
            // A text that the game refuses is refused here, where the finding has the line of the open file.
            _ = GameFiles.Envelope(GameFiles.Read(bytes, fileName: input).Document, fileName: input);
            return PackedDocument.Pack(PackedDocument.Unpack(bytes, fileName: input));
        });

    /// <summary>Writes the JSON of a compressed document as it is. A document of another version opens too.</summary>
    internal static int Decompress(Options options, TextWriter output, TextWriter errors)
        => Repack(options, output, errors, verb: "decompressed", repack: static (bytes, input) =>
        {
            if (!GameFiles.IsOwnDocument(bytes))
            {
                throw new ConversionException(GameFiles.HasOwnExtension(input) ? GameFiles.Damaged(input) : new FormatDiagnostic(Codes.Format, Message: "The input is not an own document.") { File = input });
            }

            byte[] text = PackedDocument.Unpack(bytes, fileName: input);
            return Formats.Json.JsonReader.Parse(text, file: input, decompressed: PackedDocument.PackingOf(bytes) != DocumentPacking.Open) is Formats.Json.JsonObject document && document["$format"] is Formats.Json.JsonString { Value: OwnFormat.FormatName }
                ? text
                : throw new ConversionException(new FormatDiagnostic(Codes.Format, Message: "The input is not an own document.") { File = input });
        });

    private static int Repack(Options options, TextWriter output, TextWriter errors, string verb, Func<byte[], string, byte[]> repack)
    {
        if (options.Positional.Count != 2)
        {
            throw new UsageException($"{options.Command} needs <in> and <out>.");
        }

        string input = options.Positional[0], target = options.Positional[1];
        if (SafeOutput.CheckFile(input, output: target, options.Overwrite) is { } refusal)
        {
            return Fail(errors, message: refusal);
        }

        try
        {
            byte[] bytes = File.ReadAllBytes(input);
            byte[] repacked = repack(bytes, input);
            SafeOutput.Replace(target, bytes: repacked);
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, handler: $"{input}: {verb}, {bytes.Length} to {repacked.Length} bytes -> {target}"));
            return Program.Success;
        }
        catch (ConversionException error)
        {
            return Fail(errors, error);
        }
    }

    private static string PackingText(DocumentPacking packing) => packing switch
    {
        DocumentPacking.Open => "own JSON",
        DocumentPacking.Gzip => "gzip own JSON",
        DocumentPacking.Zstandard => "Zstandard own JSON",
        _ => throw new ArgumentOutOfRangeException(nameof(packing)),
    };

    private static string Describe(Formats.Json.JsonObject document)
    {
        (FileProfile? profile, string? kind, Formats.Json.JsonObject? container, Formats.Json.JsonValue _) = GameFiles.Envelope(document, fileName: null);
        string compression = ((Formats.Json.JsonString)container["compression"]!).Value;
        string level = container["level"] is Formats.Json.JsonInteger storedLevel ? $" level {storedLevel.Value}" : "";
        return $"profile {profile.Name}, kind {kind}, {compression}{level}";
    }

    /// <summary>Sorted relative paths of every file under a directory.</summary>
    internal static List<string> Enumerate(string directory)
        => [.. Directory.EnumerateFiles(directory, searchPattern: "*", searchOption: SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(directory, path: file))
            .Order(StringComparer.Ordinal)];

    private static Dictionary<string, (string? Kind, string? Profile)> Manifest(string? path)
    {
        Dictionary<string, (string?, string?)> result = [with(HostNameComparer.OrdinalIgnoreCase)];
        if (path is null)
        {
            return result;
        }

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllBytes(path));
        foreach (JsonProperty property in doc.RootElement.EnumerateObject())
        {
            result[property.Name.Replace('/', Path.DirectorySeparatorChar)] = (
                property.Value.TryGetProperty("kind", out JsonElement kind) ? kind.GetString() : null,
                property.Value.TryGetProperty("profile", out JsonElement profile) ? profile.GetString() : null);
        }

        return result;
    }

    private static int ToOwnDirectory(Options options, TextWriter output, TextWriter errors)
    {
        if (options.Out is null || options.Positional.Count != 0)
        {
            throw new UsageException("to-own --dir needs --out and no other paths.");
        }

        if (SafeOutput.Overlaps(options.Directory!, options.Out))
        {
            return Fail(errors, message: "The input and output directory trees overlap.");
        }

        Dictionary<string, (string? Kind, string? Profile)> manifest = Manifest(options.Profiles);
        int done = 0, failed = 0, skipped = 0;
        foreach (string relative in Enumerate(options.Directory!))
        {
            string input = Path.Combine(options.Directory!, relative);
            _ = manifest.TryGetValue(relative, out (string? Kind, string? Profile) entry);
            string extension = Path.GetExtension(relative);
            if (entry.Kind is null && (DocumentKind.ForExtension(extension) is not { } byName || byName.IsOwnExtension(extension)))
            {
                output.WriteLine($"{relative}: skipped, not an in-scope original");
                skipped++;
                continue;
            }
            try
            {
                ImportResult imported = ImportOriginal(File.ReadAllBytes(input), path: input, entry.Kind, entry.Profile);
                ReportRenumbering(imported, path: input, errors);
                // A derived output name takes the kind's own extension (own-formats.md 3.2).
                string target = Path.Combine(options.Out, DerivedName(relative, imported.Document, own: true));
                if (SafeOutput.CheckFile(input, output: target, options.Overwrite) is { } refusal)
                {
                    errors.WriteLine($"{relative}: {refusal}");
                    failed++;
                    continue;
                }
                SafeOutput.Replace(target, bytes: GameFiles.Write(imported.Document));
                output.WriteLine($"{relative}: {Describe(imported.Document)}");
                done++;
            }
            catch (ConversionException error)
            {
                errors.WriteLine(error.Diagnostic.ToString());
                failed++;
            }
        }
        output.WriteLine($"to-own: {done} converted, {failed} failed, {skipped} skipped");
        return failed > 0 ? Program.Error : Program.Success;
    }

    private static int ToOriginalDirectory(Options options, TextWriter output, TextWriter errors)
    {
        if (options.Out is null || options.Positional.Count != 0)
        {
            throw new UsageException("to-original --dir needs --out and no other paths.");
        }

        if (SafeOutput.Overlaps(options.Directory!, options.Out))
        {
            return Fail(errors, message: "The input and output directory trees overlap.");
        }

        int done = 0, failed = 0, skipped = 0, losses = 0;
        Dictionary<string, string> sources = [with(HostNameComparer.OrdinalIgnoreCase)];
        foreach (string relative in Enumerate(options.Directory!))
        {
            string input = Path.Combine(options.Directory!, relative);
            byte[] bytes = File.ReadAllBytes(input);
            if (!GameFiles.IsOwnDocument(bytes))
            {
                if (Damage(bytes, path: input) is { } damage)
                {
                    errors.WriteLine(damage.ToString());
                    failed++;
                    continue;
                }

                output.WriteLine($"{relative}: skipped, not an own document");
                skipped++;
                continue;
            }
            try
            {
                ReadResult read = GameFiles.Read(bytes, fileName: input);
                ExportResult exported = ExportDocument(options, read.Document, fileName: input);
                // A derived output name takes the kind's original extension (own-formats.md 3.2).
                string target = Path.Combine(options.Out, DerivedName(relative, read.Document, own: false));
                // Foo.asg and Foo.oasg both export to Foo.asg: the second is refused by name.
                if (sources.TryGetValue(target, out string? first))
                {
                    errors.WriteLine($"{relative}: exports to the same name as {first}");
                    failed++;
                    continue;
                }
                sources[target] = relative;
                if (SafeOutput.CheckFile(input, output: target, options.Overwrite) is { } refusal)
                {
                    errors.WriteLine($"{relative}: {refusal}");
                    failed++;
                    continue;
                }

                SafeOutput.Replace(target, exported.Bytes);
                WriteDropped(output, exported.Losses);
                output.WriteLine($"{relative}: {Describe(read.Document)}, {exported.Losses.Count} losses");
                losses += exported.Losses.Count;
                done++;
            }
            catch (ConversionException error)
            {
                errors.WriteLine(error.Diagnostic.ToString());
                failed++;
            }
        }
        output.WriteLine($"to-original: {done} converted, {failed} failed, {skipped} skipped, {losses} losses");
        return failed > 0 ? Program.Error : losses > 0 ? Program.Lossy : Program.Success;
    }

    // An original under an own name stays out of the export. Any other file under such a name is a damaged document.
    private static FormatDiagnostic? Damage(byte[] bytes, string path)
    {
        if (!GameFiles.HasOwnExtension(path))
        {
            return null;
        }

        try
        {
            _ = ImportOriginal(bytes, path, kind: null, profile: null);
            return null;
        }
        catch (ConversionException error)
        {
            return error.Diagnostic;
        }
    }

    private static ExportResult ExportDocument(Options options, Formats.Json.JsonObject document, string fileName)
        => options.AllowLossy
            ? GameFiles.ExportAllowingProjections(document, fileName: fileName)
            : GameFiles.Export(document, fileName: fileName);

    private static int ReportLosses(TextWriter output, string prefix, IReadOnlyList<string> losses)
    {
        WriteDropped(output, losses);
        output.WriteLine($"{prefix}, {losses.Count} losses");
        return losses.Count > 0 ? Program.Lossy : Program.Success;
    }

    private static void WriteDropped(TextWriter output, IReadOnlyList<string> losses)
    {
        foreach (string loss in losses)
        {
            output.WriteLine($"dropped {loss}");
        }
    }

    /// <summary>
    /// The output name a directory conversion derives from an input name: the document kind's own
    /// extension for an import, its original extension for an export, in place of the input's.
    /// </summary>
    internal static string DerivedName(string relative, Formats.Json.JsonObject document, bool own)
    {
        (FileProfile _, string? kindName, Formats.Json.JsonObject _, Formats.Json.JsonValue _) = GameFiles.Envelope(document, fileName: relative);
        DocumentKind kind = DocumentKind.Find(kindName)!;
        return own ? kind.OwnName(relative) : kind.OriginalName(relative);
    }

    /// <summary>Profile, kind, version, representability, residue, coverage and the cost of one file.</summary>
    internal static int Info(Options options, TextWriter output, TextWriter errors)
    {
        if (options.Positional.Count != 1)
        {
            throw new UsageException("info needs one <file>.");
        }

        string input = options.Positional[0];
        try
        {
            byte[] bytes = File.ReadAllBytes(input);
            Stopwatch watch = Stopwatch.StartNew();
            Formats.Json.JsonObject document;
            string format;
            IReadOnlyDictionary<string, int> legacyRules;
            double importMilliseconds, writeMilliseconds, parseMilliseconds;
            byte[] text;
            if (GameFiles.IsOwnDocument(bytes))
            {
                ReadResult read = GameFiles.Read(bytes, fileName: input);
                parseMilliseconds = watch.Elapsed.TotalMilliseconds;
                document = read.Document;
                format = $"{PackingText(read.Packing)}, declared version {read.DeclaredVersion}";
                legacyRules = new Dictionary<string, int>(StringComparer.Ordinal);
                importMilliseconds = 0;
                watch.Restart();
                text = GameFiles.Write(document);
                writeMilliseconds = watch.Elapsed.TotalMilliseconds;
            }
            else
            {
                ImportResult imported = ImportOriginal(bytes, path: input, options.Kind, options.Profile);
                ReportRenumbering(imported, path: input, errors);
                importMilliseconds = watch.Elapsed.TotalMilliseconds;
                document = imported.Document;
                legacyRules = imported.LegacyRules;
                format = "original";
                watch.Restart();
                text = GameFiles.Write(document);
                writeMilliseconds = watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                _ = GameFiles.Read(text, fileName: input);
                parseMilliseconds = watch.Elapsed.TotalMilliseconds;
            }
            watch.Restart();
            ExportResult exported = GameFiles.Export(document, fileName: input);
            double exportMilliseconds = watch.Elapsed.TotalMilliseconds;
            (FileProfile? profile, string? kind, _, _) = GameFiles.Envelope(document, fileName: input);
            output.WriteLine($"File: {input}");
            output.WriteLine($"Format: {format}");
            output.WriteLine($"Profile: {profile.Name}, kind {kind}, version {OwnFormat.CurrentVersion}");
            output.WriteLine("Representable: yes, strict export lost nothing");
            output.WriteLine(legacyRules.Count == 0
                ? "Legacy rules: none"
                : $"Legacy rules: {string.Join(", ", values: legacyRules.OrderBy(rule => rule.Key, comparer: StringComparer.Ordinal).Select(rule => $"{rule.Key} {rule.Value}"))}");
            output.WriteLine("Validation: structural (schema, codecs, limits). Game content validation arrives with 9.7-3.");
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                handler: $"Size: original {bytes.Length} bytes, exported {exported.Bytes.Length} bytes, own JSON {text.Length} bytes"));
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                handler: $"Latency: import {importMilliseconds:F1} ms, write {writeMilliseconds:F1} ms, parse {parseMilliseconds:F1} ms, export {exportMilliseconds:F1} ms"));
            using Process process = Process.GetCurrentProcess();
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                handler: $"Memory: peak working set {process.PeakWorkingSet64 / (1_024.0 * 1_024.0):F1} MiB, managed heap {GC.GetTotalMemory(false) / (1_024.0 * 1_024.0):F1} MiB"));
            return Program.Success;
        }
        catch (ConversionException error)
        {
            return Fail(errors, error);
        }
    }
}
