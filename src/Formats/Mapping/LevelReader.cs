using System.Buffers;
using System.Globalization;
using Aow.Formats.Json;
using Aow.Formats.Original;
using Aow.Formats.Schema;
using Aow.Formats.Tree;

namespace Aow.Formats.Mapping;

/// <summary>Reads the cells of one map level, see <see cref="LevelDocument"/>.</summary>
internal sealed class LevelReader
{
    private static readonly SearchValues<char> s_codeCharacters = SearchValues.Create("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz");
    private static readonly SearchValues<char> s_spaces = SearchValues.Create(" \t\r\n");

    private readonly JsonObject _document;
    private readonly DocumentSite _site;
    private readonly DocumentSite _level;
    private readonly SchemaClass _fieldClass;
    private readonly SchemaProperty _sprites;
    private readonly CellClasses _classes;
    private readonly int _width;
    private readonly int _height;
    private readonly PlainObject?[][] _layers;
    private readonly List<TreeValue>?[] _things;
    private readonly int[] _flags;
    private readonly bool[] _isStoredZero;

    /// <param name="document">The level.</param>
    /// <param name="fieldClass">The class of a cell.</param>
    /// <param name="width">The width of the level.</param>
    /// <param name="height">The height of the level.</param>
    /// <param name="site">The site of the member that holds the grid.</param>
    internal LevelReader(JsonObject document, SchemaClass fieldClass, int width, int height, DocumentSite site)
    {
        _document = document;
        _site = site;
        _level = site.At(site.Holder!.Path, element: false);
        _fieldClass = fieldClass;
        _sprites = fieldClass.PropertyByName(LevelDocument.Sprites)!;
        _classes = new CellClasses(site.Schema, levelClass: site.OwnerClass!);
        _width = width;
        _height = height;
        _layers = [.. _classes.Layers.Select(_ => new PlainObject?[width * height])];
        _things = new List<TreeValue>?[width * height];
        _flags = new int[width * height];
        _isStoredZero = new bool[width * height];
    }

    internal GridNode Read()
    {
        for (int layer = 0; layer < _layers.Length; layer++)
        {
            string name = _classes.Layers[layer];
            if (_document[name] is { } value)
            {
                ReadLayer(value, layer, site: _level.ForName(name));
            }
        }

        if (_document[LevelDocument.Explored] is { } explored)
        {
            ReadExplored(explored, site: _level.ForName(LevelDocument.Explored));
        }

        if (_document[LevelDocument.Viewed] is { } viewed)
        {
            CellPicture.Read(viewed, _flags, _width, _height, bit: LevelDocument.ViewedBit, site: _level.ForName(LevelDocument.Viewed));
        }

        if (_layers.Length == 0 && _document[LevelDocument.Cells] is { } cells)
        {
            ReadCells(cells, site: _level.ForName(LevelDocument.Cells));
        }
        else if (_layers.Length != 0 && _document[LevelDocument.Things] is { } things)
        {
            ReadThings(things, site: _level.ForName(LevelDocument.Things));
        }

        ReadMarks();
        return new GridNode(_width, _height, fields: Fields());
    }

    private void ReadLayer(JsonValue value, int layer, DocumentSite site)
    {
        JsonObject parts = value as JsonObject ?? throw site.Mismatch("A layer is a legend and rows.", at: value);
        foreach (JsonMember member in parts.Members)
        {
            if (member.Name is not (LevelDocument.Legend or LevelDocument.Rows))
            {
                throw site.ForName(member.Name).Fail(Codes.UnknownMember, message: $"A layer has no member \"{member.Name}\".", at: member.Value, value: member.Name);
            }
        }

        JsonValue legend = parts[LevelDocument.Legend] ?? throw site.Fail(Codes.MissingMember, message: "A layer needs a Legend.", at: parts);
        JsonValue rowList = parts[LevelDocument.Rows] ?? throw site.Fail(Codes.MissingMember, message: "A layer needs Rows.", at: parts);
        Dictionary<string, PlainObject> kinds = ReadLegend(legend, layer, site: site.ForName(LevelDocument.Legend));
        DocumentSite rowsSite = site.ForName(LevelDocument.Rows);
        List<JsonValue> rows = CellPicture.Rows(rowList, _height, site: rowsSite);
        for (int y = 0; y < _height; y++)
        {
            DocumentSite at = rowsSite.At(rowsSite.Path.Item(y), element: false);
            ReadRow(rows[y] as JsonString ?? throw at.Mismatch("A row is a string.", at: rows[y]), kinds, layer, y, site: at);
        }
    }

