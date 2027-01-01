using System.Buffers.Binary;
using System.Globalization;
using Aow.Formats.Json;
using Aow.Formats.Schema;
using Aow.Formats.Tree;

namespace Aow.Formats.Original;

/// <summary>
/// An original file profile (own-formats.md 1.1): the container, the engine class table, the
/// root family, the header and checksum rules and the document kinds. Each profile imports and
/// exports through its own virtual methods, so a new profile joins without a switch.
/// </summary>
public abstract class FileProfile
{
    public abstract string Name { get; }
    public abstract string Engine { get; }
    public abstract IReadOnlyList<string> Kinds { get; }
    public abstract string RootFamily { get; }

    /// <summary>Whether the document root carries $class (the stored image names its class).</summary>
    public abstract bool RootHasClass { get; }

    public static IReadOnlyList<FileProfile> All { get; } =
    [
        new HsmProfile("world-hsm", engine: "game", kinds: ["save", "map", "campaign-map"], rootFamily: "StrategicMap"),
        new HsmProfile("tactical-hsm", engine: "tactical", kinds: ["map"], rootFamily: "CombatMap"),
        new StoredObjectProfile(),
        new ScenarioSetProfile(),
        new WrittenObjectProfile("hero-list", kinds: ["hero-list"], rootClass: "HeroLibrary"),
        new WrittenObjectProfile("item-list", kinds: ["item-list"], rootClass: "ItemLibrary"),
    ];

    /// <summary>The names of the document kinds (DocumentKind.All), which own the extensions.</summary>
    public static IReadOnlyList<string> AllKinds { get; } = [.. DocumentKind.All.Select(kind => kind.Name)];

    public static FileProfile? Find(string name) => All.FirstOrDefault(profile => profile.Name == name);

    /// <summary>The bytes G1 compares: the whole file, or for CFS the prefix and the inflated payload.</summary>
    public virtual byte[] Comparable(byte[] file, FormatLimits limits) => file;

    /// <summary>Whether a file starts as an original does, or null for a format without a mark at its start.</summary>
    public virtual bool? StartsAsOriginal(ReadOnlySpan<byte> file) => null;

    /// <summary>Imports a whole original file into its $container and root.</summary>
    internal abstract (JsonObject Container, JsonObject Root) Import(byte[] file, ImportSession session);

    /// <summary>
    /// Exports a document's $container and root to the original file. <paramref name="tree"/> is
    /// the tree of the root when the caller read it already. Null reads it here.
    /// </summary>
    internal abstract byte[] Export(JsonObject container, JsonValue root, EncodeContext context, ObjectNode? tree = null);

    /// <summary>
    /// The engine image of a document (own-formats.md 3.1 and 4.1): the bytes the engine's stream
    /// code reads once the container is undone. It is a separate operation from the original
    /// export. For an unwrapped profile the image is the original file.
    /// </summary>
    internal virtual byte[] ExportImage(JsonObject container, JsonValue root, EncodeContext context, ObjectNode? tree = null) => Export(container, root, context, tree);

    /// <summary>Imports an engine-written image. The game writes new images in the profile's game container.</summary>
    internal virtual (JsonObject Container, JsonObject Root) ImportImage(byte[] image, ImportSession session) => Import(image, session);

    /// <summary>The bytes G1 compares for the export of a document, built from its engine image and container.</summary>
    internal virtual byte[] ComparableImage(JsonObject container, byte[] image) => image;

    /// <summary>
    /// The root object of an engine image: its class and the range of its property table and data,
    /// which the original backend reads (persistence-tree.md 6). The image passed its preflight, so
    /// a structural failure here is a corrupt image.
    /// </summary>
    internal abstract (SchemaClass Class, int Start, int End) RootImage(DecodeContext context);

    /// <summary>
    /// The engine image of a root object image: the container the engine writes around it. Only
    /// the profiles whose engine image the game builds without a file take one.
    /// </summary>
    internal virtual byte[] WrapRootImage(byte[] rootImage, SchemaClass schemaClass, EncodeContext context)
        => throw new NotSupportedException($"Profile {Name} builds no engine image from a tree.");

    /// <summary>
    /// The $container of a document the game writes (own-formats.md 4.2): the container the
    /// game's own write used, with the header name a scenario set stores.
    /// </summary>
    internal virtual JsonObject SaveContainer(string? headerName) => NewContainer("none", level: null);

