using System.Globalization;
using Aow.Formats.Mapping;
using Aow.Formats.Schema;
using Aow.Formats.Tree;

namespace Aow.Formats.Original;

/// <summary>
/// Gives the levels of an original map their positions as numbers, and moves everything in the map
/// that names a level by its number. The editor of the original leaves a gap when it removes a level
/// (deviations.md section 356). A place whose number belongs to no level, or to two, becomes no place,
/// and a line in <see cref="Findings"/> names it.
/// </summary>
internal sealed class LevelRenumbering : TreeMemberVisitor
{
    private const int LevelShift = 16;
    private const long LevelMask = 0xFF_0000;

    private readonly LevelNumbers _numbers;
    private readonly List<string> _findings;

    // The stored number and the position of the level around the visited object. Null outside of a level.
    private (int Number, int Position)? _level;
    private int _nextPosition;

    private LevelRenumbering(LevelNumbers numbers, List<string> findings, FormatSchema schema)
        : base(schema)
    {
        _numbers = numbers;
        _findings = findings;
    }

    /// <summary>Whether a level of the map in this tree has another number than its position.</summary>
    internal static bool IsNeeded(ObjectNode root, SchemaClass schemaClass, FormatSchema schema)
        => Maps(root, schemaClass, schema).Any(map => !NumbersOf(map.Root, schema).ArePositions);

    /// <summary>
    /// Changes the tree. The result has a line for the map and one for each place that is lost, and
    /// none when the numbers are right already.
    /// </summary>
    internal static IReadOnlyList<string> Apply(ObjectNode root, SchemaClass schemaClass, FormatSchema schema)
    {
        List<string> findings = [];
        foreach ((ObjectNode map, SchemaClass mapClass) in Maps(root, schemaClass, schema))
        {
            LevelNumbers numbers = NumbersOf(map, schema);
            if (!numbers.ArePositions)
            {
                findings.Add($"The levels of the map have the numbers {numbers}. They get new ones, from 0 up.");
                new LevelRenumbering(numbers, findings, schema).VisitObject(map, schemaClass: mapClass);
            }
        }

        return findings;
    }

    // The tree is a map, or a campaign that holds one.
    private static IEnumerable<(ObjectNode Root, SchemaClass Class)> Maps(ObjectNode root, SchemaClass schemaClass, FormatSchema schema)
    {
        if (schemaClass.InheritsFrom("GameMap"))
        {
            yield return (root, schemaClass);
        }

        foreach ((_, TreeValue value) in root.Members)
        {
            if (value is NestedDocumentNode nested && schema.Find(nested.ClassName) is { } nestedClass && nestedClass.InheritsFrom("GameMap"))
            {
                yield return (nested.Root, nestedClass);
            }
        }
    }

    private static LevelNumbers NumbersOf(ObjectNode map, FormatSchema schema)
        => new([.. Children(map, family: "MapContainer", schema)
            .SelectMany(container => Children(container, family: "MapLevel", schema))
            .Select(static level => Integer(level, name: "HexLevel"))]);

    private static IEnumerable<ObjectNode> Children(ObjectNode node, string family, FormatSchema schema)
        => (node.Find("Children") as ChildListNode)?.Children.Where(child => child.ClassName is { } name && schema.Find(name)?.InheritsFrom(family) == true) ?? [];

    private static int Integer(ObjectNode node, string name) => node.Find(name) is IntegerNode number ? (int)number.Value : 0;

    internal override void VisitObject(ObjectNode node, SchemaClass schemaClass)
    {
        if (!schemaClass.InheritsFrom("MapLevel"))
        {
            base.VisitObject(node, schemaClass);
            return;
        }

        // The levels come in their order, and no level holds another one.
        _level = (Integer(node, name: "HexLevel"), _nextPosition);
        SetInteger(node, schemaClass, name: "HexLevel", value: _nextPosition);
        _nextPosition++;
        base.VisitObject(node, schemaClass);
        _level = null;
    }

    protected override void VisitMember(ObjectNode holder, SchemaClass holderClass, SchemaProperty property, TreeValue value)
    {
        string member = $"{property.Owner.Name}.{property.Name}";
        switch (member)
        {
            // The two views are positions in the list of the file and no numbers. The original looks the level up by
            // the position (HSMAP.PAS:677), keeps it below the count of the levels (HSEngine.pas:4705) and copies it
            // into the view of a player (Player.PAS:1053). So the view shows the same level after the renumbering.
            case "GameMap.ViewMapLevel" when value is IntegerNode view && view.Value >= _numbers.Count:
                SetInteger(holder, schemaClass: holderClass, property.Name, value: 0);
                _findings.Add(string.Create(CultureInfo.InvariantCulture, handler: $"{member} shows the level {view.Value}, which the map does not have. It shows the first level now."));
                break;
            case "Player.View" when value is RecordNode view:
                (int viewX, int viewY, int viewLevel) = CoordinateCodec.Parts(view);
                if (viewX != -1 && viewLevel >= _numbers.Count)
                {
                    Lose(holder, holderClass, property, place: (viewX, viewY, viewLevel));
                }

                break;
            case "Player.View":
                break;
            // An altar keeps the place of its storm in the parameter of the order.
            case "StructureTokenEvent.Param" when value is IntegerNode target && IsStorm(holder):
                holder.Replace(property.Name, Packed(target, member));
                break;
            default:
                VisitPlace(holder, holderClass, property, value, member);
                break;
        }
    }

