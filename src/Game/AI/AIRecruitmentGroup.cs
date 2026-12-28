// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.AI.Groups;
using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;

namespace Aow.Game.AI;

// location, group, moves, transporter, path strength
public sealed class AIRecruitmentGroup(CustomNode? owner) : EngineObject(owner), IOwned<AIRecruitmentGroupList>, IOwnedSink<AIRecruitmentGroupList>
{
    // A reference list holds the recruitment group and owns it only while the list saves or loads it, and
    // nothing else owns it. AcceptsOwner admits only that list.
    public new AIRecruitmentGroupList Owner => GetOwner<AIRecruitmentGroupList>();

    protected sealed override bool AcceptsOwner(CustomNode owner) => owner is AIRecruitmentGroupList;

    void IOwnedSink<AIRecruitmentGroupList>.SetOwner(AIRecruitmentGroupList owner) => SetOwner(owner);

    public MapCoordinate Location { get; init; }
    // The finder sets it. Each list that has this entry holds the group.
    public AIGroup Group { get; init; } = null!;
    public int MovePoints { get; init; }
    public Troop? Transporter { get; init; }
    public int PathStrength { get; set; }

    // AIGroup.pas:788
    public bool Validate(AIGroupControl control)
    {
        if (Group.Units.Count != 0)
        {
            MapCoordinate location = Group.GetLocation();
            return location.X == Location.X && location.Y == Location.Y && location.MapLevel == Location.MapLevel && Group.Player == control.Group.Player;
        }
        else
        {
            return false;
        }
    }
}