    internal DecodeContext Context(byte[] data, ImportSession session, bool inflated)
        => new(data, session.Schema, Engine, profile: Name, session.File, session.Limits, session.LegacyRules, session.Budget) { Nested = session.Nested, Inflated = inflated };

    internal JsonObject NewContainer(string compression, int? level)
    {
        JsonObject container = new JsonObject().Add("profile", new JsonString(Name)).Add("compression", new JsonString(compression));
        if (level is int compressionLevel)
        {
            _ = container.Add("level", new JsonInteger(compressionLevel));
        }

        return container;
    }

    /// <summary>Reads the outer table of a stored image: one entry, id 0, the root.</summary>
    internal static int ReadTop(DecodeContext context, int start, int end)
    {
        PropertyTable table = PropertyTable.Read(context, start, end, path: DocumentNodePath.Envelope);
        return table.Entries.Count != 1 || table.Entries[0].Id != 0
            ? throw context.Fail(Codes.Corrupt, message: "The stored image holds other properties than the root, id 0.", offset: start, path: DocumentNodePath.Envelope)
            : table.DataBase + table.Entries[0].Offset;
    }

    internal static void WriteTop(EncodeContext context, byte[] root, ByteBuffer output)
    {
        ObjectWriter writer = new();
        writer.Begin(0, prop: null);
        writer.Data.Bytes(root);
        writer.End();
        ObjectImage.Place(context, writer: writer, path: DocumentNodePath.Envelope, output: output);
    }

    /// <summary>
    /// The document of the root object of an image. The original backend reads the tree, and the
    /// document backend writes it.
    /// </summary>
    internal JsonObject DecodeRoot(DecodeContext context, int start, int end, SchemaClass schemaClass, ImportSession session)
    {
        ObjectNode tree = ImageTree.Read(context, start, end, schemaClass);
        EncodeContext writing = new(context.Schema, Engine, profile: Name, context.File, context.Limits);
        if (LevelRenumbering.IsNeeded(tree, schemaClass, context.Schema))
        {
            // The document gets the new numbers, so the file is compared with the tree before they change.
            byte[] stored = WrapRootImage(EncodeRoot(writing, root: new JsonObject(), schemaClass, path: DocumentNodePath.Root, tree), schemaClass, context: writing);
            session.Renumbered = new RenumberedLevels(stored, Findings: LevelRenumbering.Apply(tree, schemaClass, context.Schema));
        }

        return WriteRoot(tree, schemaClass, context: writing);
    }

    /// <summary>
    /// The image of a document's root object. The document backend reads the tree, unless the
    /// caller holds it, and the original backend writes it.
    /// </summary>
    private protected byte[] EncodeRoot(EncodeContext context, JsonObject root, SchemaClass schemaClass, DocumentNodePath path, ObjectNode? tree)
    {
        ByteBuffer output = new(1 << 16);
        ImageTree.WriteBody(node: tree ?? ReadRoot(root, schemaClass, context, path), schemaClass, context, data: output, path, allowIdentity: false);
        return output.ToArray();
    }

    /// <summary>The document root of a tree, with $class first when the profile stores the class.</summary>
    internal JsonObject WriteRoot(ObjectNode tree, SchemaClass schemaClass, EncodeContext context, DocumentNodePath? path = null)
    {
        JsonObject root = DocumentBackend.WriteObject(tree, schemaClass, site: RootSite(context, path: path ?? DocumentNodePath.Root), created: false);
        if (RootHasClass)
        {
            root.Members.Insert(0, item: new JsonMember("$class", new JsonString(schemaClass.Name)));
        }

        return root;
    }

    /// <summary>The tree of a document root whose class <see cref="RootClass"/> checked.</summary>
    internal ObjectNode ReadRoot(JsonObject root, SchemaClass schemaClass, EncodeContext context, DocumentNodePath path)
    {
        JsonObject body = root;
        if (RootHasClass)
        {
            // The copy drops $class, which is not a member of the class. The member objects stay,
            // so a refusal of a root member still names the line and column.
            body = new JsonObject { Span = root.Span };
            body.Members.AddRange(root.Members.Where(static member => member.Name != "$class"));
        }

        return DocumentBackend.ReadObject(body, schemaClass, site: RootSite(context, path), created: false);
    }

