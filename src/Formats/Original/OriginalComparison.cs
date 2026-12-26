using System.Buffers.Binary;
using Aow.Formats.Json;
using Aow.Formats.Schema;
using Aow.Formats.Tree;

namespace Aow.Formats.Original;

/// <summary>How an exported original compares with the source original under check G1.</summary>
public enum OriginalMatchKind
{
    Exact,
    Masked,
    Document,
    Mismatch,
}

/// <summary>Result of comparing an original file with its exported round trip under G1.</summary>
public sealed class OriginalComparisonResult
{
    public required OriginalMatchKind Kind { get; init; }
    public long? FirstDifferenceOffset { get; init; }
    public string? Detail { get; init; }
    public IReadOnlyDictionary<string, long> MaskedBytesByRule { get; init; } = new Dictionary<string, long>(StringComparer.Ordinal);
}

/// <summary>
/// Per-format rule-based comparison for check G1 (own-formats.md 2.5 and 3.3).
/// Compares the original and exported bytes structurally, masking only declared don't-care
/// regions by rule: HSM header reserved bytes and header extensions, HSS header name tail,
/// padding, header extensions and file CRC over changed bytes, ILB header bytes 5 to 7,
/// 16-bit RLE sprite reserved dwords, schema-declared skipped properties, and property tables
/// whose entries carry the same values in a different order or form. When bytes differ due to
/// a non-canonical layout encoding beyond in-place rules (out-of-order property data, gaps,
/// long string prefix below 255, non-canonical run-list or sequence encoding, or nested
/// compression), falls back to canonical document equality. Any other difference fails.
/// </summary>
internal static class OriginalComparison
{
    public const string RuleHsmHeaderReserved = "hsm-header-reserved";
    public const string RuleHsmHeaderExtension = "hsm-header-extension";
    public const string RuleHssHeaderTail = "hss-header-tail";
    public const string RuleHssHeaderExtension = "hss-header-extension";
    public const string RuleFileCrc = "file-crc";
    public const string RuleIlbHeaderPadding = "ilb-header-padding";
    public const string RuleIlbSpriteDword = "ilb-sprite-dword";
    public const string RuleSkippedProperty = "skipped-property";
    public const string RuleTableEntries = "table-entries";

    public static OriginalComparisonResult CompareFile(
        byte[] originalFile,
        byte[] exportedFile,
        FileProfile profile,
        JsonObject originalDocument,
        string kind,
        FormatSchema schema,
        FormatLimits limits)
    {
        byte[] original = profile.Comparable(originalFile, limits);
        byte[] exported = profile.Comparable(exportedFile, limits);
        return CompareComparable(
            original,
            exported: exported,
            profile: profile,
            originalDocument: originalDocument,
            reimportExported: () => GameFiles.Import(exportedFile, profile: profile, kind: kind, fileName: null, limits: limits).Document,
            schema: schema,
            limits: limits);
    }

    public static OriginalComparisonResult CompareImage(
        byte[] originalFile,
        byte[] exportedImage,
        FileProfile profile,
        JsonObject container,
        JsonObject? originalDocument,
        string? kind,
        FormatSchema schema,
        FormatLimits limits)
    {
        byte[] original = profile.Comparable(originalFile, limits);
        byte[] exported = profile.ComparableImage(container, image: exportedImage);
        return CompareComparable(
            original,
            exported: exported,
            profile: profile,
            originalDocument: originalDocument,
            reimportExported: originalDocument is null || kind is null
                ? null
                : () => ReimportEngineImage(exportedImage, profile: profile, container: container, kind: kind, schema: schema, limits: limits),
            schema: schema,
            limits: limits);
    }

    private static JsonObject ReimportEngineImage(
        byte[] exportedImage,
        FileProfile profile,
        JsonObject container,
        string kind,
        FormatSchema schema,
        FormatLimits limits)
    {
        ImportSession session = new()
        {
            Schema = schema,
            Limits = limits,
            LegacyRules = [with(StringComparer.Ordinal)],
        };
        if (profile is HsmProfile mapProfile)
        {
            bool inflated = container["compression"] is JsonString { Value: "cfs" } && container["level"] is JsonInteger { Value: > 0 };
            JsonObject containerCopy = CopyContainer(container);
            (JsonObject importedContainer, JsonObject root) = mapProfile.ImportEnginePayload(exportedImage, container: containerCopy, inflated: inflated, session: session);
            return GameFiles.NewDocument(kind, container: importedContainer, root: root);
        }

        (JsonObject otherContainer, JsonObject otherRoot) = profile.Import(exportedImage, session);
        return GameFiles.NewDocument(kind, container: otherContainer, root: otherRoot);
    }

    private static JsonObject CopyContainer(JsonObject container)
    {
        JsonObject copy = new();
        foreach (JsonMember member in container.Members)
        {
            _ = copy.Add(member.Name, member.Value);
        }

        return copy;
    }

