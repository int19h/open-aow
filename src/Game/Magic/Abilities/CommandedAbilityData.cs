// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;

using Aow.Formats.Tree;
using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities;

// (ability ID, commander ID, command ability ID, original combat player)
public class CommandedAbilityData(CustomNode? owner) : AbilityData(owner)
{
    public new const int ClassId = 131_757;

    public AbilityId AbilityId { get; set; }
    /// <summary>The id of the commander, for the reason that <see cref="CommandAbilityData.CommandedUnits"/> gives.</summary>
    public byte SourceId { get; set; }
    public AbilityId CommandAbilityId { get; set; }
    public CombatPlayerId OriginalCombatPlayer { get; set; }

    // AoWAb.PAS:5005
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        AbilityId = persister.Id("AbilityId", value: AbilityId, width: IdWidth.Int32, fallback: 0);
        CommandAbilityId = persister.Id("CommandAbilityId", value: CommandAbilityId, width: IdWidth.Int32, fallback: 0);
        SourceId = persister.Narrow<byte>("SourceId", persister.Byte("SourceId", value: SourceId));
        OriginalCombatPlayer = persister.Id("OriginalCombatPlayer", value: OriginalCombatPlayer, width: IdWidth.Byte);
    }

    // AoWAb.PAS:5001
    public override AbilityId? GetAbilityId() => AbilityId;

}