    // White space of any length separates the codes.
    private void ReadRow(JsonString row, Dictionary<string, PlainObject> kinds, int layer, int y, DocumentSite site)
    {
        Dictionary<string, PlainObject>.AlternateLookup<ReadOnlySpan<char>> kindsByCode = kinds.GetAlternateLookup<ReadOnlySpan<char>>();
        ReadOnlySpan<char> text = row.Value;
        Span<PlainObject?> cells = _layers[layer].AsSpan(y * _width, length: _width);
        int count = 0;
        int position = 0;
        while (text[position..].IndexOfAnyExcept(s_spaces) is int spaces and >= 0)
        {
            int start = position + spaces;
            int length = text[start..].IndexOfAny(s_spaces);
            ReadOnlySpan<char> code = length < 0 ? text[start..] : text.Slice(start, length);
            position = start + code.Length;
            if (count < _width && code is not [CellPicture.Nothing])
            {
                cells[count] = kindsByCode.TryGetValue(code, out PlainObject? kind)
                    ? kind
                    : throw site.Fail(Codes.Legend, message: string.Create(CultureInfo.InvariantCulture, handler: $"Cell [{count}, {y}] of {_classes.Layers[layer]} is \"{code}\", and the legend has no such code."),
                        at: CellPicture.At(row, offset: start), value: code.ToString(), constraint: $"a code of the legend or {CellPicture.Nothing}");
            }

            count++;
        }

        if (count != _width)
        {
            throw CellPicture.RowLength(row, count, _width, site);
        }
    }

    private Dictionary<string, PlainObject> ReadLegend(JsonValue value, int layer, DocumentSite site)
    {
        JsonObject legend = value as JsonObject ?? throw site.Mismatch("A legend is an object with a member for each code.", at: value);
        Dictionary<string, PlainObject> kinds = [with(StringComparer.Ordinal)];
        foreach (JsonMember member in legend.Members)
        {
            DocumentSite at = site.ForName(member.Name);
            if (member.Name.Length == 0 || member.Name.AsSpan().ContainsAnyExcept(s_codeCharacters))
            {
                throw at.Fail(Codes.Legend, message: $"\"{member.Name}\" is no code of a legend.", at: member.Value, value: member.Name, constraint: "letters and digits");
            }

            if (!kinds.TryAdd(member.Name, ReadKind(member.Value, layer, site: at)))
            {
                throw at.Fail(Codes.Duplicate, message: $"The legend has the code {member.Name} twice.", at: member.Value, value: member.Name);
            }
        }

        return kinds;
    }

    // A kind is a class and a number. An object with anything else is a thing.
    private PlainObject ReadKind(JsonValue value, int layer, DocumentSite site)
    {
        JsonObject kind = value as JsonObject ?? throw site.Mismatch("A kind of a legend is an object.", at: value);
        JsonString className = kind["$class"] as JsonString ?? throw site.Fail(Codes.MissingMember, message: "A kind of a legend needs $class.", at: kind);
        SchemaClass schemaClass = DocumentBackend.RequireClass(site, name: className.Value, family: null, at: className);
        CellClass cellClass = _classes.Get(schemaClass.Name);
        if (cellClass.Layer != layer)
        {
            throw site.Fail(Codes.ClassFamily, message: $"Class {schemaClass.Name} does not belong to {_classes.Layers[layer]}.", at: className, value: schemaClass.Name,
                constraint: schemaClass.Layer is { } own ? $"the layer {own}" : $"a place in {LevelDocument.Things}");
        }

        foreach (JsonMember member in kind.Members)
        {
            if (member.Name != "$class" && member.Name != cellClass.KindName)
            {
                throw site.ForName(member.Name).Fail(Codes.UnknownMember, message: $"A kind of a legend has no member \"{member.Name}\". An object with a state stands in {LevelDocument.Things}.",
                    at: member.Value, value: member.Name);
            }
        }

        SchemaProperty property = schemaClass.PropertyByName(CellClass.Kind)!;
        JsonValue name = kind[cellClass.KindName] ?? throw site.Fail(Codes.MissingMember, message: $"A kind of a legend needs {cellClass.KindName}.", at: kind);
        JsonValue stated = cellClass.KindNames!.For(site.Engine).Read(name, site.Context, path: site.Path.Member(cellClass.KindName), member: cellClass.KindName);
        IntegerNode number = (IntegerNode)property.Codec.ReadTree(stated, site: site.For(property, parent: null, ownerClass: schemaClass))!;
        return new PlainObject(cellClass, kind: number.Value == 0 ? null : number);
    }

