// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Session;
using Aow.Rtl;

namespace Aow.Game.Combat;

public class CombatPlayer(CustomNode? owner) : EngineObject(owner)
{
    // Combat2.pas:115
    public new const int ClassId = 131_744;

    /// <summary>The player who fights here, or null when the attacked field had no owner any more as the battle began.</summary>
    public PlayerId? Player { get; set; } = PlayerId.Independent;
    public int IndependentRelation { get; set; }
    public int SideIndex { get; set; }

    // Combat2.pas:118
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Player = persister.OptionalPlayer(name: "Player", value: Player, width: IdWidth.UnsignedByte, fallback: 0);
        IndependentRelation = persister.Byte("IndependentRelation", value: IndependentRelation.TruncateToByte());
        SideIndex = persister.RawByte("SideIndex", value: SideIndex.TruncateToByte());
    }
}
