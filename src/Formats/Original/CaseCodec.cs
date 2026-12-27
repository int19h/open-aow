using System.Buffers.Binary;
using System.Globalization;
using Aow.Formats.Json;
using Aow.Formats.Mapping;
using Aow.Formats.Schema;
using Aow.Formats.Tree;

namespace Aow.Formats.Original;

/// <summary>
/// The document form of a mapped class (own-formats.md 2.3): `$case` names the case by its
/// registration key and the case fields hold the stored members the case keeps with their stored
/// presence. Unused stored members are constant 0 in 1.36: members an original reader acts on are
/// refused when nonzero on load, and the rest are ignored on load and omitted (0) on save. An
/// unknown key keeps the discriminator and every value in the unknown case.
/// </summary>
internal static class CaseCodec
{
    private static ConversionException Missing(SchemaClass classValue, SchemaMapping mapping, string? file, long offset, DocumentNodePath path)
        => new(new FormatDiagnostic(Codes.Mapping, Message: $"Class {classValue.Name} needs its unit mapping {mapping.Name}, which Aow.Game registers.")
        { File = file, Offset = offset, Path = path.ToString() });

    /// <summary>The number a stored discriminator or field holds: an integer, or little-endian record bytes.</summary>
    private static long Number(JsonValue value) => value switch
    {
        JsonInteger integer => integer.Value,
        JsonString { Value.Length: > 0 and <= 16 } hexText when hexText.Value.Length % 2 == 0 =>
            (long)BinaryPrimitives.ReadUInt64LittleEndian(Convert.FromHexString(hexText.Value).Concat(new byte[8]).Take(8).ToArray()),
        _ => 0,
    };

    private static long TreeNumber(TreeValue value) => value switch
    {
        IntegerNode integer => integer.Value,
        EnumNode enumerated => enumerated.Value,
        BytesNode { Data.Length: > 0 and <= 8 } bytes =>
            (long)BinaryPrimitives.ReadUInt64LittleEndian([.. bytes.Data, .. new byte[8 - bytes.Data.Length]]),
        _ => 0,
    };