    private DocumentSite RootSite(EncodeContext context, DocumentNodePath path) => new()
    {
        Path = path,
        Schema = context.Schema,
        Engine = Engine,
        Context = context,
    };

    internal SchemaClass RootClass(EncodeContext context, JsonObject root, DocumentNodePath? path = null)
    {
        path ??= DocumentNodePath.Root;
        DocumentNodePath classPath = path.Member("$class");
        if (!RootHasClass)
        {
            return root.Find("$class") is { } classMember
                ? throw context.Fail(Codes.ReservedMember, message: $"The {Name} root has a fixed class and no $class.", at: classMember.Value, path: classPath)
                : context.Schema.Get(RootFamily);
        }
        if (root["$class"] is not JsonString name)
        {
            throw context.Fail(Codes.MissingMember, message: "The root needs $class.", at: root, path);
        }

        SchemaClass schemaClass = context.Schema.Find(name.Value) ?? throw context.Fail(Codes.UnknownClass, message: $"Unknown class {name.Value}.", at: name, path: classPath, name.Value);
        return schemaClass.Id is not int id || context.Schema.Resolve(Engine, classId: id) != schemaClass
            ? throw context.Fail(Codes.UnknownClass, message: $"Class {schemaClass.Name} is not in the {Engine} engine table.", at: name, path: classPath, value: schemaClass.Name)
            : !schemaClass.InheritsFrom(RootFamily)
            ? throw context.Fail(Codes.ClassFamily, message: $"Class {schemaClass.Name} is not a {RootFamily} root for profile {Name}.", at: name, path: classPath, value: schemaClass.Name, constraint: RootFamily)
            : schemaClass;
    }

    internal static void CheckContainer(EncodeContext context, JsonObject container, params string[] allowed)
    {
        foreach (JsonMember member in container.Members)
        {
            if (Array.IndexOf(allowed, value: member.Name) < 0)
            {
                throw new ConversionException(new FormatDiagnostic(member.Name.StartsWith('$') ? Codes.ReservedMember : Codes.UnknownMember,
                    Message: $"$container has no member \"{member.Name}\".")
                { File = context.File, Span = member.NameSpan, Path = $"$container.{member.Name}" });
            }
        }
    }

    internal static (string, int Level) CompressionOf(EncodeContext context, JsonObject container)
    {
        int level = 0;
        string compression = container["compression"] is JsonString compressionText ? compressionText.Value
            : throw context.Fail(Codes.MissingMember, message: "$container needs compression.", at: container, path: DocumentNodePath.Named("$container"));
        JsonValue? levelValue = container["level"];
        if (compression == "cfs")
        {
            if (levelValue is not JsonInteger { Value: >= 0 and <= 3 } compressionLevel)
            {
                throw context.Fail(Codes.Range, message: "A CFS container needs level 0, 1, 2 or 3.", at: levelValue ?? container, path: DocumentNodePath.Named("$container.level"));
            }

            level = (int)compressionLevel.Value;
        }
        else if (compression == "none")
        {
            if (levelValue is not null)
            {
                throw context.Fail(Codes.UnknownMember, message: "level exists only for CFS.", at: levelValue, path: DocumentNodePath.Named("$container.level"));
            }
        }
        else
        {
            throw context.Fail(Codes.Range, message: "compression is cfs or none.", at: compressionText, path: DocumentNodePath.Named("$container.compression"), value: compression);
        }

        return (compression, level);
    }

    public override string ToString() => Name;
}

/// <summary>Shared state of one import, including a nested campaign map.</summary>
internal sealed class ImportSession
{
    public required FormatSchema Schema { get; init; }
    public required FormatLimits Limits { get; init; }
    public required Dictionary<string, int> LegacyRules { get; init; }
    public string? File { get; init; }
    public string? Nested { get; init; }
    public DecodeBudget Budget { get; init; } = new();

    /// <summary>Set when the import gave the levels of a map new numbers.</summary>
    public RenumberedLevels? Renumbered { get; set; }
}

/// <summary>HSM maps and saves: an optional CFS prefix, the 16-byte header, then the root.</summary>
public sealed class HsmProfile(string name, string engine, string[] kinds, string rootFamily) : FileProfile
{
    public override string Name => name;
    public override string Engine => engine;
    public override IReadOnlyList<string> Kinds => kinds;
    public override string RootFamily => rootFamily;
    public override bool RootHasClass => true;

