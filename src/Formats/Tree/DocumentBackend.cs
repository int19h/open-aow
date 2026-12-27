using Aow.Formats.Json;
using Aow.Formats.Mapping;
using Aow.Formats.Original;
using Aow.Formats.Schema;

namespace Aow.Formats.Tree;

/// <summary>
/// The document backend. It maps a tree to a versioned JSON object and back, using the schema for
/// names, order and codecs. An import writes its document through it, and an export reads its
/// document through it. There is no engine image and no property table on this path.
/// The document leaves out a member at its default. What the document form does not say about the
/// tree goes to the <see cref="Residue"/> of the object, so the way back gives the same tree.
/// </summary>
public static class DocumentBackend
{
    public static JsonObject Write(ObjectNode node, SchemaClass classValue, FormatSchema schema, string engine, DocumentNodePath? path = null)
    {
        node.RejectVersion(schema.Version, path: path ?? DocumentNodePath.Root);
        return WriteObject(node, classValue, site: Site(schema, engine, path: path ?? DocumentNodePath.Root), created: false);
    }

    public static ObjectNode Read(JsonObject document, SchemaClass classValue, FormatSchema schema, string engine, DocumentNodePath? path = null, string? file = null)
        => ReadObject(document, classValue, site: Site(schema, engine, path: path ?? DocumentNodePath.Root, file), created: false);

    /// <summary>
    /// The document of an object. <paramref name="mark"/> is what the list of the object says about
    /// its slot, and null for an object that is no item of a list. A created object leaves out its
    /// class when it is <paramref name="defaultClass"/>, the class that its list gives.
    /// </summary>
    internal static JsonObject WriteObject(ObjectNode node, SchemaClass classValue, DocumentSite site, bool created, (JsonMember? Key, int? Original)? mark = null, string? defaultClass = null)
    {
        JsonObject json = new();
        bool isDocument = site.Parts is null;
        if (isDocument)
        {
            site = site.WithParts(new DocumentParts(root: null, site));
        }

        if (classValue.HoldsCopies && site.Form == IdentityForm.Own)
        {
            site = site.AsCopies();
        }

        if (created)
        {
            if (node.ClassName is not string className)
            {
                throw site.Fail(Codes.MissingMember, message: "A created object needs a class.");
            }

            if (className != defaultClass)
            {
                _ = json.Add("$class", new JsonString(className));
            }
        }
        else if (node.ClassName is not null)
        {
            throw site.Fail(Codes.ReservedMember, message: "Reserved member \"$class\" is not allowed here.", value: "$class");
        }

        if (mark is null && node.Slot is not null)
        {
            throw site.Fail(Codes.Slot, message: "An object outside a list has no slot.");
        }

        if (mark?.Key is { } key)
        {
            json.Members.Add(key);
        }

        Residue residue = new();
        if (mark?.Original is int slot)
        {
            residue.AddSlot(slot);
        }

        if (classValue.HoldsCells)
        {
            site = site.OnLevel(site.Position ?? (node.Find(MapFieldsCodec.LevelName) is IntegerNode level ? (int)level.Value : 0));
        }

        int found = 0;
        foreach (SchemaProperty prop in classValue.Properties)
        {
            TreeValue? value = node.Find(prop.Name);
            found += value is null ? 0 : 1;
            if (prop.Computed is { } rule && rule.AppliesTo(site))
            {
                if (rule.Write(value, residue, at: site.For(prop, parent: node, ownerClass: classValue)) is { } stated)
                {
                    _ = json.Add(classValue.DocumentName(prop), stated);
                }

                continue;
            }

            if (value is null && prop.IsSilentAtDefault)
            {
                continue;
            }

            if (prop.Codec.DocumentMembers(classValue) is not null)
            {
                prop.Codec.WriteMembers(value, json, residue, site: site.For(prop, parent: node, ownerClass: classValue));
                continue;
            }

            WriteMember(prop, value, json, residue, site: site.For(prop, parent: node, ownerClass: classValue));
        }

        if (found != node.Members.Count)
        {
            RejectUnknown(node, classValue, site);
        }

        // A mapped class stores its case: the stored discriminator selects it.
        if (classValue.Mapping is { } mapping)
        {
            CaseCodec.ToDocument(classValue, mapping, target: json, residue, site);
        }

        if (isDocument)
        {
            site.Parts!.WriteTo(json);
        }

        residue.WriteTo(json);
        return json;
    }

