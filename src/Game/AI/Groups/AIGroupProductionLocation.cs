// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;

using Aow.Game.World.Map;

using Aow.Game.World.Structures;

namespace Aow.Game.AI.Groups;

// production control, location, moves, transporter, path strength
public sealed class AIGroupProductionLocation(CustomNode? owner) : EngineObject(owner), IOwned<AIGroupProductionLocationList>, IOwnedSink<AIGroupProductionLocationList>
{
    // A reference list holds the location and owns it only while the list saves or loads it, and
    // nothing else owns it. AcceptsOwner admits only that list.
    public new AIGroupProductionLocationList Owner => GetOwner<AIGroupProductionLocationList>();

    protected sealed override bool AcceptsOwner(CustomNode owner) => owner is AIGroupProductionLocationList;

    void IOwnedSink<AIGroupProductionLocationList>.SetOwner(AIGroupProductionLocationList owner) => SetOwner(owner);

    // The finder sets it when it makes the location.
    public ProductionControl ProductionControl { get; init; } = null!;
    public MapCoordinate Location { get; init; }
    public int MovePoints { get; init; }
    public Troop? Transporter { get; init; }
    public int PathStrength { get; set; }

    // AIGroup.pas:903. The original always answers true. A place that was razed or taken since the finder listed it
    // takes no orders from this group any more (docs/specs/deviations.md section 155).
    public bool Validate(AIGroupControl control)
        => control.Group.Player is PlayerId player && ProductionControl.GetPlayer() == player;
}