    public static ReadOnlySpan<byte> Magic => "HSM\0"u8;

    public override bool? StartsAsOriginal(ReadOnlySpan<byte> file)
        => Cfs.HasMagic(file) || (file.Length >= 8 && file.Slice(4, length: 4).SequenceEqual(Magic));

    public override byte[] Comparable(byte[] file, FormatLimits limits)
    {
        if (!Cfs.HasMagic(file) || file[4] == 0)
        {
            return file;
        }

        byte[] inflated = Cfs.Inflate(file.AsSpan(5), limit: limits.DecompressedBytes, message => new ConversionException(new FormatDiagnostic(Codes.Compression, Message: message)));
        byte[] result = new byte[5 + inflated.Length];
        file.AsSpan(0, length: 5).CopyTo(result);
        inflated.CopyTo(result, index: 5);
        return result;
    }

    /// <summary>The class id in the header, for detecting the profile of a .hsm file.</summary>
    public static int? HeaderClassId(byte[] file)
    {
        byte[] head;
        if (Cfs.HasMagic(file))
        {
            if (file[4] == 0)
            {
                head = file[5..Math.Min(file.Length, 21)];
            }
            else
            {
                try
                {
                    head = Cfs.InflatePrefix(file.AsSpan(5), count: 16);
                }
                catch (InvalidDataException)
                {
                    return null;
                }
            }
        }
        else
        {
            head = file[..Math.Min(file.Length, 16)];
        }

        return head.Length < 16 || !head.AsSpan(4, length: 4).SequenceEqual(Magic)
            ? null
            : BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(12, length: 4));
    }

    internal override (JsonObject Container, JsonObject Root) Import(byte[] file, ImportSession session)
    {
        (byte[] payload, int? level, bool inflated) = Unpack(file, session);
        return ImportPayload(payload, container: Container(level), inflated, session);
    }

    /// <summary>The $container of a file with a CFS level, or without compression.</summary>
    internal JsonObject Container(int? level) => NewContainer(level is null ? "none" : "cfs", level);

    /// <summary>The tree of a file, the class of its root and its CFS level, null without compression.</summary>
    internal (ObjectNode, SchemaClass Class, int? Level) ReadFile(byte[] file, ImportSession session)
    {
        (byte[] payload, int? level, bool inflated) = Unpack(file, session);
        (DecodeContext context, SchemaClass schemaClass, int start) = OpenPayload(payload, inflated, session);
        return (ImageTree.Read(context, start, end: payload.Length, schemaClass), schemaClass, level);
    }

    private (byte[], int? Level, bool Inflated) Unpack(byte[] file, ImportSession session)
    {
        if (!Cfs.HasMagic(file))
        {
            return (file, null, false);
        }

        int level = file[4];
        if (level > 3)
        {
            throw new ConversionException(new FormatDiagnostic(Codes.Compression, Message: $"CFS level {level} is not 0, 1, 2 or 3.") { File = session.File, Offset = 4, Profile = Name });
        }

        if (level == 0)
        {
            return (file[5..], level, false);
        }

        long remaining = Math.Max(0, session.Limits.DecompressedBytes - session.Budget.Bytes);
        byte[] payload = Cfs.Inflate(file.AsSpan(5), limit: Math.Min(session.Limits.DecompressedBytes, remaining),
            message => new ConversionException(new FormatDiagnostic(Codes.Compression, Message: message) { File = session.File, Offset = 5, Profile = Name }));
        return (payload, level, true);
    }

    /// <summary>The game writes its map and save images in CFS level 2 (TCompressStream.SaveToFile).</summary>
    public const int GameLevel = 2;

    internal override (JsonObject Container, JsonObject Root) ImportImage(byte[] image, ImportSession session)
        => ImportPayload(image, container: NewContainer("cfs", level: GameLevel), inflated: true, session);

    internal (JsonObject Container, JsonObject Root) ImportEnginePayload(byte[] payload, JsonObject container, bool inflated, ImportSession session)
        => ImportPayload(payload, container, inflated, session);

    internal override byte[] ComparableImage(JsonObject container, byte[] image)
    {
        if (container["compression"] is not JsonString { Value: "cfs" } || container["level"] is not JsonInteger level)
        {
            return image;
        }

        byte[] result = new byte[5 + image.Length];
        Cfs.Magic.CopyTo(result);
        result[4] = (byte)level.Value;
        image.CopyTo(result, index: 5);
        return result;
    }

    internal override byte[] ExportImage(JsonObject container, JsonValue root, EncodeContext context, ObjectNode? tree = null)
    {
        (byte[] payload, _, _) = ExportPayload(container, root, context, path: DocumentNodePath.Root, tree);
        return payload;
    }

    internal override (SchemaClass Class, int Start, int End) RootImage(DecodeContext context)
    {
        byte[] payload = context.Data;
        if (payload.Length < 16)
        {
            throw context.Fail(Codes.Truncated, message: "The HSM header is truncated.", offset: 0);
        }

        int size = context.Int32(0);
        if (!payload.AsSpan(4, length: 4).SequenceEqual(Magic))
        {
            throw context.Fail(Codes.Format, message: "The HSM header has no HSM magic.", offset: 4);
        }

        if (size < 16 || size > payload.Length)
        {
            throw context.Fail(Codes.Corrupt, message: "The HSM header size is outside the payload.", offset: 0);
        }

        int classId = context.Int32(12);
        SchemaClass schemaClass = context.Schema.Resolve(Engine, classId)
            ?? throw context.Fail(Codes.UnknownClass, message: $"Root class id {classId} is not in the {Engine} engine table.", offset: 12, path: DocumentNodePath.Root, value: classId.ToString(CultureInfo.InvariantCulture));
        return (schemaClass, ReadTop(context, start: size, end: payload.Length), payload.Length);
    }

    internal override JsonObject SaveContainer(string? headerName) => NewContainer("cfs", level: GameLevel);

    /// <summary>The image SaveHSMtoStream writes before it compresses: the 16-byte header and the root.</summary>
    internal override byte[] WrapRootImage(byte[] rootImage, SchemaClass schemaClass, EncodeContext context)
    {
        ByteBuffer output = new(rootImage.Length + 64);
        output.Int32(16);
        output.Bytes(Magic);
        output.Int32(0);
        output.Int32(schemaClass.Id!.Value);
        WriteTop(context, root: rootImage, output: output);
        return output.ToArray();
    }

    private (JsonObject Container, JsonObject Root) ImportPayload(byte[] payload, JsonObject container, bool inflated, ImportSession session)
    {
        (DecodeContext context, SchemaClass schemaClass, int start) = OpenPayload(payload, inflated, session);
        return (container, DecodeRoot(context, start, end: payload.Length, schemaClass, session));
    }

    // Checks the header of an inflated image and finds its root object.
    private (DecodeContext, SchemaClass Class, int Start) OpenPayload(byte[] payload, bool inflated, ImportSession session)
    {
        DecodeContext context = Context(payload, session, inflated);
        if (payload.Length < 16)
        {
            throw context.Fail(Codes.Truncated, message: "The HSM header is truncated.", offset: 0);
        }

        int size = context.Int32(0);
        if (!payload.AsSpan(4, length: 4).SequenceEqual(Magic))
        {
            throw context.Fail(Codes.Format, message: "The HSM header has no HSM magic.", offset: 4);
        }

        if (size < 16 || size > payload.Length)
        {
            throw context.Fail(Codes.Corrupt, message: "The HSM header size is outside the payload.", offset: 0, path: null, value: size.ToString(CultureInfo.InvariantCulture), constraint: $"16 to {payload.Length}");
        }

        // Bytes 8..11 of THSMHeader are always 0 in 1.36 and never read (HSEngine.pas:5298-5327).
        // Any bytes from offset 16 to Size are skipped by the original readers (HSEngine.pas:5100-5289).
        int classId = context.Int32(12);

        SchemaClass schemaClass = session.Schema.Resolve(Engine, classId)
            ?? throw context.Fail(Codes.UnknownClass, message: $"Root class id {classId} is not in the {Engine} engine table.", offset: 12, path: DocumentNodePath.Root, value: classId.ToString(CultureInfo.InvariantCulture));
        return schemaClass.InheritsFrom(RootFamily)
            ? (context, schemaClass, ReadTop(context, start: size, end: payload.Length))
            : throw context.Fail(Codes.ClassFamily, message: $"Root class {schemaClass.Name} is not a {RootFamily}.", offset: 12, path: DocumentNodePath.Root, value: schemaClass.Name, constraint: RootFamily);
    }

    internal (byte[], string Compression, int Level) ExportPayload(JsonObject container, JsonValue root, EncodeContext context, DocumentNodePath path, ObjectNode? tree)
    {
        CheckContainer(context, container, "profile", "compression", "level");
        (string compression, int level) = CompressionOf(context, container);
        if (root is not JsonObject rootObject)
        {
            throw context.Fail(Codes.Type, message: "root is an object.", at: root, path);
        }

        SchemaClass schemaClass = RootClass(context, root: rootObject, path);
        byte[] body = EncodeRoot(context, root: rootObject, schemaClass, path, tree);
        ByteBuffer output = new(body.Length + 64);
        output.Int32(16);
        output.Bytes(Magic);
        output.Int32(0);
        output.Int32(schemaClass.Id!.Value);
        WriteTop(context, root: body, output: output);
        return (output.ToArray(), compression, level);
    }

    internal override byte[] Export(JsonObject container, JsonValue root, EncodeContext context, ObjectNode? tree = null)
    {
        (byte[] payload, string compression, int level) = ExportPayload(container, root, context, path: DocumentNodePath.Root, tree);
        return compression == "cfs" ? Cfs.Wrap(payload, level) : payload;
    }
}

