using System.Buffers.Binary;
using System.IO.Compression;
using Aow.Formats;
using Aow.Formats.Json;
using Aow.Formats.Original;

namespace Aow.Convert;

public static partial class Fixtures
{
    public static IEnumerable<Case> All()
    {
        // Hero and item lists, empty and nonempty.
        yield return new("lists", Name: "empty hero list", () =>
            RoundTrip([1, 0, 0, 0], profile: "hero-list", kind: "hero-list"));
        yield return new("lists", Name: "nonempty hero list", () => RoundTrip(Game(HeroList), profile: "hero-list", kind: "hero-list"));
        yield return new("lists", Name: "empty item list", () => RoundTrip([1, 0, 0, 0], profile: "item-list", kind: "item-list"));
        yield return new("lists", Name: "nonempty item list", Run: NonemptyItemList);

        // Campaign saves with a nested CFS map.
        yield return new("campaign", Name: "nonempty campaign save round-trips its nested map", Run: CampaignSave);
        yield return new("campaign", Name: "editing the nested map recompresses it and rebuilds its size", Run: CampaignSaveEdit);
        yield return new("campaign", Name: "absent map stays absent", () => RoundTrip(Game(Campaign), profile: "campaign", kind: "campaign",
            document => Root(document).Find("Map") is null ? null : "an absent map gained a member"));

        // CFS levels and raw HSM.
        foreach (int level in new[] { 0, 1, 2, 3 })
        {
            yield return new("containers", Name: $"CFS level {level}", () =>
                RoundTrip(Cfs.Wrap(Payload(Game(Map)), level), profile: "world-hsm", kind: "map",
                    document => Object(document["$container"])["level"] is JsonInteger storedLevel && storedLevel.Value == level ? null : "level lost"));
        }

        yield return new("containers", Name: "raw HSM without the CFS prefix", () =>
            RoundTrip(Payload(Game(Map)), profile: "world-hsm", kind: "map",
                document => Object(document["$container"])["compression"] is JsonString { Value: "none" } ? null : "raw HSM became CFS"));
        yield return new("containers", Name: "raw HSM and CFS level 0 stay distinct", () =>
        {
            return GameFiles.Write(Import(Payload(Game(Map)), profile: "world-hsm", kind: "map")).AsSpan().SequenceEqual(GameFiles.Write(Import(Cfs.Wrap(Payload(Game(Map)), level: 0), profile: "world-hsm", kind: "map"))) ? Fail("the documents are equal") : Pass("distinct containers");
        });
        yield return new("containers", Name: "HSM header extension", () =>
        {
            byte[] payload = Payload(Game(Map));
            byte[] extended = Concat(I32(20), payload[4..16], [1, 2, 3, 4], payload[16..]);
            return RoundTrip(Cfs.Wrap(extended, level: 2), profile: "world-hsm", kind: "map", expectedKind: OriginalMatchKind.Masked);
        });
        yield return new("containers", Name: "HSS header extension", () =>
        {
            byte[] file = Game(ScenarioSet);
            byte[] body = Concat(I32(56), file[4..52], [9, 8, 7, 6], file[52..^4]);
            return RoundTrip(Concat(body, I32((int)Crc32.Compute(body))), profile: "scenario-set", kind: "scenario-set", expectedKind: OriginalMatchKind.Masked);
        });
        yield return new("containers", Name: "HSS checksum failure", () =>
        {
            byte[] file = Game(ScenarioSet);
            file[^1] ^= 0b101_1010;
            return Expect(Codes.Checksum, action: () => Import(file, profile: "scenario-set", kind: "scenario-set"), inspect: Located);
        });
        yield return new("containers", Name: "a CFS level above 3", () =>
        {
            byte[] file = Game(Map);
            file[4] = 9;
            return Expect(Codes.Compression, action: () => Import(file, profile: "world-hsm", kind: "map"), inspect: Located);
        });

        // Truncation at codec boundaries.
        foreach ((string? name, Func<int, int>? cut) in new (string, Func<int, int>)[]
        {
            ("inside the HSM header", payloadLength => 10), ("after the header", payloadLength => 16), ("inside the outer table", payloadLength => 17),
            ("inside the root table", payloadLength => 20), ("a third into the payload", payloadLength => payloadLength / 3), ("one byte short", payloadLength => payloadLength - 1),
        })
        {
            yield return new("truncation", name, () =>
            {
                byte[] payload = Payload(Game(Map));
                return ExpectAny(() => Import(payload[..cut(payload.Length)], profile: "world-hsm", kind: "map"));
            });
        }

        yield return new("truncation", Name: "a hero list cut inside a string", () =>
        {
            byte[] file = Game(HeroList);
            return ExpectAny(() => Import(file[..12], profile: "hero-list", kind: "hero-list"));
        });

        // Unknown class, property and members.
        yield return new("unknown", Name: "unknown stored class id", () =>
        {
            // A hero list whose only child names class id 0x7ffffff0.
            byte[] image = HeroListImage([1, 1, 0], data: Concat([1, 0, 0], I32(0x7FFFFFF0), [0]));
            return Expect(Codes.UnknownClass, action: () => Import(image, profile: "hero-list", kind: "hero-list"), inspect: Located);
        });
        yield return new("unknown", Name: "unknown property id", () =>
            Expect(Codes.UnknownProperty, action: () => Import(HeroListImage([1, 99, 0], data: I32(5)), profile: "hero-list", kind: "hero-list"), inspect: Located));
        yield return new("unknown", Name: "unknown JSON member", () =>
        {
            JsonObject document = Import(Game(HeroList), profile: "hero-list", kind: "hero-list");
            _ = Root(document).Add("Bogus", new JsonInteger(1));
            return Expect(Codes.UnknownMember, action: () => GameFiles.Export(Parse(GameFiles.Write(document))), inspect: Located);
        });
        yield return new("unknown", Name: "unknown $class in JSON", () =>
        {
            JsonObject document = MapDocument();
            Set(Root(document), "$class", new JsonString("TNoSuchMap"));
            return Expect(Codes.UnknownClass, action: () => GameFiles.Export(Parse(GameFiles.Write(document))), inspect: Located);
        });
        yield return new("unknown", Name: "reserved $ext", () =>
        {
            JsonObject document = Import(Game(HeroList), profile: "hero-list", kind: "hero-list");
            document.Members.Insert(4, item: new JsonMember("$ext", new JsonObject()));
            return Expect(Codes.ReservedMember, action: () => GameFiles.Export(Parse(GameFiles.Write(document))), inspect: Located);
        });
        yield return new("unknown", Name: "$mods and $record stay in the normal form", () =>
        {
            JsonObject document = Import(Game(HeroList), profile: "hero-list", kind: "hero-list");
            document.Members.InsertRange(3, collection: [new JsonMember("$record", new JsonObject()), new JsonMember("$mods", new JsonArray())]);
            JsonObject normalized = Parse(GameFiles.Normalize(GameFiles.Write(document)));
            return normalized["$record"] is JsonObject && normalized["$mods"] is JsonArray ? Pass("both stay") : Fail("one is lost");
        });
        yield return new("unknown", Name: "unknown reserved member", () =>
        {
            JsonObject document = Import(Game(HeroList), profile: "hero-list", kind: "hero-list");
            Root(document).Members.Insert(0, item: new JsonMember("$colour", new JsonInteger(1)));
            return Expect(Codes.ReservedMember, action: () => GameFiles.Export(Parse(GameFiles.Write(document))), inspect: Located);
        });
        yield return new("unknown", Name: "$layout is refused as an unknown reserved member", () =>
        {
            JsonObject document = Envelope("hero-list", profile: "hero-list", root: new JsonObject().Add("$layout", new JsonObject()));
            return Expect(Codes.ReservedMember, action: () => GameFiles.Export(Parse(GameFiles.Write(document))), inspect: Located);
        });

        // Presence: present defaults, absent values, stored nulls.
        yield return new("presence", Name: "a member at its default is left out", () =>
        {
            JsonObject document = MapDocument();
            Set(Root(document), "Day", new JsonInteger(0));
            return OwnRoundTrip(document, (normalized, _) => Root(normalized).Find("Day") is null ? null : "the zero is written");
        });
        yield return new("presence", Name: "explicit false normalizes to absence", () =>
        {
            JsonObject document = MapDocument();
            Set(Root(document), "FogEnabled", new JsonBoolean(false));
            JsonObject normalized = Import(GameFiles.Export(document).Bytes, profile: "world-hsm", kind: "map");
            return Root(normalized).Find("FogEnabled") is null ? Pass("absent after normalization") : Fail("false survived");
        });
        yield return new("presence", Name: "a stored null object", () =>
        {
            JsonObject document = Import(Game(Campaign), profile: "campaign", kind: "campaign");
            Set(Member(Root(document), name: "TransferSettings"), name: "Leader", value: new JsonNull());
            return OwnRoundTrip(document, (normalized, _) => Member(Root(normalized), name: "TransferSettings").Find("$original") is null ? null : "the null is not stored");
        });
        yield return new("presence", Name: "an empty fixed object stays present", () =>
            RoundTrip(Game(HeroList), profile: "hero-list", kind: "hero-list"));

        // Strings.
        yield return new("strings", Name: "long prefix for a short string", () =>
        {
            return RoundTrip(HeroListImage([1, 20, 0], data: Concat([255], I32(3), "abc"u8.ToArray())), profile: "hero-list", kind: "hero-list",
                inspect: document => GameFiles.Write(document).AsSpan().IndexOf("$layout"u8) < 0 ? null : "$layout survived",
                expectedKind: OriginalMatchKind.Document);
        });
        yield return new("strings", Name: "all 256 code page bytes", () =>
        {
            byte[] bytes = [.. Enumerable.Range(0, count: 256).Select(code => (byte)code)];
            return RoundTrip(HeroListImage([1, 20, 0], data: Concat([255], I32(256), bytes)), profile: "hero-list", kind: "hero-list", inspect: document => Root(document)["LibraryName"] is JsonString libraryName && libraryName.Value.Length == 256 && libraryName.Value[0x81] == '\u0081' && libraryName.Value[0x80] == '\u20ac'
                    ? null : "the code page mapping is not the frozen table");
        });
        yield return new("strings", Name: "an unmapped character is refused with its location", () =>
        {
            JsonObject document = Import(Game(HeroList), profile: "hero-list", kind: "hero-list");
            Set(Root(document), "LibraryName", new JsonString("\u4e00"));
            return Expect(Codes.Text, action: () => GameFiles.Export(Parse(GameFiles.Write(document))), inspect: Located);
        });
        foreach ((string? name, Func<JsonValue>? value) in new (string, Func<JsonValue>)[]
        {
            ("empty block", () => new JsonArray()),
            ("one empty line", () => new JsonArray().Add(new JsonString(""))),
            ("NUL in the block", () => new JsonObject().Add("$text", new JsonString("a\0b\r\n"))),
            ("LF line ends", () => new JsonObject().Add("$text", new JsonString("a\nb\n"))),
            ("CR line ends", () => new JsonObject().Add("$text", new JsonString("a\rb\r"))),
            ("no final line end", () => new JsonObject().Add("$text", new JsonString("a\r\nb"))),
        })
        {
            yield return new("strings", Name: $"rwStrings {name}", () =>
            {
                JsonObject document = MapDocument();
                Set(Root(document), "Objectives", value());
                return OwnRoundTrip(document);
            });
        }

        yield return new("strings", Name: "rwStringsEx signed object values", () =>
        {
            JsonObject document = Import(Game(ScenarioSet), profile: "scenario-set", kind: "scenario-set");
            Set(Member(Root(document), name: "ResourceEditSettings"), name: "Editors", value: new JsonObject()
                .Add("lines", new JsonArray().Add(new JsonString("a")).Add(new JsonString("b")))
                .Add("objects", new JsonArray().Add(new JsonInteger(-1)).Add(new JsonInteger(int.MinValue))));
            return OwnRoundTrip(document);
        });
        yield return new("strings", Name: "rwStringsEx object count mismatch", () =>
        {
            JsonObject document = Import(Game(ScenarioSet), profile: "scenario-set", kind: "scenario-set");
            Set(Member(Root(document), name: "ResourceEditSettings"), "Editors", new JsonObject()
                .Add("lines", new JsonArray().Add(new JsonString("a")))
                .Add("objects", new JsonArray().Add(new JsonInteger(1)).Add(new JsonInteger(2))));
            return Expect(Codes.Corrupt, action: () => GameFiles.Export(Parse(GameFiles.Write(document))), inspect: Located);
        });

        // Floating point bits. From version 5 a single that a number carries exactly is that number,
        // and only negative zero, the infinities and NaN keep $bits.
        foreach ((string? bits, string? number) in new[] { ("00000080", null), ("0000807f", null), ("000080ff", null), ("0100c07f", null), ("ffffffff", null), ("0000803f", "1"), ("cdcccc3d", "0.1"), ("acc52737", "1e-5") })
        {
            yield return new("floats", Name: $"$bits {bits}", () =>
            {
                JsonObject document = MapDocument();
                JsonObject player = Object(Object(Root(document)["Players"])["Player[1]"]);
                Set(Member(player, name: "AIControl"), "DefenseStrengthMultiplier", new JsonObject().Add("$bits", new JsonString(bits)));
                return OwnRoundTrip(document, (normalized, _) =>
                {
                    JsonValue? stored = Object(Object(Object(Root(normalized)["Players"])["Player[1]"])["AIControl"])["DefenseStrengthMultiplier"];
                    string? text = stored switch
                    {
                        JsonInteger integer => integer.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        JsonNumber decimalText => decimalText.Text,
                        _ => null,
                    };
                    return number is null
                        ? stored is JsonObject objectValue && objectValue["$bits"] is JsonString { } storedBits && storedBits.Value == bits ? null : "the bits changed"
                        : text == number ? null : $"the number is {text ?? stored?.KindName}, not {number}";
                });
            });
        }

        // Slots, families and dimensions.
        yield return new("identity", Name: "deleting a child slot keeps the other slots", () =>
        {
            JsonObject document = MapDocument();
            JsonArray children = TwoAbilities(document);
            string expected = AbilityName(children.Items[1]);
            children.Items.RemoveAt(0);
            return OwnRoundTrip(document, (normalized, _) =>
            {
                string[] slots = [.. AbilityList(normalized).Items.Select(AbilityName)];
                return slots is [string slot] && slot == expected ? null : $"slots were renumbered: {string.Join(",", values: slots)}";
            });
        });
        yield return new("identity", Name: "duplicate child slot", () =>
        {
            JsonObject document = MapDocument();
            JsonArray children = TwoAbilities(document);
            Set(Object(children.Items[1]), "Ability", new JsonString(AbilityName(children.Items[0])));
            return Expect(Codes.Slot, action: () => GameFiles.Export(Parse(GameFiles.Write(document))), inspect: Located);
        });
        yield return new("identity", Name: "incompatible class family", () =>
        {
            JsonObject document = Import(Game(Campaign), profile: "campaign", kind: "campaign");
            Set(Member(Root(document), name: "TransferSettings"), "Leader", new JsonObject().Add("$class", new JsonString("TCity")));
            return Expect(Codes.ClassFamily, action: () => GameFiles.Export(Parse(GameFiles.Write(document))), inspect: Located);
        });
        yield return new("identity", Name: "a field row of the wrong length", () =>
        {
            JsonObject document = MapDocument();
            EditGround(document, y: 3, static codes => codes[1..]);
            return Expect(Codes.Dimensions, action: () => GameFiles.Export(Parse(GameFiles.Write(document))), inspect: Located);
        });
        yield return new("identity", Name: "a missing field row", () =>
        {
            JsonObject document = MapDocument();
            Arr(Ground(document)["Rows"]).Items.RemoveAt(0);
            return Expect(Codes.Dimensions, action: () => GameFiles.Export(Parse(GameFiles.Write(document))), inspect: Located);
        });
        yield return new("identity", Name: "editing one field rewrites one row line", () =>
        {
            JsonObject document = MapDocument();
            byte[] before = MapText();
            // Another kind of the same layer on one cell.
            EditGround(document, y: 5, codes =>
            {
                codes[7] = Object(Ground(document)["Legend"]).Members.Select(static kind => kind.Name).First(code => code != codes[7]);
                return codes;
            });
            byte[] after = GameFiles.Write(Import(GameFiles.Export(Parse(GameFiles.Write(document))).Bytes, profile: "world-hsm", kind: "map"));
            string[] beforeLines = System.Text.Encoding.UTF8.GetString(before).Split('\n');
            string[] afterLines = System.Text.Encoding.UTF8.GetString(after).Split('\n');
            int changed = beforeLines.Length == afterLines.Length ? beforeLines.Zip(afterLines).Count(linePair => linePair.First != linePair.Second) : -1;
            return changed == 1 ? Pass("one line changed") : Fail($"{changed} lines changed");
        });

        // The cells of a level that no layer can hold.
        yield return new("levels", Name: "an object out of the order of the layers is a thing", () =>
        {
            JsonObject document = MapDocument();
            ClearCell(document, x: 7, y: 5);
            JsonArray things = Arr(Surface(document)["Things"]);
            foreach ((string className, int number) in new[] { ("Road", 1), ("Hex", 5), ("Terrain", 2) })
            {
                _ = things.Add(new JsonObject().Add("$class", new JsonString(className)).Add("At", Cell(x: 7, y: 5)).Add("Kind", new JsonString($"MapObject[{number}]")));
            }

            // The road is the first object and so it is in its layer. The other two lie above it.
            return OwnRoundTrip(document, (normalized, _) => Code(normalized, layer: "Roads", x: 7, y: 5) != "." && Code(normalized, layer: "Ground", x: 7, y: 5) == "." && string.Join(' ', values: ThingsAt(normalized, x: 7, y: 5)) == "Hex Terrain" ? null : "the order of the cell is lost");
        });
        yield return new("levels", Name: "a number without a resource is a kind", () =>
        {
            JsonObject document = MapDocument();
            _ = Object(Ground(document)["Legend"]).Add("lost", new JsonObject().Add("$class", new JsonString("Hex")).Add("Kind", new JsonString("MapObject[987654321]")));
            EditGround(document, y: 5, static codes => [.. codes[..7], "lost", .. codes[8..]]);
            return OwnRoundTrip(document, (normalized, _) => Object(Ground(normalized)["Legend"])[Code(normalized, layer: "Ground", x: 7, y: 5)] is JsonObject kind && kind["Kind"] is JsonString { Value: "MapObject[987654321]" } ? null : "the kind is lost");
        });
        yield return new("levels", Name: "a cell with nothing on it", () =>
        {
            JsonObject document = MapDocument();
            ClearCell(document, x: 7, y: 5);
            return OwnRoundTrip(document, (normalized, _) => s_layerNames.All(layer => Code(normalized, layer, x: 7, y: 5) == ".") && !ThingsAt(normalized, x: 7, y: 5).Any() ? null : "the cell has an object");
        });

        // Canonical encoding of non-canonical inputs and skipped property 57.
        yield return new("layout", Name: "long table entries and a gap after a Boolean", () =>
        {
            return RoundTrip(HeroListImage(Concat([0x80], I32(1), I32(20), I32(2)), data: Concat([0xAA, 0xBB], [3], "abc"u8.ToArray())), profile: "hero-list", kind: "hero-list",
                inspect: document => GameFiles.Write(document).AsSpan().IndexOf("$layout"u8) < 0 ? null : "$layout survived",
                expectedKind: OriginalMatchKind.Document);
        });
        yield return new("layout", Name: "a noncanonical table order", () =>
        {
            return RoundTrip(HeroListImage([2, 21, 0, 20, 4], data: Concat(I32(7), [3], "abc"u8.ToArray())), profile: "hero-list", kind: "hero-list",
                inspect: document => GameFiles.Write(document).AsSpan().IndexOf("$layout"u8) < 0 ? null : "$layout survived",
                expectedKind: OriginalMatchKind.Document);
        });
        yield return new("layout", Name: "Tutorial property 57 is skipped on read", () => RoundTrip(Game(Tutorial), profile: "world-hsm", kind: "map",
            inspect: document => Root(document).Find("UnknownProperty57") is null ? null : "property 57 survived",
            expectedKind: OriginalMatchKind.Masked));

        // Limits and gzip.
        yield return new("limits", Name: "depth limit", () => Expect(Codes.Limit,
            action: () => GameFiles.Import(Game(Map), profile: FindProfile("world-hsm"), kind: "map", fileName: null, limits: new FormatLimits { Depth = 4 }), inspect: Located));
        yield return new("limits", Name: "node limit", () => Expect(Codes.Limit,
            action: () => GameFiles.Import(Game(Map), profile: FindProfile("world-hsm"), kind: "map", fileName: null, limits: new FormatLimits { Nodes = 1_000 }), inspect: Located));
        yield return new("limits", Name: "collection limit", () => Expect(Codes.Limit,
            action: () => GameFiles.Import(Game(Map), profile: FindProfile("world-hsm"), kind: "map", fileName: null, limits: new FormatLimits { CollectionItems = 100 }), inspect: Located));
        yield return new("limits", Name: "string limit", () => Expect(Codes.Limit,
            action: () => GameFiles.Import(Game(Map), profile: FindProfile("world-hsm"), kind: "map", fileName: null, limits: new FormatLimits { StringBytes = 10 }), inspect: Located));
        yield return new("limits", Name: "decompressed size limit", () => Expect(Codes.Compression,
            action: () => GameFiles.Import(Game(Map), profile: FindProfile("world-hsm"), kind: "map", fileName: null, limits: new FormatLimits { DecompressedBytes = 50_000 }), inspect: Located));
        yield return new("limits", Name: "JSON depth limit", () => Expect(Codes.Limit,
            action: () => GameFiles.Read(GameFiles.Write(MapDocument()), fileName: null, limits: new FormatLimits { Depth = 5 }), inspect: Located));
        yield return new("gzip", Name: "a gzip own document reads as own JSON", () =>
        {
            Classification classification = GameFiles.Classify(Gzip(GameFiles.Write(Import(Game(HeroList), profile: "hero-list", kind: "hero-list"))), extension: ".ahl");
            return classification.Format == DetectedFormat.GzipOwnJson ? Pass("gzip own JSON") : Fail(classification.Format.ToString());
        });
        yield return new("gzip", Name: "bounded gzip", () =>
        {
            byte[] bomb = Gzip(new byte[3_000_000]);
            return Expect(Codes.Limit, action: () => GameFiles.Read(bomb, fileName: null, limits: new FormatLimits { DecompressedBytes = 1_000_000 }), inspect: Located);
        });
        yield return new("gzip", Name: "a damaged own document never falls back to binary", () =>
        {
            Classification classification = GameFiles.Classify("{\"$format\": \"OpenAoW\", \"$version\": 1,"u8.ToArray(), extension: ".hsm");
            return classification.Format == DetectedFormat.MalformedOwn ? Pass("malformed own input") : Fail(classification.Format.ToString());
        });

        // JSON diagnostics.
        yield return new("diagnostics", Name: "duplicate JSON member with both locations", () => Expect(Codes.Duplicate,
            action: () => GameFiles.Read("{\n  \"$format\": \"OpenAoW\",\n  \"$format\": \"OpenAoW\"\n}\n"u8.ToArray(), fileName: "dup.ahl"),
            diagnostic => diagnostic.Span.Line == 3 && diagnostic.Span.Column == 3 && diagnostic.Message.Contains("2:3", comparisonType: StringComparison.Ordinal) ? null : "wrong locations"));
        yield return new("diagnostics", Name: "a valid-JSON semantic error points at the value", () =>
        {
            JsonObject document = Import(Game(HeroList), profile: "hero-list", kind: "hero-list");
            Set(Root(document), "NextLibraryId", new JsonString("seven"));
            byte[] text = GameFiles.Write(document);
            int line = System.Text.Encoding.UTF8.GetString(text).Split('\n').ToList().FindIndex(writtenLine => writtenLine.Contains("\"seven\"", comparisonType: StringComparison.Ordinal)) + 1;
            return Expect(Codes.Type, action: () => GameFiles.Export(Parse(text)),
                diag => diag.Span.Line == line && diag.Path == "root.NextLibraryId" ? null : $"expected line {line}");
        });
        yield return new("diagnostics", Name: "a binary error gives the offset and the profile", () =>
            Expect(Codes.UnknownProperty, action: () => GameFiles.Import(HeroListImage([1, 99, 0], data: I32(5)), profile: FindProfile("hero-list"), kind: "hero-list", fileName: "bad.ahl"),
                diagnostic => diagnostic.Offset is not null && diagnostic.Profile == "hero-list" && !diagnostic.Span.IsKnown ? null : "not a binary location"));
        yield return new("diagnostics", Name: "trailing commas and comments fail", () => ExpectAny(
            () => GameFiles.Read("{\"$format\": \"OpenAoW\", }"u8.ToArray()),
            () => GameFiles.Read("{\"$format\": \"OpenAoW\" // c\n}"u8.ToArray())));
        int newer = OwnFormat.CurrentVersion + 1;
        yield return new("diagnostics", Name: "a newer version fails with both numbers", () => Expect(Codes.Version,
            action: () => GameFiles.Read(System.Text.Encoding.UTF8.GetBytes($"{{\"$format\": \"OpenAoW\", \"$version\": {newer}}}")),
            diagnostic => diagnostic.Message.Contains($"version {newer}", comparisonType: StringComparison.Ordinal)
                && diagnostic.Message.Contains($"supported version {OwnFormat.CurrentVersion}", comparisonType: StringComparison.Ordinal)
                ? null : "the numbers are missing"));

        int older = OwnFormat.CurrentVersion - 1;
        yield return new("diagnostics", Name: "an older version fails and asks for a new conversion", () => Expect(Codes.Version,
            action: () => GameFiles.Read(System.Text.Encoding.UTF8.GetBytes($"{{\"$format\": \"OpenAoW\", \"$version\": {older}, \"$kind\": \"map\"}}")),
            diagnostic => diagnostic.Message.Contains($"version {older}", comparisonType: StringComparison.Ordinal)
                && diagnostic.Message.Contains($"supported version {OwnFormat.CurrentVersion}", comparisonType: StringComparison.Ordinal)
                && diagnostic.Message.Contains("Convert the original file again", comparisonType: StringComparison.Ordinal)
                ? null : "the numbers or the advice are missing"));

        // Mapping anchors: document edits reach independently located bytes.
        yield return new("anchors", Name: "seed, day, string, slot and coordinate edits reach their stored ids", Run: Anchors);
        yield return new("legacy", Name: "Valley01 sprite keeps its legacy shape", () =>
            RoundTrip(Game("Scenario/Campaign/Valley01.CSM"), profile: "world-hsm", kind: "campaign-map",
                document => GameFiles.Write(document).AsSpan().IndexOf("UnknownProperty12"u8) >= 0 ? null : "the legacy shape is missing"));

        // Case mappings of the production and diplomatic kinds.
        foreach (Case kindCase in KindCases())
        {
            yield return kindCase;
        }
    }