    private void ReadExplored(JsonValue value, DocumentSite site)
    {
        JsonObject pictures = value as JsonObject ?? throw site.Mismatch("Explored is an object with a picture for each player.", at: value);
        foreach (JsonMember member in pictures.Members)
        {
            DocumentSite at = site.ForName(member.Name);
            int player = Enumerable.Range(0, count: LevelDocument.Players).FirstOrDefault(position => LevelDocument.PlayerName(position) == member.Name, defaultValue: -1);
            if (player < 0)
            {
                throw at.Fail(Codes.UnknownMember, message: $"\"{member.Name}\" is no player.", at: member.Value, value: member.Name,
                    constraint: $"{LevelDocument.PlayerName(0)} to {LevelDocument.PlayerName(LevelDocument.Players - 1)}");
            }

            CellPicture.Read(member.Value, _flags, _width, _height, bit: 1 << player, site: at);
        }
    }

    private void ReadThings(JsonValue value, DocumentSite site)
    {
        JsonArray things = value as JsonArray ?? throw site.Mismatch("Things is a list of objects.", at: value);
        CheckCount(things, site);
        for (int index = 0; index < things.Items.Count; index++)
        {
            DocumentSite at = site.At(site.Path.Item(index), element: false);
            JsonObject thing = things.Items[index] as JsonObject ?? throw at.Mismatch("A thing is an object.", at: things.Items[index]);
            JsonValue place = thing[LevelDocument.Place] ?? throw at.Fail(Codes.MissingMember, message: $"A thing needs {LevelDocument.Place}.", at: thing);
            if (place is not JsonArray { Items: [JsonInteger placeX, JsonInteger placeY] })
            {
                throw at.ForName(LevelDocument.Place).Mismatch("The place of a thing is [x, y].", at: place);
            }

            if (placeX.Value < 0 || placeX.Value >= _width || placeY.Value < 0 || placeY.Value >= _height)
            {
                throw at.ForName(LevelDocument.Place).Fail(Codes.Range, message: "The place of a thing is outside the level.", at: place, value: JsonWriter.ToMinimalText(place),
                    constraint: string.Create(CultureInfo.InvariantCulture, handler: $"a cell of a level of {_width} by {_height}"));
            }

            AddSprite(thing, x: (int)placeX.Value, y: (int)placeY.Value, at.Path, keyName: LevelDocument.Place);
        }
    }

    private void ReadCells(JsonValue value, DocumentSite site)
    {
        List<JsonValue> rows = CellPicture.Rows(value, _height, site);
        for (int y = 0; y < _height; y++)
        {
            DocumentSite rowSite = site.At(site.Path.Item(y), element: false);
            JsonArray row = rows[y] as JsonArray ?? throw rowSite.Mismatch("A row of cells is a list.", at: rows[y]);
            if (row.Items.Count != _width)
            {
                throw CellPicture.RowLength(row, count: row.Items.Count, _width, site: rowSite);
            }

            for (int x = 0; x < _width; x++)
            {
                DocumentSite at = rowSite.At(rowSite.Path.Item(x), element: false);
                JsonArray cell = row.Items[x] as JsonArray ?? throw at.Mismatch("A cell is the list of its objects.", at: row.Items[x]);
                CheckCount(cell, site: at);
                for (int spriteIndex = 0; spriteIndex < cell.Items.Count; spriteIndex++)
                {
                    AddSprite(cell.Items[spriteIndex], x, y, path: at.Path.Item(spriteIndex), keyName: null);
                }
            }
        }
    }

    private static void CheckCount(JsonArray list, DocumentSite site)
    {
        if (list.Items.Count > site.Context.Limits.CollectionItems)
        {
            throw site.Fail(Codes.Limit, message: "A collection has too many items.", at: list, value: null, constraint: $"at most {site.Context.Limits.CollectionItems} items");
        }
    }

    private void AddSprite(JsonValue item, int x, int y, DocumentNodePath path, string? keyName)
    {
        DocumentSite site = _site.AtCell(x, y).For(_sprites, parent: null, ownerClass: _fieldClass).At(path, element: false);
        (_things[(y * _width) + x] ??= []).Add(((CreatedObjectCodec)_sprites.Codec).ReadItem(item, site, keyName));
    }