/// <summary>Scenario sets: the 52-byte header, the TAoWHSSet image and a trailing CRC-32.</summary>
public sealed class ScenarioSetProfile : FileProfile
{
    public override string Name => "scenario-set";
    public override string Engine => "game";
    public override IReadOnlyList<string> Kinds => ["scenario-set"];
    public override string RootFamily => "GamePack";
    public override bool RootHasClass => false;

    private const int HeaderSize = 52;

    private static ReadOnlySpan<byte> Id => [4, (byte)'H', (byte)'S', (byte)'S', 0];

    internal override (JsonObject Container, JsonObject Root) Import(byte[] file, ImportSession session)
    {
        DecodeContext context = Context(file, session, inflated: false);
        if (file.Length < HeaderSize + 4)
        {
            throw context.Fail(Codes.Truncated, message: "The scenario set header is truncated.", offset: 0);
        }

        if (!file.AsSpan(4, length: 5).SequenceEqual(Id))
        {
            throw context.Fail(Codes.Format, message: "The scenario set header has no HSS identifier.", offset: 4);
        }

        int size = context.Int32(0);
        if (size < HeaderSize || size > file.Length - 4)
        {
            throw context.Fail(Codes.Corrupt, message: "The scenario set header size is outside the file.", offset: 0, path: null, value: size.ToString(CultureInfo.InvariantCulture), constraint: $"{HeaderSize} to {file.Length - 4}");
        }

        uint stored = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(file.Length - 4));
        uint actual = Crc32.Compute(file.AsSpan(0, length: file.Length - 4));
        if (stored != actual)
        {
            throw context.Fail(Codes.Checksum, message: "The scenario set checksum does not match its contents.", offset: file.Length - 4, path: null, value: stored.ToString("x8", provider: CultureInfo.InvariantCulture), constraint: actual.ToString("x8", provider: CultureInfo.InvariantCulture));
        }

