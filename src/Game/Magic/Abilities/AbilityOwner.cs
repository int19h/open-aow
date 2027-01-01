// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;

using Aow.Formats.Tree;

using Aow.Game.Combat;
using Aow.Game.Session;
using Aow.Game.World.Movement;

using Aow.Rtl;

using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.Magic.Abilities;

// (AbilityData,)
public class AbilityOwner(CustomNode? owner) : EngineObject(owner), ITurnCycle
{
    /// <summary>
    /// The abilities that this owner itself has, in the order of the catalog. Each element is the
    /// object that the pack of this owner registers. The value is immutable: a change replaces it.
    /// </summary>
    public AbilitySet OwnAbilities { get; private set; } = AbilitySet.Empty;

    public AbilityData? AbilityData { get; set; }

    // Ability.PAS:942. Dispose clears the set, so a walk that is still on the old array sees no ability.
    public override void Dispose()
    {
        Clear();
        base.Dispose();
    }

    // Ability.PAS:1762
    // The load follows AbilityDataIds, as the original ReadWrite does: one AbilityData per stored id, from the slot of
    // that id, and a slot AbilityDataIds does not name stays unread. The original reads the data only beside ability bits,
    // and its count that never shrinks keeps the bits of an owner that lost all abilities. That count is gone here
    // (deviations.md, section 281), so the data of such an owner stands alone and is read as well.
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        // Ability.PAS:1161. The original writes these two properties on TCustomAbilityList, before the data.
        int count = persister.Int32("AbilityCount", OriginalAbilityBits.CountFor(OwnAbilities));
        // A load without the bits keeps the abilities of the owner, so the buffer starts with them.
        byte[] bits = OriginalAbilityBits.Write(OwnAbilities, count: count);
        persister.BitArray("AbilityBits", count: count, bits: bits);
        if (persister.Loading)
        {
            OwnAbilities = OriginalAbilityBits.Read(bits, count: count, abilities: Engine.GamePack.AbilityControl);
        }

        if (persister.Loading)
        {
            List<AbilityId> ids = [];
            _ = persister.IdList(name: "AbilityDataIds", list: ids, defaultValue: 0);
            AbilityData? previous = null;
            for (int i = 0; i < ids.Count; i++)
            {
                AbilityData? data = persister.CreatedSlot<AbilityData>("AbilityData", slot: ids[i].Value, persistable: null);
                if (data is not null)
                {
                    int abilityId = AbilityIdExtensions.ToOriginal(data.GetAbilityId());
                    string member = data switch
                    {
                        MultiLevelAbilityData => "LevelAbilityId",
                        DurationAbilityData => "AbilityId",
                        UnitEnchantmentAbilityData => "EnchantmentAbilityId",
                        _ => "AbilityId",
                    };
                    PersistNarrowing.RequireFit(persister, name: $"AbilityData[{ids[i]}].{member}", value: abilityId, fits: abilityId == ids[i].Value, targetType: $"slot {ids[i]}");
                }
                previous?.Next = data;

                previous = data;
                AbilityData ??= data;
            }

            persister.Skip("AbilityData");
            return;
        }

        // Under the translate stream the original takes its read branch, and the stream's empty
        // property table holds no ability bits, so no ability data is visited.
        if (AbilityData is null || persister.Translating())
        {
            return;
        }

        List<AbilityId> stored = [];
        for (AbilityData? data = AbilityData; data is not null; data = data.Next)
        {
            stored.Add(AbilityId.FromInt32(AbilityIdExtensions.ToOriginal(data.GetAbilityId())));
        }

