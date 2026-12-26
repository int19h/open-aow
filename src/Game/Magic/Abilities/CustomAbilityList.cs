// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Formats.Tree;

using Aow.Rtl;

using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.Magic.Abilities;

// The abilities of an owner. The original keeps a buffer of bits and a count of bits that never shrinks.
// The count is not kept here (deviations.md, section 281).
public class CustomAbilityList(CustomNode? owner) : EngineObject(owner)
{
    /// <summary>
    /// The abilities that this owner itself has, in the order of the catalog. Each element is the
    /// object that the pack of this owner registers. The value is immutable: a change replaces it.
    /// </summary>
    public AbilitySet OwnAbilities { get; private set; } = AbilitySet.Empty;

    // Ability.PAS:942
    public override void Dispose()
    {
        Clear();
        base.Dispose();
    }

    // Ability.PAS:1161
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        int count = persister.Int32("AbilityCount", OriginalAbilityBits.CountFor(OwnAbilities));
        // A load without the bits keeps the abilities of the owner, so the buffer starts with them.
        byte[] bits = OriginalAbilityBits.Write(OwnAbilities, count: count);
        persister.BitArray("AbilityBits", count: count, bits: bits);
        if (persister.Loading)
        {
            OwnAbilities = OriginalAbilityBits.Read(bits, count: count, abilities: GetEngine().GamePack.AbilityControl);
        }
    }

    // Ability.PAS:948
    public override void Clear()
    {
        base.Clear();
        ClearOwnAbilities();
    }

    // Ability.PAS:1216
    public virtual void ListAbilities(DelphiStringCollection text, AbilitySelectionTypes types)
    {
        text.Clear();
        foreach (Ability ability in OwnAbilities)
        {
            if ((ability.SelectionTypes & types) != AbilitySelectionTypes.None)
            {
                _ = text.AddObject(ability.GetName(null), item: IntToObject(ability.AbilityId.Value));
            }
        }
    }

    internal void AddOwnAbility(Ability ability) => OwnAbilities = OwnAbilities.Add(ability);

    internal void RemoveOwnAbility(AbilityId abilityId) => OwnAbilities = OwnAbilities.Remove(abilityId);

    /// <summary>Takes away each own ability that <paramref name="predicate"/> refuses. The data of an ability stays.</summary>
    private protected void KeepOwnAbilities(Func<Ability, bool> predicate) => OwnAbilities = OwnAbilities.Where(predicate);

    internal void ClearOwnAbilities() => OwnAbilities = AbilitySet.Empty;

    private protected void TakeOwnAbilities(CustomAbilityList source) => OwnAbilities = source.OwnAbilities;

    /// <summary>True when the owner itself has the ability. A hero asks for his items too with <see cref="Troop.HasAbility"/>.</summary>
    public bool HasOwnAbility(AbilityId abilityId) => OwnAbilities.Contains(abilityId);
}