        int nameLength = file[9];
        if (nameLength > 40)
        {
            throw context.Fail(Codes.Corrupt, message: "The scenario set name is longer than 40 bytes.", offset: 9);
        }

        // Bytes 10+nameLength..51 are uninitialized stack tail and alignment padding from SaveHSS
        // (HSEngine.pas:5060-5076), and any bytes from 52 to Size are skipped by LoadHSS (:5043).
        JsonObject container = NewContainer("none", level: null);
        _ = container.Add("header", new JsonObject().Add("Name", new JsonString(TextCodec.Decode(file.AsSpan(10, length: nameLength)))));
        JsonObject root = DecodeRoot(start: ReadTop(context, start: size, end: file.Length - 4), context: context, end: file.Length - 4, schemaClass: session.Schema.Get(RootFamily), session: session);
        return (container, root);
    }

    internal override JsonObject SaveContainer(string? headerName)
        => NewContainer("none", level: null).Add("header", new JsonObject().Add("Name", new JsonString(headerName ?? "")));

    internal override (SchemaClass Class, int Start, int End) RootImage(DecodeContext context)
    {
        if (context.Data.Length < HeaderSize + 4)
        {
            throw context.Fail(Codes.Truncated, message: "The scenario set header is truncated.", offset: 0);
        }

        int size = context.Int32(0);
        return size < HeaderSize || size > context.Data.Length - 4
            ? throw context.Fail(Codes.Corrupt, message: "The scenario set header size is outside the file.", offset: 0)
            : ((SchemaClass Class, int Start, int End))(context.Schema.Get(RootFamily), ReadTop(context, start: size, end: context.Data.Length - 4), context.Data.Length - 4);
    }

    internal override byte[] Export(JsonObject container, JsonValue root, EncodeContext context, ObjectNode? tree = null)
    {
        CheckContainer(context, container, "profile", "compression", "header");
        (string compression, _) = CompressionOf(context, container);
        if (compression != "none")
        {
            throw context.Fail(Codes.Range, message: "A scenario set is not compressed.", at: container["compression"], path: DocumentNodePath.Named("$container.compression"));
        }

        JsonObject header = container["header"] as JsonObject ?? throw context.Fail(Codes.MissingMember, message: "A scenario set needs header.Name.", at: container, path: DocumentNodePath.Named("$container"));
        foreach (JsonMember member in header.Members)
        {
            if (member.Name != "Name")
            {
                throw context.Fail(Codes.UnknownMember, message: $"The scenario set header has no member \"{member.Name}\".", at: member.Value, path: DocumentNodePath.Named($"$container.header.{member.Name}"));
            }
        }

        if (header["Name"] is not JsonString name)
        {
            throw context.Fail(Codes.MissingMember, message: "header.Name is a string.", at: header, path: DocumentNodePath.Named("$container.header"));
        }

        byte[] nameBytes = TextCodec.Encode(context, text: name.Value, at: name, path: DocumentNodePath.Named("$container.header.Name"));
        if (nameBytes.Length > 40)
        {
            throw context.Fail(Codes.Range, message: "The scenario set name holds at most 40 characters.", at: name, path: DocumentNodePath.Named("$container.header.Name"));
        }

        if (root is not JsonObject rootObject)
        {
            throw context.Fail(Codes.Type, message: "root is an object.", at: root, path: DocumentNodePath.Root);
        }

        SchemaClass schemaClass = RootClass(context, root: rootObject);
        byte[] head = new byte[HeaderSize];
        BinaryPrimitives.WriteInt32LittleEndian(head, value: HeaderSize);
        Id.CopyTo(head.AsSpan(4));
        head[9] = (byte)nameBytes.Length;
        nameBytes.CopyTo(head, index: 10);

        ByteBuffer output = new(1 << 20);
        output.Bytes(head);
        WriteTop(context, root: EncodeRoot(context, root: rootObject, schemaClass, path: DocumentNodePath.Root, tree), output: output);
        output.Int32((int)Crc32.Compute(output.Span));
        return output.ToArray();
    }
}