        _ = persister.IdList(name: "AbilityDataIds", list: stored, defaultValue: 0);
        for (AbilityData? data = AbilityData; data is not null; data = data.Next)
        {
            _ = persister.CreatedSlot("AbilityData", slot: AbilityIdExtensions.ToOriginal(data.GetAbilityId()), persistable: data);
        }
    }

    // Ability.PAS:948 and Ability.PAS:1667
    public override void Clear()
    {
        ClearOwnAbilities();
        while (AbilityData is not null)
        {
            RemoveAbilityData(AbilityData);
        }
    }

    // Ability.PAS:1998
    public virtual void StartDayAfterChildren() => TriggerNewDay();

    // Ability.PAS:1998
    public virtual void StartTurnAfterChildren(PlayerId? player) => TriggerNewTurn(player ?? PlayerId.FromInt32(PlayerId.NoneValue));

    public virtual void CompleteTurnStartAfterChildren(PlayerId? player)
    {
    }

    // Ability.PAS:2004
    public virtual void ListAbilities(DelphiStringCollection text, AbilitySelectionTypes types)
    {
        text.Clear();
        foreach (Ability ability in OwnAbilities)
        {
            if ((ability.SelectionTypes & types) != AbilitySelectionTypes.None)
            {
                _ = text.AddObject(ability.GetName(this), item: IntToObject(ability.AbilityId.Value));
            }
        }
    }

    internal void AddOwnAbility(Ability ability) => OwnAbilities = OwnAbilities.Add(ability);

    internal void RemoveOwnAbility(AbilityId abilityId) => OwnAbilities = OwnAbilities.Remove(abilityId);

    /// <summary>Takes away each own ability that <paramref name="predicate"/> refuses. The data of an ability stays.</summary>
    private protected void KeepOwnAbilities(Func<Ability, bool> predicate) => OwnAbilities = OwnAbilities.Where(predicate);

    internal void ClearOwnAbilities() => OwnAbilities = AbilitySet.Empty;

    private protected void TakeOwnAbilities(AbilityOwner source) => OwnAbilities = source.OwnAbilities;

    /// <summary>True when the owner itself has the ability. A hero asks for his items too with <see cref="Troop.HasAbility"/>.</summary>
    public bool HasOwnAbility(AbilityId abilityId) => OwnAbilities.Contains(abilityId);

    // Ability.PAS:1758
    public virtual int Execute() => 1;

    // Ability.PAS:1676
    public virtual string GetOwnerName() => "";

    // Ability.PAS:1927
    public virtual string GetOwnAbilityName(AbilityId abilityId) => Engine.GamePack.AbilityControl[abilityId].GetName(this);

    // Ability.PAS:1947
    public virtual MoveTypes GetAbilityMoveTypes(AbilityId abilityId) => Engine.GamePack.AbilityControl[abilityId].GetMoveTypes(this);

    // Ability.PAS:1951
    public virtual DamageTypes GetAbilityProtectionTypes(AbilityId abilityId) => Engine.GamePack.AbilityControl[abilityId].GetProtectionTypes(this);

    // Ability.PAS:1955
    public virtual DamageTypes GetAbilityImmunityTypes(AbilityId abilityId) => Engine.GamePack.AbilityControl[abilityId].GetImmunityTypes(this);

    // Ability.PAS:1959
    public virtual int GetOwnAbilityLevel(AbilityId abilityId) => Engine.GamePack.AbilityControl[abilityId].GetLevel(this);

    // Ability.PAS:1963
    public virtual bool GetOwnAbilityEnabled(AbilityId abilityId) => OwnAbilities.Find(abilityId) is { } ability && ability.GetEnabled(this);

    // Ability.PAS:1672
    public virtual AbilitySelectionTypes AbilitySelectionTypes => AbilitySelectionTypes.None;

    // Ability.PAS:1837
    public virtual void Changed()
    {
    }

    // Ability.PAS:1840
    public virtual bool ExpandAbility(AbilityId abilityId)
    {
        bool result = Engine.GamePack.AbilityControl[abilityId].Expand(this);
        if (result)
        {
            Changed();
        }

        return result;
    }

    // Ability.PAS:1845
    public virtual bool RemoveAbility(AbilityId abilityId)
    {
        bool result = Engine.GamePack.AbilityControl[abilityId].Remove(this);
        if (result)
        {
            Changed();
        }

        return result;
    }

    // Ability.PAS:1678
    public void ValidateOwnerTypeAbilities()
    {
        AbilitySelectionTypes types = AbilitySelectionTypes;
        KeepOwnAbilities(ability => (ability.SelectionTypes & types) != AbilitySelectionTypes.None);
    }

    // Ability.PAS:1688
    public AbilityData? GetAbilityData(AbilityId abilityId)
    {
        AbilityData? data = AbilityData;
        while (data is not null && data.GetAbilityId() != abilityId)
        {
            data = data.Next;
        }

        return data;
    }

    // The data for one ability, typed by the caller. Each call site names the
    // data class its ability id stores, so the lookup keeps the single cast. The caller knows that
    // the owner has the ability with its data. Without the data the call still returns null, and a
    // reader that asks whether the owner has it asks FindAbilityData.
    public T GetAbilityData<T>(AbilityId abilityId) where T : AbilityData => (T)GetAbilityData(abilityId)!;

    /// <summary>The data of the ability, or null when the owner has none.</summary>
    public T? FindAbilityData<T>(AbilityId abilityId) where T : AbilityData => GetAbilityData<T>(abilityId);

    // Ability.PAS:1696
    public void AssignAbility(AbilityOwner source)
    {
        while (AbilityData is not null)
        {
            RemoveAbilityData(AbilityData);
        }

        TakeOwnAbilities(source);
        AbilityData? data = source.AbilityData;
        while (data is not null)
        {
            AddAbilityData(data.Copy<AbilityData>(Engine));
            data = data.Next;
        }
    }

    // Ability.PAS:1712
    public void AddAbilityData(AbilityData data)
    {
        data.Next = AbilityData;
        AbilityData = data;
    }

    // Ability.PAS:1717
    public void RemoveAbilityData(AbilityData data)
    {
        AbilityData? current = AbilityData;
        AbilityData? previous = null;
        while (current is not null && current != data)
        {
            previous = current;
            current = current.Next;
        }

        if (current == data)
        {
            // { Original dereferences nil when Data is nil. }
            if (previous is not null)
            {
                previous.Next = current.Next;
            }
            else
            {
                AbilityData = current.Next;
            }

            current.Dispose();
        }
    }

    // Ability.PAS:1736
    public void RemoveAbilityDataId(AbilityId abilityId)
    {
        AbilityData? current = AbilityData;
        AbilityData? previous = null;
        while (current is not null && current.GetAbilityId() != abilityId)
        {
            previous = current;
            current = current.Next;
        }

        if (current is not null && current.GetAbilityId() == abilityId)
        {
            if (previous is not null)
            {
                previous.Next = current.Next;
            }
            else
            {
                AbilityData = current.Next;
            }

            current.Dispose();
        }
    }

    // Ability.PAS:1818
    public void UpdateDefaultAbilities(AbilityOwner source)
    {
        // The walk goes from the last ability to the first, and the order of the data follows from it.
        foreach (Ability ability in source.OwnAbilities.Reversed)
        {
            if (!OwnAbilities.Contains(ability) || ability.GetLevel(source) > ability.GetLevel(this))
            {
                AbilityData? data = source.GetAbilityData(ability.AbilityId);
                if (data is not null)
                {
                    RemoveAbilityDataId(ability.AbilityId);
                    data = data.Copy<AbilityData>(Engine);
                    AddAbilityData(data);
                }

                AddOwnAbility(ability);
            }
        }
    }

    // Ability.PAS:1850
    public int GetAbilityAttackAll()
    {
        int result = 0;
        foreach (Ability ability in OwnAbilities)
        {
            if (ability.GetEnabled(this))
            {
                result = (result + ability.GetAttack(this)).TruncateToSByte();
            }
        }

        return result;
    }

    // Ability.PAS:1858
    public int GetAbilityDefenseAll()
    {
        int result = 0;
        foreach (Ability ability in OwnAbilities)
        {
            if (ability.GetEnabled(this))
            {
                result = (result + ability.GetDefense(this)).TruncateToSByte();
            }
        }

        return result;
    }

    // Ability.PAS:1866
    public int AbilityResistanceAll
    {
        get
        {
            int result = 0;
            foreach (Ability ability in OwnAbilities)
            {
                if (ability.GetEnabled(this))
                {
                    result = (result + ability.GetResistance(this)).TruncateToSByte();
                }
            }

            return result;
        }
    }

    // Ability.PAS:1874
    public int AbilityDamageAll
    {
        get
        {
            int result = 0;
            foreach (Ability ability in OwnAbilities)
            {
                if (ability.GetEnabled(this))
                {
                    result = (result + ability.GetDamage(this)).TruncateToSByte();
                }
            }

            return result;
        }
    }

    // Ability.PAS:1882
    public MoveTypes AbilityMoveTypesAll
    {
        get
        {
            MoveTypes result = MoveTypes.None;
            if (GetOwnAbilityEnabled(AbilityId.Walking))
            {
                result |= MoveTypes.Walking;
            }

            if (GetOwnAbilityEnabled(AbilityId.Flying) || GetOwnAbilityEnabled(AbilityId.WindWalking) || GetOwnAbilityEnabled(AbilityId.Floating))
            {
                result |= MoveTypes.Flying;
            }

            if (GetOwnAbilityEnabled(AbilityId.Swimming) || GetOwnAbilityEnabled(AbilityId.Sailing) || GetOwnAbilityEnabled(AbilityId.WaterWalking) || GetOwnAbilityEnabled(AbilityId.LiquidForm))
            {
                result |= MoveTypes.Swimming;
            }

            if (GetOwnAbilityEnabled(AbilityId.Forestry) || GetOwnAbilityEnabled(AbilityId.FreeMovement))
            {
                result |= MoveTypes.Forestry;
            }

            if (GetOwnAbilityEnabled(AbilityId.CaveCrawling) || GetOwnAbilityEnabled(AbilityId.FreeMovement))
            {
                result |= MoveTypes.CaveCrawling;
            }

            if (GetOwnAbilityEnabled(AbilityId.Mountaineering) || GetOwnAbilityEnabled(AbilityId.FreeMovement))
            {
                result |= MoveTypes.Mountaineering;
            }

            if (GetOwnAbilityEnabled(AbilityId.FireImmunity) || GetOwnAbilityEnabled(AbilityId.FireAura))
            {
                // The original set constant is $40.
                result |= MoveTypes.LavaCrossing;
            }

            if (GetOwnAbilityEnabled(AbilityId.Tunneling))
            {
                // The original set constant is $80.
                result |= MoveTypes.Tunneling;
            }

            return result;
        }
    }

    // Ability.PAS:1903
    public DamageTypes AbilityProtectionTypesAll
    {
        get
        {
            DamageTypes result = DamageTypes.None;
            if (GetOwnAbilityEnabled(AbilityId.PhysicalProtection) || GetOwnAbilityEnabled(AbilityId.LiquidForm))
            {
                result |= DamageTypes.Physical;
            }

            if (GetOwnAbilityEnabled(AbilityId.FireProtection) || GetOwnAbilityEnabled(AbilityId.FireProtectionEnchantment))
            {
                result |= DamageTypes.Fire;
            }

            if (GetOwnAbilityEnabled(AbilityId.MagicProtection))
            {
                result |= DamageTypes.Magic;
            }

            if (GetOwnAbilityEnabled(AbilityId.ColdProtection))
            {
                result |= DamageTypes.Cold;
            }

            if (GetOwnAbilityEnabled(AbilityId.LightningProtection))
            {
                result |= DamageTypes.Lightning;
            }

            if (GetOwnAbilityEnabled(AbilityId.PoisonProtection))
            {
                result |= DamageTypes.Poison;
            }

            if (GetOwnAbilityEnabled(AbilityId.DeathProtection) || GetOwnAbilityEnabled(AbilityId.Blessed))
            {
                result |= DamageTypes.Death;
            }

            if (GetOwnAbilityEnabled(AbilityId.HolyProtection))
            {
                result |= DamageTypes.Holy;
            }

            return result;
        }
    }

    // Ability.PAS:1915
    public DamageTypes AbilityImmunityTypesAll
    {
        get
        {
            DamageTypes result = DamageTypes.None;
            if (GetOwnAbilityEnabled(AbilityId.PhysicalImmunity))
            {
                result |= DamageTypes.Physical;
            }

            if (GetOwnAbilityEnabled(AbilityId.FireImmunity) || GetOwnAbilityEnabled(AbilityId.FireAura))
            {
                result |= DamageTypes.Fire;
            }

            if (GetOwnAbilityEnabled(AbilityId.MagicImmunity))
            {
                result |= DamageTypes.Magic;
            }

            if (GetOwnAbilityEnabled(AbilityId.ColdImmunity))
            {
                result |= DamageTypes.Cold;
            }

            if (GetOwnAbilityEnabled(AbilityId.LightningImmunity))
            {
                result |= DamageTypes.Lightning;
            }

            if (GetOwnAbilityEnabled(AbilityId.PoisonImmunity))
            {
                result |= DamageTypes.Poison;
            }

            if (GetOwnAbilityEnabled(AbilityId.DeathImmunity))
            {
                result |= DamageTypes.Death;
            }

            if (GetOwnAbilityEnabled(AbilityId.HolyImmunity))
            {
                result |= DamageTypes.Holy;
            }

            return result;
        }
    }

    // Ability.PAS:1967
    public void TriggerNewDay()
    {
        using Troop.OperationPin pin = this is Troop troop ? troop.PinOperation() : default;
        try
        {
            foreach (Ability ability in OwnAbilities)
            {
                // An ability can take another one away, and what left does not act any more.
                if (OwnAbilities.Contains(ability))
                {
                    ability.NewDay(this);
                }
            }
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }
    }

    // Ability.PAS:1977
    public void TriggerNewTurn(PlayerId player)
    {
        using Troop.OperationPin pin = this is Troop troop ? troop.PinOperation() : default;
        foreach (Ability ability in OwnAbilities)
        {
            // An ability can take another one away, and what left does not act any more.
            if (OwnAbilities.Contains(ability))
            {
                ability.NewTurn(this, player);
            }
        }
    }

    // Ability.PAS:1984
    public void TriggerNewCombatTurn(CombatObject combat, CombatPlayerId combatPlayer)
    {
        using Troop.OperationPin pin = this is Troop troop ? troop.PinOperation() : default;
        foreach (Ability ability in OwnAbilities)
        {
            // An ability can take another one away, and what left does not act any more.
            if (OwnAbilities.Contains(ability))
            {
                ability.NewCombatTurn(combat, combatPlayer);
            }
        }
    }

    // Ability.PAS:1991
    public void TriggerCombatDone(CombatObject combat)
    {
        using Troop.OperationPin pin = this is Troop troop ? troop.PinOperation() : default;
        foreach (Ability ability in OwnAbilities)
        {
            // An ability can take another one away, and what left does not act any more.
            if (OwnAbilities.Contains(ability))
            {
                ability.CombatDone(combat);
            }
        }
    }

    // Ability.PAS:2018
    public void ListAbilities(DelphiStringCollection text)
    {
        text.Clear();
        foreach (Ability ability in OwnAbilities)
        {
            string name = ability.GetName(this);
            if (!IsEmpty(name))
            {
                _ = text.AddObject(name, item: IntToObject(ability.AbilityId.Value));
            }
        }
    }
}
