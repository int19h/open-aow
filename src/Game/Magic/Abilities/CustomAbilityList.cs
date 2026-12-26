// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Formats.Tree;

using Aow.Rtl;

using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.Magic.Abilities;

// The abilities of an owner. The original keeps a buffer of bits and their count.
public class CustomAbilityList(CustomNode? owner) : EngineObject(owner)
{
    /// <summary>
    /// The abilities that this owner itself has, in the order of the catalog. Each element is the
    /// object that the pack of this owner registers. The value is immutable: a change replaces it.
    /// </summary>
    public AbilitySet OwnAbilities { get; private set; } = AbilitySet.Empty;

    /// <summary>
    /// The count that the original stores beside the bits: one more than the highest id that was
    /// ever added or removed. It does not shrink when an ability leaves.
    /// </summary>
    public int AbilityCount { get; internal set; }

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
        int count = persister.Int32("AbilityCount", AbilityCount);
        // A load without the bits keeps the abilities of the owner, so the buffer starts with them.
        byte[] bits = OriginalAbilityBits.Write(OwnAbilities, count: count);
        persister.BitArray("AbilityBits", count: count, bits: bits);
        if (persister.Loading)
        {
            AbilityCount = count;
            OwnAbilities = count == 0 ? AbilitySet.Empty : OriginalAbilityBits.Read(bits, count: count, abilities: GetEngine().GamePack.AbilityControl);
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

    internal void AddOwnAbility(Ability ability)
    {
        OwnAbilities = OwnAbilities.Add(ability);
        CoverPosition(ability.CatalogPosition);
    }

    internal void RemoveOwnAbility(AbilityId abilityId)
    {
        OwnAbilities = OwnAbilities.Remove(abilityId);
        // The original grows its buffer before it clears a bit, also for an ability that is not there.
        CoverPosition(new CatalogPosition(abilityId.Value));
    }

    /// <summary>Takes away each own ability that <paramref name="predicate"/> refuses. The data of an ability stays.</summary>
    private protected void KeepOwnAbilities(Func<Ability, bool> predicate) => OwnAbilities = OwnAbilities.Where(predicate);

    internal void ClearOwnAbilities()
    {
        OwnAbilities = AbilitySet.Empty;
        AbilityCount = 0;
    }

    private protected void TakeOwnAbilities(CustomAbilityList source)
    {
        OwnAbilities = source.OwnAbilities;
        AbilityCount = source.AbilityCount;
    }

    private void CoverPosition(CatalogPosition position) => AbilityCount = Math.Max(AbilityCount, position.Slot + 1);

    public void SetAbilitySet(AbilityId index, int value)
    {
        if (value == 0)
        {
            RemoveOwnAbility(index);
            return;
        }

        AddOwnAbility(GetEngine().GamePack.AbilityControl.FindAbility(index)
            ?? throw new InvalidOperationException($"No ability is registered for {index}."));
    }

    public bool GetAbilitySetAt(AbilityId index) => OwnAbilities.Contains(index);
}
