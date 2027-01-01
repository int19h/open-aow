using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;

using Aow.Formats;
using Aow.Formats.Json;
using Aow.Formats.Original;
using Aow.Formats.Schema;
using Aow.Game.Saves;
using Aow.Rtl.Host;

namespace Aow.Convert;

/// <summary>
/// aowconv check (own-formats.md 3.3 and 5.2): G1 for every original, G2 for every imported
/// document, G-own for every own document, over the pinned corpus, the generated fixtures and
/// any named files. Unavailable checks are reported with reasons, never as passes.
/// </summary>
public sealed class Checker(TextWriter output, TextWriter errors)
{
    private sealed class ProfileTally
    {
        public int Files { get; set; }
        public int OriginalRoundTrips { get; set; }
        public int Exact { get; set; }
        public int Masked { get; set; }
        public int Document { get; set; }
        public int DocumentRoundTrips { get; set; }
        public int StableNormalizations { get; set; }
    }

    private readonly SortedDictionary<string, ProfileTally> _tallies = [with(StringComparer.Ordinal)];
    private int _originals, _originalRoundTrips, _exactRoundTrips, _maskedRoundTrips, _documentG1RoundTrips, _documentRoundTrips, _stableNormalizations, _ownDocuments, _unknownProperties, _failures, _differences;
    private int _validated, _refused;
    private readonly SortedDictionary<string, long> _maskedBytesByRule = [with(StringComparer.Ordinal)];
    private readonly SortedDictionary<string, (int Occurrences, List<string> Files)> _legacy = [with(StringComparer.Ordinal)];
    // The census corpus alone, compared with the pinned expectation.
    private int _corpusExact, _corpusMasked, _corpusDocument;
    private readonly SortedDictionary<string, long> _corpusMaskedRules = [with(StringComparer.Ordinal)];
    private readonly SortedDictionary<string, ProfileG1Counts> _corpusProfiles = [with(StringComparer.Ordinal)];
    private readonly SortedDictionary<string, (int Occurrences, List<string> Files)> _corpusLegacy = [with(StringComparer.Ordinal)];
    private readonly List<(string Name, string Profile, long Size, long Inflated, double ImportMs, double ExportMs, long Json)> _timings = [];

    public static string? ConfiguredGameRoot => ConfiguredPaths.ConfiguredGameRoot;

    public static string? ConfiguredOracleRoot => ConfiguredPaths.ConfiguredOracleRoot;

    public static string GameRoot => ConfiguredPaths.RequireConfiguredGameRoot();

    public static string OracleRoot => ConfiguredPaths.RequireConfiguredOracleRoot();