    private static void WriteMember(SchemaProperty prop, TreeValue? value, JsonObject json, Residue residue, DocumentSite site)
    {
        SchemaClass classValue = site.OwnerClass!;
        string name = classValue.DocumentName(prop, site.Form);
        if (prop.IsPooled && value is ObjectNode pooled)
        {
            _ = json.Add(name, site.Parts!.NameOf(pooled, site));
            return;
        }

        if (prop.Place is { } place)
        {
            (JsonValue? cell, JsonValue? stored) = place.Write(value, site);
            if (cell is not null)
            {
                _ = json.Add(name, cell);
            }

            if (stored is not null)
            {
                residue.Add(prop.Name, stored);
            }

            return;
        }

        JsonValue? defaultValue = classValue.DefaultOf(prop, site);
        if (value is null)
        {
            if (defaultValue is not null && prop.HoldsEntryZeroWhenAbsent)
            {
                _ = json.Add(name, prop.Names!.For(site.Engine).NameOf(0));
            }
            else if (defaultValue is not null && !prop.IsDynamic && prop.StoresDefault(site))
            {
                residue.AddAbsent(prop.Name);
            }
            else if (prop.IsWritten && defaultValue is not null)
            {
                _ = json.Add(name, prop.Names is null ? defaultValue : prop.Names.For(site.Engine).Write(defaultValue, site));
            }

            return;
        }

        if (prop.IsDynamic)
        {
            JsonValue items = prop.Codec.WriteSlotsTree(value, site);
            if (items is not (JsonArray { Items.Count: 0 } or JsonObject { Members.Count: 0 }))
            {
                _ = json.Add(name, items);
            }

            return;
        }

        if (site.Schema.Version >= 2 && value is ListNode && !prop.Codec.AcceptsList(site.Schema.Version))
        {
            throw site.Fail(Codes.Type, message: ListOnly(site.Schema.Version));
        }

        if (prop.Codec.WriteTree(value, site) is not { } written)
        {
            return;
        }

        JsonValue? original = prop.Codec.WriteResidue(value, site);
        bool isDefault = defaultValue is not null && JsonComparison.Same(written, defaultValue);
        if (isDefault && !prop.StoresDefault(site))
        {
            // The original stores no such value, so only a file that another tool wrote holds one.
            // A list at its default can have residue of its own, and that says the same.
            original ??= written;
        }
        else if (prop.IsClassFact)
        {
            original = isDefault ? null : written;
        }
        else if (written is JsonInteger { Value: 0 } && prop.HoldsEntryZeroWhenAbsent)
        {
            original ??= written;
        }

        if (prop.Keys is { } keys && !isDefault && written is JsonArray list)
        {
            (written, original) = keys.Write(list, original);
        }

        if (original is not null)
        {
            residue.Add(prop.Name, original);
        }

        if (!prop.IsClassFact && (!isDefault || prop.IsWritten))
        {
            _ = json.Add(name, prop.NamesIn(site.Form)?.For(site.Engine).Write(written, site) ?? written);
        }
    }

    private static void RejectUnknown(ObjectNode node, SchemaClass classValue, DocumentSite site)
    {
        foreach ((string name, _) in node.Members)
        {
            if (classValue.PropertyByName(name) is null)
            {
                throw site.ForName(name).Fail(Codes.UnknownMember, message: $"Class {classValue.Name} has no member \"{name}\".", value: name);
            }
        }
    }

    /// <summary>Writes what names the slot of a nil item, which has no other member.</summary>
    internal static void WriteMark(JsonObject item, (JsonMember? Key, int? Original) mark)
    {
        if (mark.Key is { } key)
        {
            item.Members.Add(key);
        }

        if (mark.Original is int slot)
        {
            Residue residue = new();
            residue.AddSlot(slot);
            residue.WriteTo(item);
        }
    }

