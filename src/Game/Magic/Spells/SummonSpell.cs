// Translated from SummonSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.AI;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Abilities.Passive;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;

namespace Aow.Game.Magic.Spells;

// AIBasePriority, UnitIndices
public class SummonSpell : Spell
{
    public override SpellPurpose Purpose => SpellPurpose.Summon;

    // The priority for a computer player, and null when it never casts the spell.
    public int? AIBasePriority { get; protected init; }
    public UnitReferenceList UnitIndices { get; }

    // SummonSpells.pas:241
    public SummonSpell(CustomNode? owner, EngineObject holder, SpellId spellId) : base(owner, holder: holder, spellId: spellId)
    {
        UnitIndices = new UnitReferenceList();
        SpellType = SpellType.Global;
    }

    // SummonSpells.pas:288
    public override void AIPrefetchCastSpellActions(Troop source, AICastSpellActionList actions)
    {
        if (AIBasePriority is { } priority)
        {
            bool canCast = AIRequestCastSpellExpense(upkeep: AIUpkeepPriority, source: source, budget: CastingManaWithOriginalSlip, mana: ManaUpkeep);
            canCast = canCast && source.CanCastSpell(SpellId).IsAllowed;
            if (canCast)
            {
                AICastSpellAction action = CreateCastSpellAction();
                SetupCastSpellAction(source, action);
                action.Priority = priority;
                action.SetOwner(actions);
            }
        }
    }

    // SummonSpells.pas:308
    public override bool AIExecuteCastSpellAction(Troop source)
    {
        if (source.CanCastSpell(SpellId).IsAllowed)
        {
            _ = AICastSpellExpenseMade(upkeep: AIUpkeepPriority, source: source, budget: CastingManaWithOriginalSlip, mana: ManaUpkeep);
            if (source.CanCastSpellInstantly(SpellId, mana: CastingManaWithOriginalSlip).IsAllowed)
            {
                return Activate(source);
            }
            else
            {
                if (source.CastingSpellId != SpellId)
                {
                    _ = source.ExecuteStartCasting(SpellId);
                    return true;
                }
                else
                {
                    return true;
                }
            }
        }
        else
        {
            return false;
        }
    }

    // SummonSpells.pas:266
    public override bool Activate(Troop source)
    {
        if (CanActivate(source).IsAllowed)
        {
            SummonSpellTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
            tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
            SetupSummonSpellTokenEvent(tokenEvent);
            TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(source.Player);
            tokenControl.AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    protected UnitReference GetUnitReference(string name)
    {
        CatalogKey key = new(CatalogKey.BaseModId, Name: name);
        return new UnitReference(key, resource: Engine.GamePack.UnitResources.Find(key));
    }

    // SummonSpells.pas:261
    public virtual void SetupSummonSpellTokenEvent(SummonSpellTokenEvent tokenEvent)
    {
        int random = Engine.Random.Next(UnitIndices.Count);
        // A spell without units draws Random(0), which is 0, and reads the list default past the end, -1 unless a load stored another.
        UnitReference unit = UnitIndices.GetUnit(random);
        tokenEvent.UnitIndices.Items.Add(unit);
    }

    // SummonSpells.pas:283
    public int AIUpkeepPriority
    {
        get
        {
            // A spell without units reads the list default past the end, -1 unless a load stored another.
            UnitReference unit = UnitIndices.GetUnit(0).Resolve(Engine.GamePack.UnitResources);
            return Engine.GamePack.AbilityControl.GetAbility<SummonedAbility>(AbilityId.Summoned).UnitToAIUpkeepPriority(unit.Resource!);
        }
    }

    // SummonSpells.pas:255
    public int GetDispelResistance(Troop? troop) => SummonedAbility.GetDefaultDispelResistance(troop);
}