    // The marks that the objects give, and those of the residue. A picture of another size is from
    // before the level changed its size, and it says nothing about the new one.
    private void ReadMarks()
    {
        CellMarks marks = new(_classes, _width, _height);
        for (int cellIndex = 0; cellIndex < _flags.Length; cellIndex++)
        {
            int y = Math.DivRem(cellIndex, _width, result: out int x);
            foreach (PlainObject?[] layer in _layers)
            {
                layer[cellIndex]?.AddTo(marks, x, y);
            }

            foreach (TreeValue thing in _things[cellIndex] ?? [])
            {
                marks.Add(thing, x, y);
            }
        }

        DocumentSite site = _level.ForName(Residue.Member).ForName(_site.Property!.Name);
        JsonString[]? picture = null;
        if (_site.Original is { } original)
        {
            JsonValue rows = (original as JsonObject)?[LevelDocument.Marks] ?? throw site.Mismatch($"The residue of the cells is a picture of the {LevelDocument.Marks}.", at: original);
            JsonString[] lines = [.. ((rows as JsonArray)?.Items ?? []).OfType<JsonString>()];
            picture = lines.Length == _height && Array.TrueForAll(lines, line => line.Value.Length == _width) ? lines : null;
        }

        for (int cellIndex = 0; cellIndex < _flags.Length; cellIndex++)
        {
            int y = Math.DivRem(cellIndex, _width, result: out int x);
            char mark = picture?[y].Value[x] ?? CellPicture.Nothing;
            _isStoredZero[cellIndex] = mark == LevelDocument.StoredZero;
            int stored = mark switch
            {
                CellPicture.Nothing => marks[cellIndex],
                >= '0' and <= '7' => mark - '0',
                LevelDocument.StoredZero => 0,
                _ => throw site.ForName(LevelDocument.Marks).Fail(Codes.Legend, message: string.Create(CultureInfo.InvariantCulture, handler: $"The mark of cell [{x}, {y}] is \"{mark}\"."),
                    at: CellPicture.At(picture![y], offset: x), value: mark.ToString(), constraint: $"{CellPicture.Nothing}, 0 to 7 or {LevelDocument.StoredZero}"),
            };
            _flags[cellIndex] |= stored << MoveMarks.Shift;
        }
    }

    private ObjectNode[] Fields()
    {
        IntegerCodec codec = (IntegerCodec)_fieldClass.PropertyByName(LevelDocument.Flags)!.Codec;
        Dictionary<int, IntegerNode> numbers = [];
        ObjectNode[] fields = new ObjectNode[_flags.Length];
        for (int index = 0; index < fields.Length; index++)
        {
            ObjectNode field = new(className: null, slot: null);
            if (Sprites(index) is { } sprites)
            {
                field.Add(LevelDocument.Sprites, sprites);
            }

            if (_flags[index] != 0 || _isStoredZero[index])
            {
                if (!numbers.TryGetValue(_flags[index], out IntegerNode? number))
                {
                    numbers.Add(_flags[index], number = codec.Node(_flags[index]));
                }

                field.Add(LevelDocument.Flags, number);
            }

            fields[index] = field;
        }

        return fields;
    }

    private SequenceNode? Sprites(int index)
    {
        int y = Math.DivRem(index, _width, result: out int x);
        int count = _things[index]?.Count ?? 0;
        PlainObject? only = null;
        foreach (PlainObject?[] layer in _layers)
        {
            if (layer[index] is { } plain)
            {
                only = plain;
                count++;
            }
        }

        if (count == 0 || (count == 1 && only is not null))
        {
            return only?.Alone(x, y);
        }

        TreeValue[] sprites = new TreeValue[count];
        int next = 0;
        foreach (PlainObject?[] layer in _layers)
        {
            if (layer[index] is { } plain)
            {
                sprites[next] = plain.At(x, y);
                next++;
            }
        }

        _things[index]?.CopyTo(sprites, arrayIndex: next);
        return new SequenceNode(sprites);
    }

    /// <summary>The objects of one kind of a legend. The cells share the object where the original does not store the cell in it.</summary>
    private sealed class PlainObject
    {
        private readonly CellClass _class;
        private readonly IntegerNode? _kind;
        private readonly ObjectNode? _node;
        private readonly SequenceNode? _alone;

        internal PlainObject(CellClass cellClass, IntegerNode? kind)
        {
            _class = cellClass;
            _kind = kind;
            if (cellClass.IsSameEverywhere)
            {
                _node = cellClass.Place(kind, x: 0, y: 0);
                _alone = new SequenceNode([_node]);
            }
        }

        internal ObjectNode At(int x, int y) => _node ?? _class.Place(_kind, x, y);

        internal SequenceNode Alone(int x, int y) => _alone ?? new SequenceNode([At(x, y)]);

        internal void AddTo(CellMarks marks, int x, int y) => marks.Add(_class, kind: _kind?.Value ?? 0, x, y);
    }
}