/// <summary>Campaigns and campaign saves: the root stored with its class id.</summary>
public sealed class StoredObjectProfile : FileProfile
{
    public override string Name => "campaign";
    public override string Engine => "campaign";
    public override IReadOnlyList<string> Kinds => ["campaign", "campaign-save"];
    public override string RootFamily => "Campaign";
    public override bool RootHasClass => true;

    internal override (JsonObject Container, JsonObject Root) Import(byte[] file, ImportSession session)
    {
        DecodeContext context = Context(file, session, inflated: false);
        JsonObject container = NewContainer("none", level: null);
        int start = ReadTop(context, start: 0, end: file.Length);
        context.Need(start, count: 4, end: file.Length, path: DocumentNodePath.Root, what: "root class id");
        int classId = context.Int32(start);
        SchemaClass schemaClass = session.Schema.Resolve(Engine, classId)
            ?? throw context.Fail(Codes.UnknownClass, message: $"Root class id {classId} is not in the {Engine} engine table.", offset: start, path: DocumentNodePath.Root, value: classId.ToString(CultureInfo.InvariantCulture));
        if (!schemaClass.InheritsFrom(RootFamily))
        {
            throw context.Fail(Codes.ClassFamily, message: $"Root class {schemaClass.Name} is not a {RootFamily}.", offset: start, path: DocumentNodePath.Root, value: schemaClass.Name, constraint: RootFamily);
        }

        JsonObject root = DecodeRoot(context, start: start + 4, end: file.Length, schemaClass, session);
        return (container, root);
    }