    /// <summary>
    /// The object of a document. <paramref name="slot"/> is its slot when it is an item of a list,
    /// and <paramref name="keyName"/> is the member of the document that names that slot. A created
    /// object that states no class has <paramref name="defaultClass"/>, the class that its list gives.
    /// </summary>
    internal static ObjectNode ReadObject(JsonObject document, SchemaClass classValue, DocumentSite site, bool created, int? slot = null, string? keyName = null, string? defaultClass = null)
    {
        // A mapped class names its case. The flat stored members of the case are read as any others.
        if (classValue.Mapping is { } mapping)
        {
            document = CaseCodec.FromDocument(site.Context, classValue, mapping, objectValue: document, site.Path);
        }

        bool isDocument = site.Parts is null;
        site = site.WithOwner(document);
        if (isDocument)
        {
            site = site.WithParts(new DocumentParts(document, site));
        }

        if (classValue.HoldsCopies && site.Form == IdentityForm.Own)
        {
            site = site.AsCopies();
        }

        HashSet<string> seen = [with(StringComparer.Ordinal)];
        foreach (JsonMember member in document.Members)
        {
            if (!seen.Add(member.Name))
            {
                throw site.ForName(member.Name).Fail(Codes.Duplicate, message: $"Member \"{member.Name}\" is stored twice.", at: member.Value, value: member.Name);
            }
        }

        ObjectImage.CheckMembers(site.Context, objectValue: document, classValue, site.Path, reserved: [Residue.Member, created ? "$class" : Residue.Member, keyName ?? Residue.Member, isDocument ? DocumentParts.PoolName : Residue.Member]);

        string? className = null;
        if (created)
        {
            className = document["$class"] is { } stated ? ClassName(stated, site) : defaultClass ?? throw site.Fail(Codes.MissingMember, message: "A created object needs $class.");
        }

        StoredResidue residue = new(document, classValue, site);
        if (classValue.HoldsCells)
        {
            site = site.OnLevel(site.Position ?? (document[MapFieldsCodec.LevelName] is JsonInteger { Value: >= 0 and <= byte.MaxValue } level ? (int)level.Value : 0));
        }

        ObjectNode node = new(className, slot);
        if (classValue.Computed.Count != 0)
        {
            site.Unfilled!.Add(new UnfilledObject(node, Class: classValue, residue, site));
        }

        foreach (SchemaProperty prop in classValue.Properties)
        {
            if (prop.Computed is { } rule && rule.AppliesTo(site))
            {
                RejectStated(prop, rule, document, classValue, site);
                continue;
            }

            JsonValue? original = residue[prop.Name];
            if (prop.Codec.DocumentMembers(classValue) is not null)
            {
                if (prop.Codec.ReadMembers(document, residue, site: site.For(prop, parent: node, ownerClass: classValue, original: original)) is { } members)
                {
                    node.Add(prop.Name, members);
                }

                continue;
            }

            JsonValue? stated = document[classValue.DocumentName(prop, site.Form)];
            if (prop.IsIdentity)
            {
                CheckIdentity(prop, document, stated, classValue, site);
            }

            if (stated is null && original is null && prop.IsSilentAtDefault)
            {
                continue;
            }

            DocumentSite at = site.For(prop, parent: node, ownerClass: classValue, original: original);
            if (stated is null && original is null && prop.IsRequired && !residue.IsAbsent(prop.Name))
            {
                throw at.Fail(Codes.MissingMember, message: $"Class {classValue.Name} needs {at.MemberName}.", at: document);
            }

            if (ReadMember(prop, value: stated, residue, site: at) is { } value)
            {
                node.Add(prop.Name, value);
            }
        }

        if (isDocument)
        {
            Fill(site.Unfilled!);
        }

        return node;
    }

    /// <summary>
    /// An object that lives in the game has an <c>Id</c>, and no other of its kind has it. A copy has
    /// <c>Of</c>, which names the object that it shows. That one can be gone. An item that a campaign
    /// carries has its <c>Owner</c>.
    /// </summary>
    private static void CheckIdentity(SchemaProperty prop, JsonObject document, JsonValue? stated, SchemaClass classValue, DocumentSite site)
    {
        string name = classValue.DocumentName(prop, site.Form);
        if (prop.IdentityNames.FirstOrDefault(other => other != name && document.Find(other) is not null) is { } wrong)
        {
            throw site.ForName(wrong).Fail(Codes.UnknownMember, message: site.Form switch
            {
                IdentityForm.Own => $"Only a copy has {wrong}. Give this object its {name}.",
                IdentityForm.Copy => $"A copy has {name} in place of {wrong}.",
                IdentityForm.Carried => $"An item that a campaign carries has {name} in place of {wrong}. It is the unit that the item belongs to.",
                _ => throw new InvalidOperationException($"The form {site.Form} of an identity is not known."),
            }, at: document[wrong], value: wrong);
        }

        if (site.Form == IdentityForm.Own && stated is JsonString && prop.Names is { Kind: { } kind } names)
        {
            DocumentSite at = site.ForName(name);
            if (names.Read(stated, site.Context, at.Path, member: name) is JsonInteger number)
            {
                site.Parts!.AddPlace(kind, number: number.Value, site: at);
            }
        }
    }

    // The values that the rest of the document gives. All objects are read here, so a rule can use
    // each of them. The order is the one of the document, and a rule can use a value that an object
    // before it computed.
    private static void Fill(List<UnfilledObject> objects)
    {
        foreach ((ObjectNode node, SchemaClass classValue, StoredResidue residue, DocumentSite site) in objects)
        {
            foreach (SchemaProperty prop in classValue.Computed)
            {
                if (prop.Computed!.AppliesTo(site) && prop.Computed.Read(residue, at: site.For(prop, parent: node, ownerClass: classValue, original: residue[prop.Name])) is { } value)
                {
                    node.Insert(prop.Name, value, ordinal: classValue.OrdinalOf);
                }
            }
        }
    }