    private static OriginalComparisonResult CompareComparable(
        byte[] original,
        byte[] exported,
        FileProfile profile,
        JsonObject? originalDocument,
        Func<JsonObject>? reimportExported,
        FormatSchema schema,
        FormatLimits limits)
    {
        int common = original.AsSpan().CommonPrefixLength(exported);
        if (common == original.Length && common == exported.Length)
        {
            return new OriginalComparisonResult { Kind = OriginalMatchKind.Exact };
        }

        State state = new(original, exported: exported, schema: schema, limits: limits);
        try
        {
            CompareProfile(state, profile: profile, originalStart: 0, originalEnd: original.Length, exportedStart: 0, exportedEnd: exported.Length, hasCfsPrefix: profile is HsmProfile && Cfs.HasMagic(original));
        }
        catch (ConversionException)
        {
            return new OriginalComparisonResult
            {
                Kind = OriginalMatchKind.Mismatch,
                FirstDifferenceOffset = common,
                Detail = "The exported bytes do not parse as the profile's image.",
            };
        }

        if (state.MismatchOffset is long mismatch)
        {
            return new OriginalComparisonResult
            {
                Kind = OriginalMatchKind.Mismatch,
                FirstDifferenceOffset = mismatch,
                Detail = state.MismatchDetail,
            };
        }

        if (state.NeedsDocumentFallback)
        {
            if (originalDocument is null || reimportExported is null)
            {
                return new OriginalComparisonResult
                {
                    Kind = OriginalMatchKind.Mismatch,
                    FirstDifferenceOffset = common,
                    Detail = "Non-canonical layout differs and no document is available for fallback comparison.",
                };
            }

            try
            {
                JsonObject reimported = reimportExported();
                if (GameFiles.Write(reimported).AsSpan().SequenceEqual(GameFiles.Write(originalDocument)))
                {
                    return new OriginalComparisonResult
                    {
                        Kind = OriginalMatchKind.Document,
                        Detail = state.FallbackReason,
                    };
                }
            }
            catch (ConversionException)
            {
                // Fall through to mismatch below.
            }

            return new OriginalComparisonResult
            {
                Kind = OriginalMatchKind.Mismatch,
                FirstDifferenceOffset = common,
                Detail = "Re-imported document differs from original document.",
            };
        }

        return state.MaskedBytesByRule.Count == 0
            ? new OriginalComparisonResult
            {
                Kind = OriginalMatchKind.Mismatch,
                FirstDifferenceOffset = common,
                Detail = "Bytes differ without a matching rule.",
            }
            : new OriginalComparisonResult
            {
                Kind = OriginalMatchKind.Masked,
                MaskedBytesByRule = state.MaskedBytesByRule,
            };
    }