    private void VisitPlace(ObjectNode holder, SchemaClass holderClass, SchemaProperty property, TreeValue value, string member)
    {
        switch (value)
        {
            case RecordNode record when property.Codec is CoordinateCodec codec:
                (int x, int y, int level) = CoordinateCodec.Parts(record);
                if (x == -1 || level < 0)
                {
                    break;
                }

                // An army and an animation keep their own place, so the level around them is the one they name.
                int? position = member is "Army.Location" or "Animation.Location" && _level is { } own && own.Number == level ? own.Position : _numbers.PositionOf(level);
                if (position is not { } moved)
                {
                    Lose(holder, holderClass, property, place: (x, y, level));
                }
                else if (moved != level)
                {
                    holder.Replace(property.Name, codec.WithLevel(record, level: moved));
                }

                break;
            case IntegerNode packed when property.Place is PackedPlace:
                holder.Replace(property.Name, Packed(packed, member));
                break;
            case DefaultListNode path when property.Codec is RunListCodec { HoldsPlaces: true }:
                VisitPath(holder, property, path, member);
                break;
            default:
                break;
        }
    }

    // A path with a step on no level leads nowhere, so all of it goes.
    private void VisitPath(ObjectNode holder, SchemaProperty property, DefaultListNode path, string member)
    {
        List<long> steps = [];
        foreach (long step in path.Items)
        {
            if (Move(step) is not { } moved)
            {
                _findings.Add($"{member} has a step at {Text(step)}, and {Reason(LevelOf(step))}. The path is empty now.");
                holder.Replace(property.Name, new DefaultListNode(path.Width, defaultValue: path.Default, items: []));
                return;
            }

            steps.Add(moved);
        }

        holder.Replace(property.Name, new DefaultListNode(path.Width, defaultValue: path.Default, items: steps));
    }

    private IntegerNode Packed(IntegerNode stored, string member)
    {
        if (Move(stored.Value) is { } moved)
        {
            return new IntegerNode(stored.Width, stored.Signed, value: moved, stored.Mapping);
        }

        _findings.Add($"{member} is {Text(stored.Value)}, and {Reason(LevelOf(stored.Value))}. It is no place now.");
        return new IntegerNode(stored.Width, stored.Signed, value: PackedPlace.None, stored.Mapping);
    }

    // The number with the new level, the same number when it names no place, or null when its level is lost.
    private long? Move(long packed)
        => (sbyte)packed == -1 || LevelOf(packed) < 0 ? packed
            : _numbers.PositionOf(LevelOf(packed)) is { } position ? (packed & ~LevelMask) | ((long)position << LevelShift)
            : null;

    private static int LevelOf(long packed) => (sbyte)(packed >> LevelShift);

    private bool IsStorm(ObjectNode order)
        => Integer(order, name: "Action") == 0 && Schema.Resolve("game", classId: Integer(order, name: "StructureClassId"))?.InheritsFrom("Altar") == true;

    private void Lose(ObjectNode holder, SchemaClass holderClass, SchemaProperty property, (int X, int Y, int Level) place)
    {
        CoordinateCodec codec = (CoordinateCodec)property.Codec;
        _findings.Add($"{property} is {Text(place.X, place.Y, place.Level)}, and {Reason(place.Level)}. It is no place now.");
        // A teleport without a destination has the corner, as a new one in the editor of the original does.
        holder.Replace(property.Name, holderClass.InheritsFrom("Teleport") ? codec.Node(default) : codec.Node((-1, -1, -1)));
    }

    private static string Reason(int level) => string.Create(CultureInfo.InvariantCulture, handler: $"no single level has the number {level}");

    private static string Text(long packed) => Text((byte)packed, (byte)(packed >> 8), LevelOf(packed));

    private static string Text(int x, int y, int level) => string.Create(CultureInfo.InvariantCulture, handler: $"[{x}, {y}, {level}]");

    private static void SetInteger(ObjectNode node, SchemaClass schemaClass, string name, int value)
    {
        if (node.Find(name) is IntegerNode stored)
        {
            node.Replace(name, new IntegerNode(stored.Width, stored.Signed, value, stored.Mapping));
        }
        else if (value != 0)
        {
            // The level counts from 0 up, and a stored object leaves out a zero.
            IntegerCodec codec = (IntegerCodec)schemaClass.PropertyByName(name)!.Codec;
            node.Insert(name, codec.Node(value), ordinal: schemaClass.OrdinalOf);
        }
    }
}