    private static void RejectStated(SchemaProperty prop, ComputedRule rule, JsonObject document, SchemaClass classValue, DocumentSite site)
    {
        string name = classValue.DocumentName(prop);
        if (document[name] is { } stated && !rule.IsOwnValue(stated, document, classValue))
        {
            throw site.ForName(name).Fail(Codes.Computed, message: $"{name} of {classValue.Name} is not stated here. The value comes from {rule.Source}.", at: stated, value: JsonWriter.ToMinimalText(stated));
        }
    }

    private static TreeValue? ReadMember(SchemaProperty prop, JsonValue? value, StoredResidue residue, DocumentSite site)
    {
        if (prop.Place is { } place)
        {
            return place.Read(value, original: site.Original, site);
        }

        if (prop.IsDynamic)
        {
            return value is null or JsonArray { Items.Count: 0 } ? null : prop.Codec.ReadSlotsTree(value, site);
        }

        if (prop.IsPooled && value is not null and not JsonNull)
        {
            return site.Parts!.Read(value, site);
        }

        if (prop.Keys is { } keys && value is not null)
        {
            value = keys.Read(value, site);
        }

        JsonValue? defaultValue = site.OwnerClass!.DefaultOf(prop, site);
        value = prop.IsClassFact ? site.Original : value is not null && prop.NamesIn(site.Form) is { } names ? names.For(site.Engine).Read(value, site.Context, site.Path, member: site.MemberName!, site.Owner) : value;
        if (defaultValue is not null && (value is null || JsonComparison.Same(value, defaultValue)))
        {
            // The residue says how the original stores a default. A value that is not the default
            // replaces it, and a member that the document states is not absent.
            value = prop.StoresDefault(site)
                ? value is null && residue.IsAbsent(prop.Name) ? null : defaultValue
                : site.Original is null ? null : defaultValue;
        }
        else if (value is JsonInteger { Value: 0 } && prop.HoldsEntryZeroWhenAbsent && site.Original is null)
        {
            return null;
        }

        return value is null ? null
            : site.Schema.Version >= 2 && value is JsonArray && !prop.Codec.AcceptsDocumentArray(site.Schema.Version)
            ? throw site.Fail(Codes.Type, message: ListOnly(site.Schema.Version), at: value)
            : prop.Codec.ReadTree(value, site);
    }

    private static string ListOnly(int version)
        => string.Create(System.Globalization.CultureInfo.InvariantCulture, handler: $"Version {version} stores a list only for a fixed integer array.");

    internal static SchemaClass RequireClass(DocumentSite site, string name, string? family, JsonValue? at)
    {
        SchemaClass classValue = site.Schema.Find(name) ?? throw site.Fail(Codes.UnknownClass, message: $"Unknown class {name}.{NearestNames.Sentence(name, names: [.. site.Schema.Classes.Select(static known => known.Name)])}", at, value: name);
        return site.Schema.Version == 1 && (classValue.Id is not int id || site.Schema.Resolve(site.Engine, classId: id) != classValue)
            ? throw site.Fail(Codes.UnknownClass, message: $"Class {classValue.Name} is not in the {site.Engine} engine table.", at, value: classValue.Name)
            : family is not null && !classValue.InheritsFrom(family)
            ? throw site.Fail(Codes.ClassFamily, message: $"Class {classValue.Name} is not a {family}.", at, value: classValue.Name, constraint: family)
            : classValue;
    }

    private static string ClassName(JsonValue value, DocumentSite site)
    {
        return value is JsonNull
            ? throw site.ForName("$class").Fail(Codes.Type, message: "A stored nil object is null, not $class null.", at: value)
            : value is not JsonString name
            ? throw site.ForName("$class").Fail(Codes.Type, message: "$class is a class name.", at: value, value: value.KindName)
            : name.Value;
    }

    private static DocumentSite Site(FormatSchema schema, string engine, DocumentNodePath path, string? file = null) => new()
    {
        Path = path,
        Schema = schema,
        Engine = engine,
        Context = new EncodeContext(schema, engine, profile: "tree", file, limits: FormatLimits.Default),
    };
}

internal static class DocumentSiteNames
{
    public static DocumentSite ForName(this DocumentSite site, string name) => site.At(site.Path.Member(name), element: false);
}