    private static void CompareProfile(
        State state,
        FileProfile profile,
        int originalStart,
        int originalEnd,
        int exportedStart,
        int exportedEnd,
        bool hasCfsPrefix)
    {
        if (profile is HsmProfile mapProfile)
        {
            CompareHsm(state, profile: mapProfile, originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, hasCfsPrefix: hasCfsPrefix);
            return;
        }

        if (profile is ScenarioSetProfile)
        {
            CompareHss(state, originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd);
            return;
        }

        if (profile is StoredObjectProfile stored)
        {
            if (!CompareTop(state, originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, out int originalRoot, out int exportedRoot))
            {
                return;
            }

            if (originalRoot + 4 > originalEnd || exportedRoot + 4 > exportedEnd)
            {
                state.Fail(originalRoot, detail: "Root class id is truncated.");
                return;
            }

            int originalClassId = BinaryPrimitives.ReadInt32LittleEndian(state.Original.AsSpan(originalRoot));
            int exportedClassId = BinaryPrimitives.ReadInt32LittleEndian(state.Exported.AsSpan(exportedRoot));
            if (originalClassId != exportedClassId)
            {
                state.Fail(originalRoot + state.Original.AsSpan(originalRoot, length: 4).CommonPrefixLength(state.Exported.AsSpan(exportedRoot, length: 4)), detail: "Root class id differs.");
                return;
            }

            SchemaClass? classValue = state.Schema.Resolve(stored.Engine, classId: originalClassId);
            if (classValue is null)
            {
                state.Fail(originalRoot, detail: "Unknown root class id.");
                return;
            }

            CompareObject(state, engine: stored.Engine, classValue: classValue, originalStart: originalRoot + 4, originalEnd: originalEnd, exportedStart: exportedRoot + 4, exportedEnd: exportedEnd);
            return;
        }

        if (profile is WrittenObjectProfile written)
        {
            if (!CompareTop(state, originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, out int originalRoot, out int exportedRoot))
            {
                return;
            }

            CompareObject(state, engine: written.Engine, classValue: state.Schema.Get(written.RootFamily), originalStart: originalRoot, originalEnd: originalEnd, exportedStart: exportedRoot, exportedEnd: exportedEnd);
            return;
        }

        state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: "Unsupported profile.");
    }

    private static void CompareHsm(
        State state,
        HsmProfile profile,
        int originalStart,
        int originalEnd,
        int exportedStart,
        int exportedEnd,
        bool hasCfsPrefix)
    {
        if (hasCfsPrefix)
        {
            if (originalEnd - originalStart < 5 || exportedEnd - exportedStart < 5)
            {
                state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: "CFS prefix is truncated.");
                return;
            }

            ReadOnlySpan<byte> originalPrefix = state.Original.AsSpan(originalStart, length: 5);
            ReadOnlySpan<byte> exportedPrefix = state.Exported.AsSpan(exportedStart, length: 5);
            if (!originalPrefix.SequenceEqual(exportedPrefix))
            {
                state.Fail(originalStart + originalPrefix.CommonPrefixLength(exportedPrefix), detail: "CFS prefix differs.");
                return;
            }

            originalStart += 5;
            exportedStart += 5;
        }
        else if (exportedEnd - exportedStart >= 5 && Cfs.HasMagic(state.Exported.AsSpan(exportedStart)))
        {
            state.Fail(originalStart, detail: "CFS prefix differs.");
            return;
        }

        if (originalEnd - originalStart < 16 || exportedEnd - exportedStart < 16)
        {
            state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: "HSM header is truncated.");
            return;
        }

        int originalHeaderLength = BinaryPrimitives.ReadInt32LittleEndian(state.Original.AsSpan(originalStart));
        int exportedHeaderLength = BinaryPrimitives.ReadInt32LittleEndian(state.Exported.AsSpan(exportedStart));
        if (originalHeaderLength < 16 || originalStart + originalHeaderLength > originalEnd || exportedHeaderLength != 16 || exportedStart + exportedHeaderLength > exportedEnd)
        {
            state.Fail(originalStart, detail: "HSM header size differs.");
            return;
        }

        if (!state.Original.AsSpan(originalStart + 4, length: 4).SequenceEqual(state.Exported.AsSpan(exportedStart + 4, length: 4)))
        {
            state.Fail(originalStart + 4 + state.Original.AsSpan(originalStart + 4, length: 4).CommonPrefixLength(state.Exported.AsSpan(exportedStart + 4, length: 4)), detail: "HSM magic differs.");
            return;
        }

        ReadOnlySpan<byte> originalReserved = state.Original.AsSpan(originalStart + 8, length: 4);
        ReadOnlySpan<byte> exportedReserved = state.Exported.AsSpan(exportedStart + 8, length: 4);
        if (!originalReserved.SequenceEqual(exportedReserved))
        {
            if (exportedReserved.ContainsAnyExcept((byte)0))
            {
                state.Fail(originalStart + 8 + originalReserved.CommonPrefixLength(exportedReserved), detail: "Exported HSM reserved field is not zero.");
                return;
            }

            state.Mask(RuleHsmHeaderReserved, bytes: 4);
        }

        int originalClassId = BinaryPrimitives.ReadInt32LittleEndian(state.Original.AsSpan(originalStart + 12));
        int exportedClassId = BinaryPrimitives.ReadInt32LittleEndian(state.Exported.AsSpan(exportedStart + 12));
        if (originalClassId != exportedClassId)
        {
            state.Fail(originalStart + 12 + state.Original.AsSpan(originalStart + 12, length: 4).CommonPrefixLength(state.Exported.AsSpan(exportedStart + 12, length: 4)), detail: "HSM root class id differs.");
            return;
        }

        if (originalHeaderLength > 16)
        {
            state.Mask(RuleHsmHeaderExtension, bytes: originalHeaderLength - 16);
        }

        SchemaClass? classValue = state.Schema.Resolve(profile.Engine, classId: originalClassId);
        if (classValue is null)
        {
            state.Fail(originalStart + 12, detail: "Unknown HSM root class id.");
            return;
        }

        if (!CompareTop(state, originalStart: originalStart + originalHeaderLength, originalEnd: originalEnd, exportedStart: exportedStart + exportedHeaderLength, exportedEnd: exportedEnd, out int originalRoot, out int exportedRoot))
        {
            return;
        }

        CompareObject(state, engine: profile.Engine, classValue: classValue, originalStart: originalRoot, originalEnd: originalEnd, exportedStart: exportedRoot, exportedEnd: exportedEnd);
    }

    private static void CompareHss(State state, int originalStart, int originalEnd, int exportedStart, int exportedEnd)
    {
        const int HeaderSize = 52;
        if (originalEnd - originalStart < HeaderSize + 4 || exportedEnd - exportedStart < HeaderSize + 4)
        {
            state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: "HSS header is truncated.");
            return;
        }

        int originalHeaderLength = BinaryPrimitives.ReadInt32LittleEndian(state.Original.AsSpan(originalStart));
        int exportedHeaderLength = BinaryPrimitives.ReadInt32LittleEndian(state.Exported.AsSpan(exportedStart));
        if (originalHeaderLength < HeaderSize || originalStart + originalHeaderLength > originalEnd - 4 || exportedHeaderLength != HeaderSize || exportedStart + exportedHeaderLength > exportedEnd - 4)
        {
            state.Fail(originalStart, detail: "HSS header size differs.");
            return;
        }

        // Identifier (4..8) and name length (9).
        ReadOnlySpan<byte> originalId = state.Original.AsSpan(originalStart + 4, length: 6);
        ReadOnlySpan<byte> exportedId = state.Exported.AsSpan(exportedStart + 4, length: 6);
        if (!originalId.SequenceEqual(exportedId))
        {
            state.Fail(originalStart + 4 + originalId.CommonPrefixLength(exportedId), detail: "HSS identifier or name length differs.");
            return;
        }

        int nameLength = state.Original[originalStart + 9];
        if (nameLength > 40)
        {
            state.Fail(originalStart + 9, detail: "HSS name length exceeds 40.");
            return;
        }

        ReadOnlySpan<byte> originalName = state.Original.AsSpan(originalStart + 10, length: nameLength);
        ReadOnlySpan<byte> exportedName = state.Exported.AsSpan(exportedStart + 10, length: nameLength);
        if (!originalName.SequenceEqual(exportedName))
        {
            state.Fail(originalStart + 10 + originalName.CommonPrefixLength(exportedName), detail: "HSS header name differs.");
            return;
        }

        int tailOffset = 10 + nameLength;
        int tailLength = HeaderSize - tailOffset;
        ReadOnlySpan<byte> originalTail = state.Original.AsSpan(originalStart + tailOffset, length: tailLength);
        ReadOnlySpan<byte> exportedTail = state.Exported.AsSpan(exportedStart + tailOffset, length: tailLength);
        if (!originalTail.SequenceEqual(exportedTail))
        {
            if (exportedTail.ContainsAnyExcept((byte)0))
            {
                state.Fail(originalStart + tailOffset + originalTail.CommonPrefixLength(exportedTail), detail: "Exported HSS header tail is not zero.");
                return;
            }

            state.Mask(RuleHssHeaderTail, bytes: tailLength);
        }

        if (originalHeaderLength > HeaderSize)
        {
            state.Mask(RuleHssHeaderExtension, bytes: originalHeaderLength - HeaderSize);
        }

        int originalBodyEnd = originalEnd - 4;
        int exportedBodyEnd = exportedEnd - 4;
        if (!CompareTop(state, originalStart: originalStart + originalHeaderLength, originalEnd: originalBodyEnd, exportedStart: exportedStart + exportedHeaderLength, exportedEnd: exportedBodyEnd, out int originalRoot, out int exportedRoot))
        {
            return;
        }

        CompareObject(state, engine: "game", classValue: state.Schema.Get("GamePack"), originalStart: originalRoot, originalEnd: originalBodyEnd, exportedStart: exportedRoot, exportedEnd: exportedBodyEnd);
        if (state.Stopped)
        {
            return;
        }

        ReadOnlySpan<byte> originalCrcBytes = state.Original.AsSpan(originalBodyEnd, length: 4);
        ReadOnlySpan<byte> exportedCrcBytes = state.Exported.AsSpan(exportedBodyEnd, length: 4);
        if (!originalCrcBytes.SequenceEqual(exportedCrcBytes))
        {
            uint originalCrc = BinaryPrimitives.ReadUInt32LittleEndian(originalCrcBytes);
            uint exportedCrc = BinaryPrimitives.ReadUInt32LittleEndian(exportedCrcBytes);
            uint computedOriginal = Crc32.Compute(state.Original.AsSpan(originalStart, length: originalBodyEnd - originalStart));
            uint computedExported = Crc32.Compute(state.Exported.AsSpan(exportedStart, length: exportedBodyEnd - exportedStart));
            if (state.MaskedBytesByRule.Count == 0 || originalCrc != computedOriginal || exportedCrc != computedExported)
            {
                state.Fail(originalBodyEnd + originalCrcBytes.CommonPrefixLength(exportedCrcBytes), detail: "HSS checksum differs without a declared change in its covered bytes.");
                return;
            }

            state.Mask(RuleFileCrc, bytes: 4);
        }
    }

    private static bool CompareTop(
        State state,
        int originalStart,
        int originalEnd,
        int exportedStart,
        int exportedEnd,
        out int originalRoot,
        out int exportedRoot)
    {
        originalRoot = 0;
        exportedRoot = 0;
        PropertyTable originalTable = PropertyTable.Read(state.OriginalContext("game"), start: originalStart, end: originalEnd, path: DocumentNodePath.Envelope);
        PropertyTable exportedTable = PropertyTable.Read(state.ExportedContext("game"), start: exportedStart, end: exportedEnd, path: DocumentNodePath.Envelope);
        if (originalTable.Entries.Count != 1 || originalTable.Entries[0].Id != 0 || exportedTable.Entries.Count != 1 || exportedTable.Entries[0].Id != 0)
        {
            state.Fail(originalStart, detail: "Outer table does not hold only id 0.");
            return false;
        }

        TableEntry originalEntry = originalTable.Entries[0];
        TableEntry exportedEntry = exportedTable.Entries[0];
        if (originalEntry.Offset != 0)
        {
            state.Fallback("outer-gap");
            return false;
        }

        if (exportedEntry.Offset != 0 || exportedEntry.Long || exportedTable.EmptyLongMarker)
        {
            state.Fail(originalStart, detail: "Exported outer table is not canonical.");
            return false;
        }

        if (originalEntry.Long || originalTable.EmptyLongMarker)
        {
            int originalLength = originalTable.DataBase - originalStart;
            int exportedLength = exportedTable.DataBase - exportedStart;
            state.Mask(RuleTableEntries, bytes: Math.Max(originalLength, exportedLength));
        }

        originalRoot = originalTable.DataBase + originalEntry.Offset;
        exportedRoot = exportedTable.DataBase + exportedEntry.Offset;
        return true;
    }

    private sealed record EntrySlice(TableEntry Entry, SchemaProperty? Property, int Start, int End)
    {
        // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
        public override int GetHashCode()
            => throw new NotSupportedException("EntrySlice does not support identity hashing on the game thread (issue 417).");
    }

    private static void CompareObject(
        State state,
        string engine,
        SchemaClass classValue,
        int originalStart,
        int originalEnd,
        int exportedStart,
        int exportedEnd)
    {
        if (state.Original.AsSpan(originalStart, length: originalEnd - originalStart)
            .SequenceEqual(state.Exported.AsSpan(exportedStart, length: exportedEnd - exportedStart)))
        {
            return;
        }

        PropertyTable originalTable = PropertyTable.Read(state.OriginalContext(engine), start: originalStart, end: originalEnd, path: DocumentNodePath.Root);
        PropertyTable exportedTable = PropertyTable.Read(state.ExportedContext(engine), start: exportedStart, end: exportedEnd, path: DocumentNodePath.Root);

        int originalBase = originalTable.DataBase;
        int originalLength = originalEnd - originalBase;
        int[] originalBoundaries = [.. originalTable.Entries.Select(entry => entry.Offset).Append(originalLength).Distinct().Order()];

        List<EntrySlice> originalSlots = [with(originalTable.Entries.Count)];
        List<EntrySlice> originalSkipped = [];
        HashSet<int> originalValuedOffsets = [];
        foreach (TableEntry entry in originalTable.Entries)
        {
            if (classValue.IsSkippedId(entry.Id))
            {
                originalSkipped.Add(new EntrySlice(entry, Property: null, Start: originalBase + entry.Offset, End: originalBase + entry.Offset));
                continue;
            }

            SchemaProperty? prop = classValue.PropertyById(entry.Id);
            if (prop is null)
            {
                state.Fail(originalBase + entry.Offset, detail: $"Class {classValue.Name} has no property {entry.Id}.");
                return;
            }

            int slotStart = originalBase + entry.Offset;
            int slotEnd = slotStart;
            if (!prop.Codec.ZeroSize)
            {
                int next = Array.BinarySearch(originalBoundaries, value: entry.Offset);
                slotEnd = originalBase + (next + 1 < originalBoundaries.Length ? originalBoundaries[next + 1] : originalLength);
                _ = originalValuedOffsets.Add(entry.Offset);
            }

            originalSlots.Add(new EntrySlice(entry, Property: prop, Start: slotStart, End: slotEnd));
        }

        // Compute spans of skipped entries: if no valued property starts at the skipped offset,
        // its data runs to the next boundary.
        long skippedDataBytes = 0;
        for (int i = 0; i < originalSkipped.Count; i++)
        {
            EntrySlice skipped = originalSkipped[i];
            if (!originalValuedOffsets.Contains(skipped.Entry.Offset))
            {
                int next = Array.BinarySearch(originalBoundaries, value: skipped.Entry.Offset);
                int skippedEnd = originalBase + (next + 1 < originalBoundaries.Length ? originalBoundaries[next + 1] : originalLength);
                originalSkipped[i] = skipped with { End = skippedEnd };
                skippedDataBytes += skippedEnd - skipped.Start;
            }
        }

        // Check for unclaimed gap bytes in original data.
        int cursor = originalBase;
        foreach (EntrySlice slice in originalSlots.Concat(originalSkipped).Where(slot => slot.End > slot.Start).OrderBy(slot => slot.Start))
        {
            if (slice.Start > cursor)
            {
                state.Fallback("gaps");
                return;
            }

            cursor = Math.Max(cursor, slice.End);
        }

        if (cursor < originalEnd)
        {
            state.Fallback("gaps");
            return;
        }

        int exportedBase = exportedTable.DataBase;
        int exportedLength = exportedEnd - exportedBase;
        int[] exportedBoundaries = [.. exportedTable.Entries.Select(entry => entry.Offset).Append(exportedLength).Distinct().Order()];
        List<EntrySlice> exportedSlots = [with(exportedTable.Entries.Count)];
        foreach (TableEntry entry in exportedTable.Entries)
        {
            SchemaProperty? prop = classValue.PropertyById(entry.Id);
            if (prop is null)
            {
                state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: $"Exported class {classValue.Name} has unknown property {entry.Id}.");
                return;
            }

            int slotStart = exportedBase + entry.Offset;
            int slotEnd = slotStart;
            if (!prop.Codec.ZeroSize)
            {
                int next = Array.BinarySearch(exportedBoundaries, value: entry.Offset);
                slotEnd = exportedBase + (next + 1 < exportedBoundaries.Length ? exportedBoundaries[next + 1] : exportedLength);
            }

            exportedSlots.Add(new EntrySlice(entry, Property: prop, Start: slotStart, End: slotEnd));
        }

        if (originalSlots.Count != exportedSlots.Count)
        {
            state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: $"Property count differs on {classValue.Name}.");
            return;
        }

        List<EntrySlice> originalOrdered = [.. originalSlots.OrderBy(slot => slot.Entry.Offset).ThenBy(slot => slot.End > slot.Start ? 1 : 0).ThenBy(slot => slot.Entry.Index)];
        List<EntrySlice> exportedOrdered = [.. exportedSlots.OrderBy(slot => slot.Entry.Offset).ThenBy(slot => slot.End > slot.Start ? 1 : 0).ThenBy(slot => slot.Entry.Index)];

        // Check whether properties appear in the same data order.
        bool sameDataOrder = true;
        for (int i = 0; i < originalOrdered.Count; i++)
        {
            EntrySlice originalSlice = originalOrdered[i];
            EntrySlice exportedSlice = exportedOrdered[i];
            bool sameSlot = ReferenceEquals(originalSlice.Property, exportedSlice.Property)
                && (originalSlice.Property is { IsDynamic: true, SlotBase: null } || originalSlice.Entry.Id == exportedSlice.Entry.Id);
            if (!sameSlot)
            {
                sameDataOrder = false;
                break;
            }
        }

        if (!sameDataOrder)
        {
            // Verify the two objects carry the same set of properties before allowing document fallback.
            if (SamePropertyMultiset(originalOrdered, exportedOrdered))
            {
                state.Fallback("data-order");
                return;
            }

            state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: $"Property set differs on {classValue.Name}.");
            return;
        }

        // Compare each property value in order.
        for (int i = 0; i < originalOrdered.Count; i++)
        {
            EntrySlice originalSlice = originalOrdered[i];
            EntrySlice exportedSlice = exportedOrdered[i];
            SchemaProperty prop = originalSlice.Property!;
            CompareValue(
                state,
                engine: engine,
                ownerClass: classValue,
                property: prop,
                entryId: originalSlice.Entry.Id,
                originalStart: originalSlice.Start,
                originalEnd: originalSlice.End,
                exportedStart: exportedSlice.Start,
                exportedEnd: exportedSlice.End);
            if (state.Stopped)
            {
                return;
            }
        }

        // Record table-level rules (skipped-property and table-entries).
        if (originalSkipped.Count != 0)
        {
            long entryBytes = 0;
            foreach (EntrySlice skipped in originalSkipped)
            {
                entryBytes += skipped.Entry.Long ? 8 : 2;
            }

            bool originalHasLong = originalTable.EmptyLongMarker || originalTable.Entries.Any(entry => entry.Long);
            bool exportedHasLong = exportedTable.EmptyLongMarker || exportedTable.Entries.Any(entry => entry.Long);
            if (originalHasLong && !exportedHasLong)
            {
                entryBytes += 4;
            }

            state.Mask(RuleSkippedProperty, bytes: entryBytes + skippedDataBytes);
        }

        // Check whether the remaining non-skipped table entries differ in form, order, empty-long-marker, or sequential ids.
        List<TableEntry> originalNonSkippedTable = [.. originalTable.Entries.Where(entry => !classValue.IsSkippedId(entry.Id))];
        long tableRuleBytes = CountTableRuleDifference(originalNonSkippedTable, originalEmptyLong: originalTable.EmptyLongMarker, exportedTableEntries: exportedTable.Entries, exportedEmptyLong: exportedTable.EmptyLongMarker, originalOrdered, exportedOrdered);
        if (tableRuleBytes > 0)
        {
            state.Mask(RuleTableEntries, bytes: tableRuleBytes);
        }
    }

    private static bool SamePropertyMultiset(List<EntrySlice> left, List<EntrySlice> right)
    {
        // Keyed by the class and property names, unique in a schema. A property key takes the
        // property's identity hash (issue 417).
        Dictionary<(string Class, string Property, int Key), int> counts = [];
        foreach (EntrySlice item in left)
        {
            (string Class, string Property, int Key) key = Key(item);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        foreach (EntrySlice item in right)
        {
            (string Class, string Property, int Key) key = Key(item);
            if (!counts.TryGetValue(key, out int count) || count == 0)
            {
                return false;
            }

            counts[key] = count - 1;
        }

        return true;

        static (string Class, string Property, int Key) Key(EntrySlice item)
            => (item.Property!.Owner.Name, item.Property.Name, item.Property is { IsDynamic: true, SlotBase: null } ? -1 : item.Entry.Id);
    }

    private static long CountTableRuleDifference(
        List<TableEntry> originalTableEntries,
        bool originalEmptyLong,
        IReadOnlyList<TableEntry> exportedTableEntries,
        bool exportedEmptyLong,
        List<EntrySlice> originalOrdered,
        List<EntrySlice> exportedOrdered)
    {
        // Map each original entry index to its paired exported entry index (matching by position in data order).
        Dictionary<int, TableEntry> paired = [with(originalOrdered.Count)];
        for (int i = 0; i < originalOrdered.Count; i++)
        {
            paired[originalOrdered[i].Entry.Index] = exportedOrdered[i].Entry;
        }

        long bytes = 0;
        if (originalEmptyLong != exportedEmptyLong)
        {
            bytes += 4;
        }

        for (int i = 0; i < originalTableEntries.Count; i++)
        {
            TableEntry originalEntry = originalTableEntries[i];
            TableEntry expected = exportedTableEntries[i];
            TableEntry pairedExported = paired[originalEntry.Index];

            // Position in the table differs, or short/long form differs (beyond offset growth forcing long),
            // or a sequential dynamic id was renumbered.
            bool samePosition = pairedExported.Index == expected.Index;
            bool formDiffers = originalEntry.Long != pairedExported.Long && !(originalEntry.Long && !PropertyTable.IsShort(originalEntry.Id, originalEntry.Offset));
            bool idDiffers = originalEntry.Id != pairedExported.Id;
            if (!samePosition || formDiffers)
            {
                bytes += originalEntry.Long ? 8 : 2;
            }
            else if (idDiffers)
            {
                bytes += originalEntry.Long ? 4 : 1;
            }
        }

        return bytes;
    }

    private static void CompareValue(
        State state,
        string engine,
        SchemaClass ownerClass,
        SchemaProperty property,
        int entryId,
        int originalStart,
        int originalEnd,
        int exportedStart,
        int exportedEnd)
    {
        ReadOnlySpan<byte> originalSpan = state.Original.AsSpan(originalStart, length: originalEnd - originalStart);
        ReadOnlySpan<byte> exportedSpan = state.Exported.AsSpan(exportedStart, length: exportedEnd - exportedStart);
        if (originalSpan.SequenceEqual(exportedSpan))
        {
            return;
        }

        switch (property.Codec)
        {
            case ImageLibraryCodec:
                CompareIlb(state, originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd);
                return;

            case FixedObjectCodec fixedObject:
                CompareObject(state, engine: engine, classValue: state.Schema.Get(fixedObject.ClassName), originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd);
                return;

            case CreatedObjectCodec:
                CompareCreated(state, engine: engine, property: property, originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd);
                return;

            case ChildrenCodec:
                CompareChildren(state, engine: engine, property: property, originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd);
                return;

            case MapFieldsCodec:
                CompareMapFields(state, engine: engine, ownerClass: ownerClass, originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd);
                return;

            case CampaignMapCodec:
                CompareCampaignMapEntry(state, property: property, entryId: entryId, originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd);
                return;

            case StringCodec:
                CompareString(state, originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd);
                return;

            case RunListCodec:
            case GroupedListCodec:
            case ImageSequencesCodec:
                CompareValueEncoding(state, engine: engine, property: property, originalStart: originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd);
                return;

            default:
                state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: $"Property {ownerClass.Name}.{property.Name} differs.");
                return;
        }
    }

    private static void CompareIlb(State state, int originalStart, int originalEnd, int exportedStart, int exportedEnd)
    {
        ReadOnlySpan<byte> original = state.Original.AsSpan(originalStart, length: originalEnd - originalStart);
        ReadOnlySpan<byte> exported = state.Exported.AsSpan(exportedStart, length: exportedEnd - exportedStart);
        if (original.Length != exported.Length || ImageLibraryCodec.Problem(original) is not null || ImageLibraryCodec.Problem(exported) is not null)
        {
            state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: "ILB library differs.");
            return;
        }

        List<int> spriteDwords = [];
        _ = ImageLibraryCodec.TryFindSpriteReservedOffsets(original, offsets: spriteDwords);
        spriteDwords.Sort();

        // Walk byte ranges between allowed masks: header bytes 5..7, then each sprite reserved dword.
        int cursor = 0;
        if (!CheckEqualSegment(state, originalStart: originalStart, exportedStart: exportedStart, from: cursor, to: 5))
        {
            return;
        }

        ReadOnlySpan<byte> originalPadding = original.Slice(5, length: 3);
        ReadOnlySpan<byte> exportedPadding = exported.Slice(5, length: 3);
        if (!originalPadding.SequenceEqual(exportedPadding))
        {
            if (exportedPadding.ContainsAnyExcept((byte)0))
            {
                state.Fail(originalStart + 5 + originalPadding.CommonPrefixLength(exportedPadding), detail: "Exported ILB header padding is not zero.");
                return;
            }

            state.Mask(RuleIlbHeaderPadding, bytes: 3);
        }

        cursor = 8;
        foreach (int offset in spriteDwords)
        {
            if (offset < cursor || offset + 4 > original.Length)
            {
                continue;
            }

            if (!CheckEqualSegment(state, originalStart: originalStart, exportedStart: exportedStart, from: cursor, to: offset))
            {
                return;
            }

            ReadOnlySpan<byte> originalDword = original.Slice(offset, length: 4);
            ReadOnlySpan<byte> exportedDword = exported.Slice(offset, length: 4);
            if (!originalDword.SequenceEqual(exportedDword))
            {
                if (exportedDword.ContainsAnyExcept((byte)0))
                {
                    state.Fail(originalStart + offset + originalDword.CommonPrefixLength(exportedDword), detail: "Exported ILB sprite reserved dword is not zero.");
                    return;
                }

                state.Mask(RuleIlbSpriteDword, bytes: 4);
            }

            cursor = offset + 4;
        }

        _ = CheckEqualSegment(state, originalStart: originalStart, exportedStart: exportedStart, from: cursor, to: original.Length);
    }

    private static bool CheckEqualSegment(State state, int originalStart, int exportedStart, int from, int to)
    {
        if (to <= from)
        {
            return true;
        }

        ReadOnlySpan<byte> originalSegment = state.Original.AsSpan(originalStart + from, length: to - from);
        ReadOnlySpan<byte> exportedSegment = state.Exported.AsSpan(exportedStart + from, length: to - from);
        if (originalSegment.SequenceEqual(exportedSegment))
        {
            return true;
        }

        state.Fail(originalStart + from + originalSegment.CommonPrefixLength(exportedSegment), detail: "ILB library differs outside declared don't-care regions.");
        return false;
    }

    private static void CompareCreated(
        State state,
        string engine,
        SchemaProperty property,
        int originalStart,
        int originalEnd,
        int exportedStart,
        int exportedEnd)
    {
        if (originalEnd - originalStart < 4 || exportedEnd - exportedStart < 4)
        {
            state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: "Created object class id is truncated.");
            return;
        }

        int originalClassId = BinaryPrimitives.ReadInt32LittleEndian(state.Original.AsSpan(originalStart));
        int exportedClassId = BinaryPrimitives.ReadInt32LittleEndian(state.Exported.AsSpan(exportedStart));
        if (originalClassId != exportedClassId)
        {
            state.Fail(originalStart + state.Original.AsSpan(originalStart, length: 4).CommonPrefixLength(state.Exported.AsSpan(exportedStart, length: 4)), detail: "Created object class id differs.");
            return;
        }

        if (originalClassId == 0)
        {
            state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: "Nil object differs.");
            return;
        }

        SchemaClass? classValue = state.Schema.Resolve(engine, classId: originalClassId);
        if (classValue is null)
        {
            state.Fail(originalStart, detail: "Unknown created object class id.");
            return;
        }

        (string Rule, SchemaClass Shape)? legacy = state.Schema.LegacyShape($"{property.Owner.Name}.{property.Name}", className: classValue.Name);
        CompareObject(state, engine: engine, classValue: legacy?.Shape ?? classValue, originalStart: originalStart + 4, originalEnd: originalEnd, exportedStart: exportedStart + 4, exportedEnd: exportedEnd);
    }

    private static void CompareChildren(
        State state,
        string engine,
        SchemaProperty property,
        int originalStart,
        int originalEnd,
        int exportedStart,
        int exportedEnd)
    {
        PropertyTable originalTable = PropertyTable.Read(state.OriginalContext(engine), start: originalStart, end: originalEnd, path: DocumentNodePath.Root);
        PropertyTable exportedTable = PropertyTable.Read(state.ExportedContext(engine), start: exportedStart, end: exportedEnd, path: DocumentNodePath.Root);
        if (originalTable.Entries.Count != exportedTable.Entries.Count)
        {
            state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: "Children count differs.");
            return;
        }

        int originalBase = originalTable.DataBase;
        int originalLength = originalEnd - originalBase;
        int[] originalBounds = [.. originalTable.Entries.Select(child => child.Offset).Append(originalLength).Distinct().Order()];
        List<EntrySlice> originalOrdered = [with(originalTable.Entries.Count)];
        int cursor = 0;
        foreach (TableEntry entry in originalTable.Entries.OrderBy(child => child.Offset).ThenBy(child => child.Index))
        {
            if (entry.Offset > cursor)
            {
                state.Fallback("children-gaps");
                return;
            }

            int next = PropertyTable.FollowingBoundary(originalBounds, offset: entry.Offset);
            if (next < 0)
            {
                state.FailLeaf(originalStart, originalEnd, exportedStart, exportedEnd, detail: $"Child {entry.Id} starts at the end of its data.");
                return;
            }
            originalOrdered.Add(new EntrySlice(entry, Property: property, Start: originalBase + entry.Offset, End: originalBase + next));
            cursor = next;
        }

        if (cursor < originalLength)
        {
            state.Fallback("children-gaps");
            return;
        }

        int exportedBase = exportedTable.DataBase;
        int exportedLength = exportedEnd - exportedBase;
        int[] exportedBounds = [.. exportedTable.Entries.Select(child => child.Offset).Append(exportedLength).Distinct().Order()];
        List<EntrySlice> exportedOrdered = [with(exportedTable.Entries.Count)];
        foreach (TableEntry entry in exportedTable.Entries.OrderBy(static entry => entry.Offset).ThenBy(static entry => entry.Index))
        {
            int next = PropertyTable.FollowingBoundary(exportedBounds, offset: entry.Offset);
            if (next < 0)
            {
                state.FailLeaf(originalStart, originalEnd, exportedStart, exportedEnd, detail: $"Child {entry.Id} starts at the end of its data.");
                return;
            }
            exportedOrdered.Add(new EntrySlice(entry, Property: property, Start: exportedBase + entry.Offset, End: exportedBase + next));
        }

        for (int i = 0; i < originalOrdered.Count; i++)
        {
            if (originalOrdered[i].Entry.Id != exportedOrdered[i].Entry.Id)
            {
                state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: "Children order differs.");
                return;
            }

            CompareCreated(
                state,
                engine: engine,
                property: property,
                originalStart: originalOrdered[i].Start,
                originalEnd: originalOrdered[i].End,
                exportedStart: exportedOrdered[i].Start,
                exportedEnd: exportedOrdered[i].End);
            if (state.Stopped)
            {
                return;
            }
        }

        long tableRuleBytes = CountTableRuleDifference([.. originalTable.Entries], originalEmptyLong: originalTable.EmptyLongMarker, exportedTableEntries: exportedTable.Entries, exportedEmptyLong: exportedTable.EmptyLongMarker, originalOrdered, exportedOrdered);
        if (tableRuleBytes > 0)
        {
            state.Mask(RuleTableEntries, bytes: tableRuleBytes);
        }
    }

    private static void CompareMapFields(
        State state,
        string engine,
        SchemaClass ownerClass,
        int originalStart,
        int originalEnd,
        int exportedStart,
        int exportedEnd)
    {
        SchemaClass fieldClass = state.Schema.Get(ownerClass.FieldClass ?? "MapField");
        int originalOffset = originalStart;
        int exportedOffset = exportedStart;
        while (originalOffset < originalEnd && exportedOffset < exportedEnd)
        {
            if (originalOffset + 4 > originalEnd || exportedOffset + 4 > exportedEnd)
            {
                state.FailLeaf(originalOffset, originalEnd: originalEnd, exportedStart: exportedOffset, exportedEnd: exportedEnd, detail: "Map field length is truncated.");
                return;
            }

            int originalLength = BinaryPrimitives.ReadInt32LittleEndian(state.Original.AsSpan(originalOffset));
            int exportedLength = BinaryPrimitives.ReadInt32LittleEndian(state.Exported.AsSpan(exportedOffset));
            if (originalLength <= 0 || originalOffset + 4L + originalLength > originalEnd || exportedLength <= 0 || exportedOffset + 4L + exportedLength > exportedEnd)
            {
                state.Fail(originalOffset, detail: "Map field length is invalid.");
                return;
            }

            CompareObject(
                state,
                engine: engine,
                classValue: fieldClass,
                originalStart: originalOffset + 4,
                originalEnd: originalOffset + 4 + originalLength,
                exportedStart: exportedOffset + 4,
                exportedEnd: exportedOffset + 4 + exportedLength);
            if (state.Stopped)
            {
                return;
            }

            originalOffset += 4 + originalLength;
            exportedOffset += 4 + exportedLength;
        }

        if (originalOffset != originalEnd || exportedOffset != exportedEnd)
        {
            state.FailLeaf(originalOffset, originalEnd: originalEnd, exportedStart: exportedOffset, exportedEnd: exportedEnd, detail: "Map field count differs.");
        }
    }

    private static void CompareCampaignMapEntry(
        State state,
        SchemaProperty property,
        int entryId,
        int originalStart,
        int originalEnd,
        int exportedStart,
        int exportedEnd)
    {
        // Size (id 5) or compressed bytes (id 6): deflate output can differ in length and bytes
        // even for identical inflated payloads, so verify via document fallback.
        if (entryId == property.Id && originalEnd - originalStart == 4 && exportedEnd - exportedStart == 4)
        {
            state.Fallback("nested-compression");
            return;
        }

        if (entryId == property.DataId
            && originalEnd - originalStart >= 5
            && exportedEnd - exportedStart >= 5
            && Cfs.HasMagic(state.Original.AsSpan(originalStart))
            && state.Original.AsSpan(originalStart, length: 5).SequenceEqual(state.Exported.AsSpan(exportedStart, length: 5))
            && state.Original[originalStart + 4] != 0)
        {
            state.Fallback("nested-compression");
            return;
        }

        state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: "Campaign map entry differs.");
    }

    private static void CompareString(State state, int originalStart, int originalEnd, int exportedStart, int exportedEnd)
    {
        // A long 5-byte prefix (0xFF + 4-byte length) for a string shorter than 255 bytes.
        ReadOnlySpan<byte> original = state.Original.AsSpan(originalStart, length: originalEnd - originalStart);
        ReadOnlySpan<byte> exported = state.Exported.AsSpan(exportedStart, length: exportedEnd - exportedStart);
        if (original.Length >= 5 && original[0] == 255 && exported.Length >= 1 && exported[0] < 255)
        {
            int originalLength = BinaryPrimitives.ReadInt32LittleEndian(original[1..]);
            if (originalLength == exported[0] && original.Length == 5 + originalLength && exported.Length == 1 + originalLength && original[5..].SequenceEqual(exported[1..]))
            {
                state.Fallback("long-string-prefix");
                return;
            }
        }

        state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: "String value differs.");
    }

    private static void CompareValueEncoding(
        State state,
        string engine,
        SchemaProperty property,
        int originalStart,
        int originalEnd,
        int exportedStart,
        int exportedEnd)
    {
        try
        {
            byte[] originalDocument = ValueDocument(property, context: state.OriginalContext(engine), start: originalStart, end: originalEnd);
            byte[] exportedDocument = ValueDocument(property, context: state.ExportedContext(engine), start: exportedStart, end: exportedEnd);
            if (originalDocument.AsSpan().SequenceEqual(exportedDocument))
            {
                state.Fallback("value-encoding");
                return;
            }
        }
        catch (ConversionException)
        {
            // Fall through to mismatch below.
        }

        state.FailLeaf(originalStart, originalEnd: originalEnd, exportedStart: exportedStart, exportedEnd: exportedEnd, detail: $"Property {property.Owner.Name}.{property.Name} differs.");
    }

    /// <summary>The document text of one stored value.</summary>
    private static byte[] ValueDocument(SchemaProperty property, DecodeContext context, int start, int end)
    {
        ImageFrame frame = new() { Property = property, Id = property.Id ?? 0, Path = DocumentNodePath.Root };
        TreeValue value = property.Codec.ReadImage(context, start, end, frame);
        return JsonWriter.ToUtf8(property.Codec.WriteTree(value, site: frame.Document(context)) ?? new JsonNull());
    }

    private sealed class State(byte[] original, byte[] exported, FormatSchema schema, FormatLimits limits)
    {
        public byte[] Original { get; } = original;
        public byte[] Exported { get; } = exported;
        public FormatSchema Schema { get; } = schema;
        public FormatLimits Limits { get; } = limits;
        public Dictionary<string, long> MaskedBytesByRule { get; } = [with(StringComparer.Ordinal)];
        public long? MismatchOffset { get; private set; }
        public string? MismatchDetail { get; private set; }
        public bool NeedsDocumentFallback { get; private set; }
        public string? FallbackReason { get; private set; }

        public bool Stopped => MismatchOffset is not null || NeedsDocumentFallback;

        public DecodeContext OriginalContext(string engine) => new(Original, Schema, engine, profile: "g1", file: null, limits: Limits);

        public DecodeContext ExportedContext(string engine) => new(Exported, Schema, engine, profile: "g1", file: null, limits: Limits);

        public void Mask(string rule, long bytes)
        {
            if (bytes > 0)
            {
                MaskedBytesByRule[rule] = MaskedBytesByRule.GetValueOrDefault(rule) + bytes;
            }
        }

        public void Fallback(string reason)
        {
            NeedsDocumentFallback = true;
            FallbackReason ??= reason;
        }

        public void Fail(long offset, string detail)
        {
            MismatchOffset = offset;
            MismatchDetail = detail;
        }

        public void FailLeaf(int originalStart, int originalEnd, int exportedStart, int exportedEnd, string detail)
        {
            int common = Original.AsSpan(originalStart, length: originalEnd - originalStart)
                .CommonPrefixLength(Exported.AsSpan(exportedStart, length: exportedEnd - exportedStart));
            Fail(originalStart + common, detail);
        }
    }
}
