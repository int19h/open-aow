// Translated from AoWE.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Nodes;

using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.World.Movement;

// Path, PathMovePoints, MoveObject, MovePoints, Priority, Selection, MovePosition, Valid
public sealed class MoveSettings(CustomNode? owner) : EngineObject(owner)
{

    public MovePath Path { get; } = [];
    public int PathMovePoints { get; set; }
    public object? MoveObject { get; init; }
    public int MovePoints { get; set; }
    public int Moves { get; set; }

    [SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Construction snapshots record this field, and the property getter multiplies it by the remaining path length.")]
    private readonly int _priority = 1;

    public TroopSelection SelectedUnits { get; set; }
    public int MovePosition { get; set; }
    public bool Valid { get; set; }

    // Structur.PAS:4024
    public MapCoordinate MoveLocation => Path.Count > MovePosition && MovePosition >= 0 ? Path.List[MovePosition].Location : MapCoordinate.None;

    // Structur.PAS:4034
    public int MovePrio => (Path.Count - MovePosition) * _priority;
}