    private static JsonValue Stored(SchemaClass classValue, string member, long key)
    {
        PropertyCodec codec = classValue.PropertyByName(member)!.Codec;
        if (codec is DataCodec { Size: int size })
        {
            byte[] bytes = new byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, value: key);
            return new JsonString(HexText.Encode(bytes.AsSpan(0, length: size)));
        }
        return codec is EnumCodec enumerated ? enumerated.MemberText(key, file: null, path: member) : new JsonInteger(key);
    }

    // The value of an enum has a name, and each other discriminator is a number.
    private static long Key(SchemaClass classValue, SchemaMapping mapping, JsonValue stored, DocumentSite site)
        => classValue.PropertyByName(mapping.Discriminator)!.Codec is EnumCodec enumerated ? enumerated.Parse(site.Context, value: stored, site.Path, name: mapping.Discriminator) : Number(stored);

    private static void InsertReserved(JsonObject objectValue, JsonMember member)
    {
        int rank = Array.IndexOf(Reserved.Order, value: member.Name);
        int at = 0;
        while (at < objectValue.Members.Count && objectValue.Members[at].Name.StartsWith('$') && Array.IndexOf(Reserved.Order, value: objectValue.Members[at].Name) < rank)
        {
            at++;
        }

        objectValue.Members.Insert(at, item: member);
    }

    /// <summary>
    /// Turns the stored members of a mapped object into its case. The original leaves out a zero, so a
    /// stored zero that has a name is residue.
    /// </summary>
    public static void ToDocument(SchemaClass classValue, SchemaMapping mapping, JsonObject target, Residue residue, DocumentSite site)
    {
        if (CaseMappings.Find(classValue.Name) is null)
        {
            throw Missing(classValue, mapping, file: site.Context.File, offset: 0, site.Path);
        }

        Choose(mapping, target, residue, keyOf: stored => Key(classValue, mapping, stored, site), refuse: (chosen, member, value) => site.At(site.Path.Member(member), element: false).Fail(Codes.Range,
            message: $"Case {chosen.Name} does not accept a nonzero {member}.", value: Number(value).ToString(CultureInfo.InvariantCulture), constraint: "0"));
    }

    /// <summary>Checks an original image read directly into a tree against the case's refused unused members.</summary>
    public static void CheckTree(DecodeContext context, SchemaMapping mapping, ObjectNode node, DocumentNodePath path, int offset)
    {
        if (node.Find(mapping.Discriminator) is not { } discriminator)
        {
            return;
        }

        long key = TreeNumber(discriminator);
        SchemaCase? chosen = mapping.Cases.FirstOrDefault(schemaCase => schemaCase.Key == key);
        if (chosen is null || chosen.Refused.Count == 0)
        {
            return;
        }

        foreach (string member in chosen.Refused)
        {
            if (node.Find(member) is { } value && TreeNumber(value) != 0)
            {
                throw context.Fail(Codes.Range, message: $"Case {chosen.Name} does not accept a nonzero {member}.", offset, path: path.Member(member), value: TreeNumber(value).ToString(CultureInfo.InvariantCulture), constraint: "0");
            }
        }
    }

    private static void Choose(SchemaMapping mapping, JsonObject target, Residue residue, Func<JsonValue, long> keyOf, Func<SchemaCase, string, JsonValue, ConversionException> refuse)
    {
        Dictionary<string, JsonValue> stored = [with(StringComparer.Ordinal)];
        int first = -1;
        for (int index = 0; index < target.Members.Count;)
        {
            JsonMember member = target.Members[index];
            if (mapping.StoredMembers.Contains(member.Name))
            {
                if (first < 0)
                {
                    first = index;
                }

                stored[member.Name] = member.Value;
                target.Members.RemoveAt(index);
            }
            else
            {
                index++;
            }
        }
        if (first < 0)
        {
            first = target.Members.Count;
        }

        SchemaCase chosen = mapping.Unknown;
        if (stored.TryGetValue(mapping.Discriminator, out JsonValue? discriminator))
        {
            long key = keyOf(discriminator);
            chosen = mapping.Cases.FirstOrDefault(schemaCase => schemaCase.Key == key) ?? mapping.Unknown;
        }
        List<JsonMember> fields = [];
        HashSet<string> used = [with(StringComparer.Ordinal)];
        if (chosen.Key is not null)
        {
            _ = used.Add(mapping.Discriminator);
        }

        foreach (SchemaCaseField caseField in chosen.Fields)
        {
            (string field, string member) = caseField;
            NumberNames? names = caseField.Names;
            _ = used.Add(member);
            if (stored.TryGetValue(member, out JsonValue? value))
            {
                fields.Add(new JsonMember(field, names is null ? value : names.NameOf(Number(value))));
                if (names?.NamesZero == true && Number(value) == 0)
                {
                    residue.Add(member, value);
                }
            }
            else if (names?.NamesZero == true)
            {
                // The original leaves out the zero, and here it is an entry of a catalog.
                fields.Add(new JsonMember(field, names.NameOf(0)));
            }
        }
        foreach (string member in mapping.StoredMembers)
        {
            if (!used.Contains(member) && stored.TryGetValue(member, out JsonValue? value) && chosen.Refused.Contains(member) && Number(value) != 0)
            {
                throw refuse(chosen, member, value);
            }
        }

        int before = target.Members.Count;
        InsertReserved(target, member: new JsonMember("$case", new JsonString(chosen.Name)));

        first += target.Members.Count - before;
        target.Members.InsertRange(Math.Min(first, target.Members.Count), collection: fields);
    }

    /// <summary>
    /// The flat object the schema encodes for a mapped object. The case fields go back to their
    /// stored members with their presence and the discriminator gets the case's key. The kind must
    /// keep every case field: the unit side's ToFields writes it back unchanged.
    /// </summary>
    public static JsonObject FromDocument(EncodeContext context, SchemaClass classValue, SchemaMapping mapping, JsonObject objectValue, DocumentNodePath path)
    {
        long NumberField(string field, JsonValue value) => value is not JsonString text || HexText.IsLowerHex(text.Value)
            ? Number(value)
            : throw context.Fail(Codes.Type, message: $"{field} is an integer or lowercase hexadecimal bytes.", at: value, path: path.Member(field), value: text.Value, constraint: "an integer or lowercase hexadecimal bytes");

        ICaseUnit unit = CaseMappings.Find(classValue.Name)
            ?? throw context.Fail(Codes.Mapping, message: $"Class {classValue.Name} needs its unit mapping {mapping.Name}, which Aow.Game registers.", at: objectValue, path);
        if (objectValue["$case"] is not JsonString caseName)
        {
            throw context.Fail(objectValue["$case"] is null ? Codes.MissingMember : Codes.Type, message: $"A {classValue.Name} names its {mapping.Name} case in $case.", at: objectValue["$case"] ?? objectValue, path: path.Member("$case"));
        }

        SchemaCase chosen = mapping.Cases.FirstOrDefault(schemaCase => schemaCase.Name == caseName.Value) ?? (mapping.Unknown.Name == caseName.Value ? mapping.Unknown : null)
            ?? throw context.Fail(Codes.Case, message: $"\"{caseName.Value}\" is not a case of {mapping.Name}.{NearestNames.Sentence(caseName.Value, names: [.. mapping.Cases.Select(static schemaCase => schemaCase.Name), mapping.Unknown.Name])}", at: caseName, path: path.Member("$case"));
        // The unknown case keeps only keys no case registers, so its export reads back the same.
        string keyField = mapping.Unknown.Fields.First(field => field.Member == mapping.Discriminator).Field;
        if (chosen.Key is null && objectValue[keyField] is JsonValue kind)
        {
            long unknownKey = NumberField(keyField, value: kind);
            if (mapping.Cases.FirstOrDefault(schemaCase => schemaCase.Key == unknownKey) is { } known)
            {
                throw context.Fail(Codes.Case, message: $"Key {unknownKey.ToString(CultureInfo.InvariantCulture)} has the case {known.Name}, not {chosen.Name}.",
                    at: kind, path: path.Member(keyField), value: unknownKey.ToString(CultureInfo.InvariantCulture), constraint: known.Name);
            }
        }

        JsonObject flat = new() { Span = objectValue.Span };
        Dictionary<string, SchemaCaseField> fields = chosen.Fields.ToDictionary(field => field.Field, comparer: StringComparer.Ordinal);
        Dictionary<string, long> numbers = [with(StringComparer.Ordinal)];
        foreach (JsonMember objectMember in objectValue.Members)
        {
            if (objectMember.Name == "$case")
            {
                continue;
            }

            if (fields.TryGetValue(objectMember.Name, out SchemaCaseField? caseField))
            {
                JsonValue value = caseField.Names?.Read(objectMember.Value, context, path: path.Member(objectMember.Name), member: objectMember.Name) ?? objectMember.Value;
                long number = NumberField(objectMember.Name, value);
                if (number != 0 || caseField.Names?.NamesZero != true || (objectValue[Residue.Member] as JsonObject)?[caseField.Member] is not null)
                {
                    flat.Members.Add(new JsonMember(caseField.Member, value) { NameSpan = objectMember.NameSpan });
                }

                numbers[caseField.Member] = number;
                continue;
            }
            if (mapping.StoredMembers.Contains(objectMember.Name))
            {
                throw context.Fail(Codes.UnknownMember, message: $"Case {chosen.Name} has no field \"{objectMember.Name}\".{NearestNames.Sentence(objectMember.Name, names: fields.Keys)}", at: objectMember.Value, path: path.Member(objectMember.Name), value: objectMember.Name);
            }

            flat.Members.Add(objectMember);
        }
        // The number 0 has a name, so a field that is not there does not say which entry it means.
        if (chosen.Fields.FirstOrDefault(field => field.Names?.NamesZero == true && objectValue[field.Field] is null) is { } missing)
        {
            throw context.Fail(Codes.MissingMember, message: $"Case {chosen.Name} needs {missing.Field}.", at: objectValue, path);
        }

        if (chosen.Key is long key)
        {
            flat.Members.Add(new JsonMember(mapping.Discriminator, Stored(classValue, member: mapping.Discriminator, key)) { NameSpan = caseName.Span });
            numbers[mapping.Discriminator] = key;
            IReadOnlyDictionary<string, long> written = unit.Written(key, stored: numbers);
            foreach ((string? field, string? member) in chosen.Fields)
            {
                if (written.GetValueOrDefault(member) != numbers.GetValueOrDefault(member))
                {
                    throw context.Fail(Codes.Mapping, message: $"Case {chosen.Name} keeps {field}, but {mapping.Name} kind {key} writes {written.GetValueOrDefault(member).ToString(CultureInfo.InvariantCulture)}.",
                        at: objectValue.Find(field)?.Value ?? caseName, path: path.Member(field));
                }
            }
        }
        return flat;
    }
}