    private static readonly string[] s_layerNames = ["Ground", "Cover", "Roads"];

    private static JsonObject Surface(JsonObject document) => Object(Object(Object(Root(document)["Map"])["Levels"])["Surface"]);

    private static JsonObject Ground(JsonObject document) => Object(Surface(document)["Ground"]);

    private static JsonArray Cell(int x, int y) => new JsonArray().Add(new JsonInteger(x)).Add(new JsonInteger(y));

    private static string Code(JsonObject document, string layer, int x, int y)
        => Surface(document)[layer] is JsonObject part ? ((JsonString)Arr(part["Rows"]).Items[y]).Value.Split(' ', options: StringSplitOptions.RemoveEmptyEntries)[x] : ".";

    private static bool IsAt(JsonValue thing, int x, int y) => JsonWriter.ToMinimalText(Object(thing)["At"]!) == JsonWriter.ToMinimalText(Cell(x, y));

    private static IEnumerable<string> ThingsAt(JsonObject document, int x, int y)
        => Arr(Surface(document)["Things"]).Items.Where(thing => IsAt(thing, x, y)).Select(static thing => ((JsonString)Object(thing)["$class"]!).Value);

    /// <summary>Takes every object from a cell of the surface.</summary>
    private static void ClearCell(JsonObject document, int x, int y)
    {
        foreach (string layer in s_layerNames)
        {
            if (Surface(document)[layer] is JsonObject part)
            {
                List<JsonValue> rows = Arr(part["Rows"]).Items;
                string[] codes = ((JsonString)rows[y]).Value.Split(' ', options: StringSplitOptions.RemoveEmptyEntries);
                codes[x] = ".";
                rows[y] = new JsonString(string.Join(' ', value: codes));
            }
        }

        _ = Arr(Surface(document)["Things"]).Items.RemoveAll(thing => IsAt(thing, x, y));
    }