    internal override (SchemaClass Class, int Start, int End) RootImage(DecodeContext context)
    {
        int start = ReadTop(context, start: 0, end: context.Data.Length);
        context.Need(start, count: 4, end: context.Data.Length, path: DocumentNodePath.Root, what: "root class id");
        int classId = context.Int32(start);
        SchemaClass schemaClass = context.Schema.Resolve(Engine, classId)
            ?? throw context.Fail(Codes.UnknownClass, message: $"Root class id {classId} is not in the {Engine} engine table.", offset: start, path: DocumentNodePath.Root, value: classId.ToString(CultureInfo.InvariantCulture));
        return (schemaClass, start + 4, context.Data.Length);
    }

    internal override byte[] Export(JsonObject container, JsonValue root, EncodeContext context, ObjectNode? tree = null)
    {
        CheckContainer(context, container, "profile", "compression");
        (string compression, _) = CompressionOf(context, container);
        if (compression != "none")
        {
            throw context.Fail(Codes.Range, message: "A campaign is not compressed.", at: container["compression"], path: DocumentNodePath.Named("$container.compression"));
        }

        if (root is not JsonObject rootObject)
        {
            throw context.Fail(Codes.Type, message: "root is an object.", at: root, path: DocumentNodePath.Root);
        }

        SchemaClass schemaClass = RootClass(context, root: rootObject);
        return WrapRootImage(EncodeRoot(context, root: rootObject, schemaClass, path: DocumentNodePath.Root, tree), schemaClass, context);
    }

    /// <summary>The class id and the root object in the outer table.</summary>
    internal override byte[] WrapRootImage(byte[] rootImage, SchemaClass schemaClass, EncodeContext context)
    {
        ByteBuffer body = new(rootImage.Length + 16);
        body.Int32(schemaClass.Id!.Value);
        body.Bytes(rootImage);
        ByteBuffer output = new(rootImage.Length + 64);
        WriteTop(context, root: body.ToArray(), output: output);
        return output.ToArray();
    }
}

/// <summary>
/// Hero and item lists: the root written without a class id, fixed by the caller. A test reads a
/// game set file through such a profile, in the engine table its classes come from.
/// </summary>
public sealed class WrittenObjectProfile(string name, string[] kinds, string rootClass, string engine = "game") : FileProfile
{
    public override string Name => name;
    public override string Engine => engine;
    public override IReadOnlyList<string> Kinds => kinds;
    public override string RootFamily => rootClass;
    public override bool RootHasClass => false;

    internal override (JsonObject Container, JsonObject Root) Import(byte[] file, ImportSession session)
    {
        DecodeContext context = Context(file, session, inflated: false);
        JsonObject container = NewContainer("none", level: null);
        JsonObject root = DecodeRoot(start: ReadTop(context, start: 0, end: file.Length), context: context, end: file.Length, schemaClass: session.Schema.Get(RootFamily), session: session);
        return (container, root);
    }

    internal override (SchemaClass Class, int Start, int End) RootImage(DecodeContext context)
        => (context.Schema.Get(RootFamily), ReadTop(context, start: 0, end: context.Data.Length), context.Data.Length);

    /// <summary>The image TEngine.WriteEObject writes: the outer table with the root at id 0, then the root.</summary>
    internal override byte[] WrapRootImage(byte[] rootImage, SchemaClass schemaClass, EncodeContext context)
    {
        ByteBuffer output = new(rootImage.Length + 16);
        WriteTop(context, root: rootImage, output: output);
        return output.ToArray();
    }

    internal override byte[] Export(JsonObject container, JsonValue root, EncodeContext context, ObjectNode? tree = null)
    {
        CheckContainer(context, container, "profile", "compression");
        (string compression, _) = CompressionOf(context, container);
        if (compression != "none")
        {
            throw context.Fail(Codes.Range, message: $"A {Name} is not compressed.", at: container["compression"], path: DocumentNodePath.Named("$container.compression"));
        }

        if (root is not JsonObject rootObject)
        {
            throw context.Fail(Codes.Type, message: "root is an object.", at: root, path: DocumentNodePath.Root);
        }

        SchemaClass schemaClass = RootClass(context, root: rootObject);
        ByteBuffer output = new(1 << 12);
        WriteTop(context, root: EncodeRoot(context, root: rootObject, schemaClass, path: DocumentNodePath.Root, tree), output: output);
        return output.ToArray();
    }
}
