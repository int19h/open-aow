// Translated from AoWE.pas.
using Aow.Engine;

using Aow.Engine.Nodes;
using Aow.Formats.Tree;

using Aow.Game.Session;
using Aow.Game.Units;

namespace Aow.Game.AI.Groups;

// hunted units
public class HuntAIGroup(CustomNode? owner) : AIGroup(owner), IAIGroupClass
{

    // AIGroup.pas:1442
    public new const int ClassId = 136_288;

    /// <summary>The hunted units, in the order in which the group got them.</summary>
    public List<HuntTarget> Targets { get; } = [];

    /// <summary>The stored default of <see cref="Targets"/>, 0 from the constructor. A load keeps a different one.</summary>
    public int TargetUnitIdsDefault { get; private set; }

    // AIGroup.pas:1473
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        bool isLoaded = persister.Loading && persister.Has("TargetUnitIds");
        List<int> unitIds = [.. Targets.Select(static target => target.UnitId)];
        TargetUnitIdsDefault = persister.Int32List(name: "TargetUnitIds", list: unitIds, defaultValue: TargetUnitIdsDefault);
        if (isLoaded)
        {
            Targets.Clear();
            Targets.AddRange(unitIds.Select(static unitId => new HuntTarget(unitId)));
        }
    }

    // The map attaches its groups last, so every unit of the map is in the unit control by now.
    public override void AttachToEngineAfterChildren(GameEngine engine)
    {
        UnitControl unitControl = engine.StrategicMap.UnitControl;
        for (int i = 0; i < Targets.Count; i++)
        {
            Targets[i] = Targets[i].Resolve(unitControl);
        }

        base.AttachToEngineAfterChildren(engine);
    }

    // AIGroup.pas:1457
    // True when any live target belongs to the player. The original overwrites its result on
    // every entry, so index 0 alone decides (AIGroup.pas:1457, deviations.md). Tornado adds
    // one target, and a raze defender group adds every attacker of one player
    // (Structure.SetupRazeDefenderAIGroup). The rules differ only when the target at index 0
    // is gone and a later target of the player still lives.
    public override bool HuntingPlayer(PlayerId? player)
        => Targets.Any(target => target.LiveTroop is { } troop && troop.Player == player);

    // AIGroup.pas:1452
    public override EngineClass GroupControlClass() => EngineClass.Of<HuntAIGroupControl>();

    // AIGroup.pas:1447
    public static new GroupBehavior Behavior => GroupBehavior.Hunt;

}