    /// <summary>Changes the codes of one row of the ground of the surface.</summary>
    private static void EditGround(JsonObject document, int y, Func<string[], string[]> edit)
    {
        List<JsonValue> rows = Arr(Ground(document)["Rows"]).Items;
        rows[y] = new JsonString(string.Join(' ', value: edit(((JsonString)rows[y]).Value.Split(' ', options: StringSplitOptions.RemoveEmptyEntries))));
    }

    private static Outcome ExpectAny(params Action[] actions)
    {
        foreach (Action action in actions)
        {
            try
            {
                action();
                return Fail("the conversion succeeded");
            }
            catch (ConversionException error)
            {
                if (Located(error.Diagnostic) is string problem)
                {
                    return Fail(problem);
                }
            }
        }
        return Pass("every input failed with a located diagnostic");
    }

    private static byte[] Gzip(byte[] data)
    {
        using MemoryStream output = new();
        using (GZipStream gz = new(output, compressionLevel: CompressionLevel.Fastest, leaveOpen: true))
        {
            gz.Write(data);
        }

        return output.ToArray();
    }

    private static Outcome NonemptyItemList()
    {
        JsonArray items = Arr(Object(Root(MapDocument())["ItemControl"])["Items"]);
        if (items.Items.Count == 0)
        {
            return Fail("the map has no items");
        }

        JsonArray children = new();
        for (int k = 0; k < items.Items.Count; k++)
        {
            JsonObject item = Copy(Envelope("hero-list", profile: "hero-list", root: Object(items.Items[k])));
            _ = children.Add(Object(item["root"]));
        }
        return OwnRoundTrip(Envelope(root: new JsonObject().Add("Name", new JsonString("Fixture items")).Add("LastId", new JsonInteger(items.Items.Count)).Add("Items", children), kind: "item-list", profile: "item-list"));
    }