    public int Run(Options options)
    {
        if (ConfiguredGameRoot is null)
        {
            errors.WriteLine(ConfiguredPaths.MissingGameRootEnvironmentMessage);
            return Program.Error;
        }

        int pinned = 0, expected = 0;
        Expectation? expectation = null;
        CensusFacts? census = null;
        if (options.Expect is not null)
        {
            try
            {
                (census, expectation) = Expectation.Load(options.Expect);
            }
            catch (ExpectationException error)
            {
                errors.WriteLine($"{options.Expect}: {error.Message}");
                return Program.Error;
            }
            foreach (CensusRow row in census.Rows)
            {
                expected++;
                string? configuredRoot = row.SourceRoot switch
                {
                    "install" => ConfiguredGameRoot,
                    "oracle" => ConfiguredOracleRoot,
                    "testdata" => TestData.Directory,
                    _ => null,
                };
                if (configuredRoot is null)
                {
                    errors.WriteLine(row.SourceRoot switch
                    {
                        "install" => ConfiguredPaths.MissingGameRootEnvironmentMessage,
                        "oracle" => ConfiguredPaths.MissingOracleRootEnvironmentMessage,
                        "testdata" => TestData.MissingRootMessage,
                        _ => $"Census file {row.Identity} names unknown source root {row.SourceRoot}.",
                    });
                    return Program.Error;
                }

                string path = Path.Combine(configuredRoot, row.RelativePath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(path))
                {
                    Failure(row.Identity, message: $"pinned file {path} is missing");
                    continue;
                }
                byte[] bytes = File.ReadAllBytes(path);
                if (System.Convert.ToHexStringLower(SHA256.HashData(bytes)) != row.Sha256)
                {
                    Failure(row.Identity, message: "the file differs from its pinned SHA-256");
                    continue;
                }
                pinned++;
                CheckOriginal(row.Identity, bytes, profile: FileProfile.Find(row.Profile), row.Kind, inCensus: true);
            }
        }
        foreach (string target in options.Positional)
        {
            List<string> files = Directory.Exists(target) ? [.. Commands.Enumerate(target).Select(relativePath => Path.Combine(target, relativePath))] : [target];
            foreach (string file in files)
            {
                CheckFile(file, options.Kind, options.Profile);
            }
        }

        Fixtures.Summary fixtures = Fixtures.Run(errors);

        FormatSchema schema = GameFiles.Schema;
        output.WriteLine($"Corpus: {_originals} original files, {_originalRoundTrips} G1 passed ({_exactRoundTrips} exact, {_maskedRoundTrips} masked, {_documentG1RoundTrips} document), {_documentRoundTrips} imported documents G2 equal, {_unknownProperties} unknown properties");
        output.WriteLine(fixtures.Failed == 0
            ? $"Fixtures: {fixtures.Cases} cases, all expected results matched"
            : $"Fixtures: {fixtures.Cases} cases, {fixtures.Failed} did not match");
        int ownTotal = _ownDocuments + fixtures.OwnDocuments, ownEqual = _stableNormalizations + fixtures.OwnDocuments - fixtures.OwnFailed;
        output.WriteLine(ownEqual == ownTotal
            ? $"Own: all eligible documents G-own equal ({ownTotal} documents), 0 strict export losses"
            : $"Own: {ownEqual} of {ownTotal} documents G-own equal, 0 strict export losses");
        output.WriteLine($"G1: {_exactRoundTrips} byte-exact, {_maskedRoundTrips} exact outside marks, {_documentG1RoundTrips} compared as documents");
        if (_maskedBytesByRule.Count > 0)
        {
            output.WriteLine($"Masked bytes by rule: {string.Join(", ", values: _maskedBytesByRule.Select(rule => $"{rule.Key} {rule.Value}"))}");
        }
        output.WriteLine($"Validation: {_validated} imported documents pass the unit validators ({string.Join(", ", values: FormatMapping.Validators.Select(validator => validator.Name))}, {FormatMapping.All.Count} mapped classes), {_refused} refused");
        output.WriteLine((census is null
            ? "Schema: unclassified sites not checked without a census, "
            : $"Schema: {census.UnexplainedSites} unclassified sites (census {census.Sha256[..12]}), ") +
            $"{schema.RegistrationAmbiguities.Count} registration ambiguities in {schema.Engines.Count} engine tables (measured at schema load, {schema.Classes.Count} classes, schema {schema.Hash[..12]})");
        foreach (string ambiguity in schema.RegistrationAmbiguities)
        {
            errors.WriteLine($"registration ambiguity: {ambiguity}");
        }

        if (census is not null)
        {
            output.WriteLine($"Pinned: {pinned} of {expected} census files present with their pinned SHA-256");
        }

        foreach ((string profile, ProfileTally tally) in _tallies)
        {
            output.WriteLine($"Profile {profile}: {tally.Files} files, {tally.OriginalRoundTrips} G1 ({tally.Exact} exact, {tally.Masked} masked, {tally.Document} document), {tally.DocumentRoundTrips} G2, {tally.StableNormalizations} G-own");
        }

        output.WriteLine(_legacy.Count == 0 ? "Legacy rules: none fired" :
            $"Legacy rules: {string.Join(", ", values: _legacy.Select(legacy => $"{legacy.Key} {legacy.Value.Occurrences} in {legacy.Value.Files.Count} file(s) ({string.Join(", ", values: legacy.Value.Files)})"))}");
        output.WriteLine("G3: unavailable in aowconv. Independent model-reader checks for world-hsm and tactical-hsm payloads run in the external verification suite. Other profiles have no independent reader yet.");
        foreach ((string name, string profile, long size, long inflated, double importMs, double exportMs, long json) in _timings.OrderByDescending(timing => timing.Inflated).Take(3))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                handler: $"Measure: {name} ({profile}), {size} bytes, {inflated} payload bytes, own JSON {json} bytes, import {importMs:F0} ms, export {exportMs:F0} ms"));
        }

        bool drift = false;
        if (expectation is not null)
        {
            List<string> problems = expectation.Compare(_corpusExact, masked: _corpusMasked, document: _corpusDocument, maskedRules: _corpusMaskedRules, profiles: _corpusProfiles, legacyRules: _corpusLegacy);
            foreach (string problem in problems)
            {
                errors.WriteLine($"expectation drift: {problem}");
            }

            drift = problems.Count > 0;
            output.WriteLine(drift
                ? $"Expect: {problems.Count} pinned G1 counts differ from {options.Expect}"
                : $"Expect: G1 counts, masked bytes by rule, per-profile counts and legacy rules match {Path.GetFileName(options.Expect)} ({expectation.Sha256[..12]})");
        }
        else if (census is not null)
        {
            output.WriteLine("Expect: census only, G1 counts are not pinned. Pass the check expectation file to pin them.");
        }

        return _failures > 0 || fixtures.Failed > 0 || drift || schema.RegistrationAmbiguities.Count > 0 || (census is not null && pinned != expected)
            ? Program.Error
            : _differences > 0 ? Program.Difference : Program.Success;
    }

    private void Failure(string name, string message)
    {
        _failures++;
        errors.WriteLine($"{name}: {message}");
    }

    private ProfileTally Tally(string profile)
    {
        if (!_tallies.TryGetValue(profile, out ProfileTally? tally))
        {
            _tallies[profile] = tally = new ProfileTally();
        }

        return tally;
    }

    private void CheckFile(string path, string? kind, string? profile)
    {
        byte[] bytes = File.ReadAllBytes(path);
        Classification classification = GameFiles.Classify(bytes, extension: Path.GetExtension(path), kind, profileName: profile);
        switch (classification.Format)
        {
            case DetectedFormat.Original:
                CheckOriginal(path, bytes, classification.Profile, classification.Kind!, inCensus: false);
                break;
            case DetectedFormat.OwnJson or DetectedFormat.GzipOwnJson or DetectedFormat.ZstandardOwnJson:
                CheckOwn(path, bytes);
                break;
            case DetectedFormat.MalformedOwn:
            case DetectedFormat.UnsupportedVersion:
            case DetectedFormat.UnsupportedKind:
            case DetectedFormat.Unknown:
            default:
                Failure(path, message: classification.Error?.ToString() ?? $"unknown format ({classification.Format})");
                break;
        }
    }

    /// <summary>G-own for one own document: N(N(D)) = N(D).</summary>
    private void CheckOwn(string name, byte[] bytes)
    {
        _ownDocuments++;
        try
        {
            byte[] firstNormalization = GameFiles.Normalize(bytes, fileName: name);
            byte[] secondNormalization = GameFiles.Normalize(firstNormalization, fileName: name);
            if (firstNormalization.AsSpan().SequenceEqual(secondNormalization))
            {
                _stableNormalizations++;
            }
            else
            {
                _differences++;
                errors.WriteLine($"{name}: G-own differs");
            }
        }
        catch (ConversionException error)
        {
            Failure(name, message: error.Diagnostic.ToString());
        }
    }

    /// <summary>
    /// G1: the exported original matches the file under rule-based comparison. G2: importing the
    /// export gives the same document bytes. G-own: normalizing the document twice equals
    /// normalizing it once.
    /// </summary>
    private void CheckOriginal(string name, byte[] bytes, FileProfile? profile, string kind, bool inCensus)
    {
        _originals++;
        if (profile is null)
        {
            Failure(name, message: "no profile");
            return;
        }
        ProfileTally tally = Tally(profile.Name);
        tally.Files++;
        try
        {
            Stopwatch watch = Stopwatch.StartNew();
            ImportResult imported = GameFiles.ImportFile(bytes, profile, kind, fileName: name);
            double importMilliseconds = watch.Elapsed.TotalMilliseconds;
            byte[] text = GameFiles.Write(imported.Document);
            ReadResult read = GameFiles.Read(text, fileName: name);
            watch.Restart();
            ExportResult exported = GameFiles.Export(read.Document, fileName: name);
            double exportMilliseconds = watch.Elapsed.TotalMilliseconds;
            byte[] original = profile.Comparable(bytes, limits: FormatLimits.Default);
            _timings.Add((name, profile.Name, bytes.Length, original.Length, importMilliseconds, exportMilliseconds, text.Length));
            // The unit validators the game runs before it loads (own-formats.md 2.7). A refusal of
            // an original the game loads is a failure of the validators.
            ValidationContext context = new(imported.Document, profile, kind, file: name);
            List<FormatDiagnostic> findings = [.. FormatMapping.Validators.SelectMany(validator => validator.Validate(context))];
            if (findings.Count == 0)
            {
                _validated++;
            }
            else
            {
                _refused++;
                foreach (FormatDiagnostic finding in findings)
                {
                    Failure(name, message: $"unit validation: {finding}");
                }
            }

            foreach ((string rule, int count) in imported.LegacyRules)
            {
                Add(_legacy, rule, count, file: name);
            }

            OriginalComparisonResult comparison = imported.Renumbered is { } renumbered
                ? GameFiles.CompareG1Image(bytes, profile: profile, container: (JsonObject)imported.Document["$container"]!, image: renumbered.StoredImage, document: imported.Document, kind: kind)
                : GameFiles.CompareG1(bytes, exported: exported.Bytes, profile: profile, document: imported.Document, kind: kind);
            if (comparison.Kind == OriginalMatchKind.Mismatch)
            {
                _differences++;
                errors.WriteLine($"{name}: G1 differs at byte {comparison.FirstDifferenceOffset ?? 0} of B ({comparison.Detail ?? "outside declared rules"})");
                return;
            }

            _originalRoundTrips++;
            tally.OriginalRoundTrips++;
            switch (comparison.Kind)
            {
                case OriginalMatchKind.Exact:
                    _exactRoundTrips++;
                    tally.Exact++;
                    break;
                case OriginalMatchKind.Masked:
                    _maskedRoundTrips++;
                    tally.Masked++;
                    foreach ((string rule, long maskedBytes) in comparison.MaskedBytesByRule)
                    {
                        _maskedBytesByRule[rule] = _maskedBytesByRule.GetValueOrDefault(rule) + maskedBytes;
                    }

                    break;
                case OriginalMatchKind.Document:
                    _documentG1RoundTrips++;
                    tally.Document++;
                    break;
                case OriginalMatchKind.Mismatch:
                default:
                    break;
            }

            if (inCensus)
            {
                foreach ((string rule, int count) in imported.LegacyRules)
                {
                    Add(_corpusLegacy, rule, count, file: name);
                }

                ProfileG1Counts profileCounts = _corpusProfiles.GetValueOrDefault(profile.Name);
                switch (comparison.Kind)
                {
                    case OriginalMatchKind.Exact:
                        _corpusExact++;
                        _corpusProfiles[profile.Name] = profileCounts with { Exact = profileCounts.Exact + 1 };
                        break;
                    case OriginalMatchKind.Masked:
                        _corpusMasked++;
                        _corpusProfiles[profile.Name] = profileCounts with { Masked = profileCounts.Masked + 1 };
                        foreach ((string rule, long maskedBytes) in comparison.MaskedBytesByRule)
                        {
                            _corpusMaskedRules[rule] = _corpusMaskedRules.GetValueOrDefault(rule) + maskedBytes;
                        }

                        break;
                    case OriginalMatchKind.Document:
                        _corpusDocument++;
                        _corpusProfiles[profile.Name] = profileCounts with { Document = profileCounts.Document + 1 };
                        break;
                    case OriginalMatchKind.Mismatch:
                    default:
                        break;
                }
            }

            ImportResult again = GameFiles.Import(exported.Bytes, profile, kind, fileName: name);
            byte[] againText = GameFiles.Write(again.Document);
            if (!text.AsSpan().SequenceEqual(againText))
            {
                _differences++;
                int at = text.AsSpan().CommonPrefixLength(againText);
                errors.WriteLine($"{name}: G2 differs at document byte {at}");
                return;
            }
            _documentRoundTrips++;
            tally.DocumentRoundTrips++;
            _stableNormalizations++;
            _ownDocuments++;
            tally.StableNormalizations++;
        }
        catch (ConversionException error)
        {
            if (error.Diagnostic.Code == Codes.UnknownProperty)
            {
                _unknownProperties++;
            }

            Failure(name, message: error.Diagnostic.ToString());
        }
    }

    private static void Add(SortedDictionary<string, (int Occurrences, List<string> Files)> map, string rule, int count, string file)
    {
        if (!map.TryGetValue(rule, out (int Occurrences, List<string> Files) entry))
        {
            entry = (0, []);
        }

        entry.Files.Add(file);
        map[rule] = (entry.Occurrences + count, entry.Files);
    }
}