    private static JsonObject CampaignWithMap()
    {
        JsonObject campaign = Import(Game(Campaign), profile: "campaign", kind: "campaign");
        JsonObject map = Import(Game(Map), profile: "world-hsm", kind: "map");
        JsonObject nested = new JsonObject().Add("$container", map["$container"]!).Add("root", map["root"]!);
        Root(campaign).Members.Insert(1, item: new JsonMember("Map", nested));
        Set(campaign, "$kind", new JsonString("campaign-save"));
        return campaign;
    }

    private static Outcome CampaignSave()
    {
        JsonObject campaign = CampaignWithMap();
        ExportResult exported = GameFiles.Export(Parse(GameFiles.Write(campaign)));
        Outcome result = RoundTrip(exported.Bytes, profile: "campaign", kind: "campaign-save",
            document => GameFiles.Write(document).AsSpan().IndexOf("$layout"u8) < 0 ? null : "$layout survived");
        return result.Matched ? Pass($"canonical nested CFS bytes, {result.Detail}", own: result.OwnDocuments) : result;
    }

    private static Outcome CampaignSaveEdit()
    {
        JsonObject campaign = CampaignWithMap();
        JsonObject map = Object(Root(campaign)["Map"]);
        Set(Object(map["root"]), "Day", new JsonInteger(42));
        ExportResult exported = GameFiles.Export(Parse(GameFiles.Write(campaign)));
        JsonValue? day = Object(Object(Root(Import(exported.Bytes, profile: "campaign", kind: "campaign-save"))["Map"])["root"])["Day"];
        return day is not JsonInteger { Value: 42 } ? Fail("the edit was lost") : RoundTrip(exported.Bytes, profile: "campaign", kind: "campaign-save");
    }

    /// <summary>
    /// Mapping anchors (own-formats.md 5.1): edits in the document reach the stored ids that an
    /// independent table walk in this method finds, not the codec under test.
    /// </summary>
    private static Outcome Anchors()
    {
        JsonObject document = MapDocument();
        JsonObject root = Root(document);
        Set(root, "DefendersSeed", new JsonInteger(0x1234567));
        Set(root, "Day", new JsonInteger(13));
        Set(root, "Author", new JsonString("Anchor"));
        byte[] payload = Payload(GameFiles.Export(Parse(GameFiles.Write(document))).Bytes);
        Dictionary<int, (int Start, int End)> top = Walk(payload, at: BinaryPrimitives.ReadInt32LittleEndian(payload));
        Dictionary<int, (int Start, int End)> props = Walk(payload, at: top[0].Start);
        int Int32(int id) => BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(props[id].Start, length: 4));
        if (Int32(28) != 0x1234567)
        {
            return Fail("DefendersSeed did not reach id 28");
        }

        if (Int32(19) != 13)
        {
            return Fail("Day did not reach id 19");
        }

        if (props[7].End - props[7].Start != 7 || payload[props[7].Start] != 6)
        {
            return Fail("Author did not reach id 7");
        }

        Dictionary<int, (int Start, int End)> players = Walk(payload, at: props[21].Start);
        Dictionary<int, (int Start, int End)> children = Walk(payload, at: players[1].Start);
        return !children.ContainsKey(0) || !children.ContainsKey(1)
            ? Fail("player slots 0 and 1 are not child ids 0 and 1")
            : Pass("ids 28, 19, 7 and the child slots hold the edited values");
    }

    /// <summary>An independent table walk: id to the byte range of its value.</summary>
    private static Dictionary<int, (int Start, int End)> Walk(byte[] data, int at)
    {
        int shorts = data[at++], longs = 0;
        if ((shorts & 0b1000_0000) != 0)
        {
            shorts &= 0b0111_1111;
            longs = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at));
            at += 4;
        }
        List<(int Id, int Offset)> entries = [];
        for (int i = 0; i < shorts; i++, at += 2)
        {
            entries.Add((data[at], data[at + 1]));
        }

        for (int i = 0; i < longs; i++, at += 8)
        {
            entries.Add((BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at)), BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at + 4))));
        }

        List<int> offsets = [.. entries.Select(entry => entry.Offset).Distinct().Order()];
        Dictionary<int, (int, int)> result = [];
        foreach ((int id, int offset) in entries)
        {
            int offsetIndex = offsets.IndexOf(offset);
            int end = offsetIndex + 1 < offsets.Count ? at + offsets[offsetIndex + 1] : -1;
            result[id] = (at + offset, end);
        }
        return result;
    }
}
