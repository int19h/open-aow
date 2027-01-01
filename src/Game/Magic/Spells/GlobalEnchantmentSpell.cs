// Translated from GlobalEnchantmentSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.AI;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;

namespace Aow.Game.Magic.Spells;

// AIBasePriority
public class GlobalEnchantmentSpell(CustomNode? owner, EngineObject holder, SpellId spellId) : Spell(owner, holder: holder, spellId: spellId)
{
    public override SpellPurpose Purpose => SpellPurpose.Rule;

    // The priority for a computer player, and null when it never casts the spell.
    public int? AIBasePriority { get; protected init; }

    // GlobalEnchantmentSpells.pas:429
    public override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        if (executeCount == 0)
        {
            // GlobalEnchantmentSpell.Activate constructs the GlobalEnchantmentSpellTokenEvent this spell executes.
            // Activate gives the event its enchantment, and the event keeps it until its disposal.
            _ = ((GlobalEnchantmentSpellTokenEvent)tokenEvent).Enchantment!.Cast(source.Player);
        }

        return false;
    }

    // GlobalEnchantmentSpells.pas:494
    public override void AIPrefetchCastSpellActions(Troop source, AICastSpellActionList actions)
    {
        if (AIBasePriority is not { } priority)
        {
            return;
        }

        bool canCastSpell = AICanCastSpell(source);
        if (canCastSpell)
        {
            canCastSpell = AIRequestCastSpellExpense(upkeep: AIUpkeepPriority(), source: source, budget: CastingManaWithOriginalSlip, mana: ManaUpkeep);
        }

        if (canCastSpell)
        {
            AICastSpellAction action = CreateCastSpellAction();
            SetupCastSpellAction(source, action);
            action.Priority = priority;
            action.SetOwner(actions);
        }
    }

    // GlobalEnchantmentSpells.pas:507
    public override bool AIExecuteCastSpellAction(Troop source)
    {
        if (AICanCastSpell(source))
        {
            _ = AICastSpellExpenseMade(upkeep: AIUpkeepPriority(), source: source, budget: CastingManaWithOriginalSlip, mana: ManaUpkeep);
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

    // GlobalEnchantmentSpells.pas:435
    public override Verdict CanActivate(Troop source)
    {
        Verdict verdict = base.CanActivate(source);
        if (verdict.IsAllowed)
        {
            if (!Engine.StrategicMap.GlobalMagicControl.ActiveEnchantments.Contains(GlobalEnchantmentTypes.SpellWard))
            {
                GlobalEnchantment? enchantment = CreateEnchantment();
                if (enchantment is not null)
                {
                    SetupEnchantment(source, enchantment);
                    verdict = enchantment.CanCast(source.Player);
                    enchantment.Dispose();
                }
            }
            else
            {
                return new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: GameText.CannotCastGlobalEnchantmentWhenSpellWardIsActiveText));
            }
        }

        return verdict;
    }

    // GlobalEnchantmentSpells.pas:458
    public override bool Activate(Troop source)
    {
        if (CanActivate(source).IsAllowed && !Engine.StrategicMap.Players[source.Player].IsBusy)
        {
            GlobalEnchantmentSpellTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
            tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
            // Each spell of the game creates an enchantment. Only this base class creates none.
            tokenEvent.Enchantment = CreateEnchantment();
            SetupEnchantment(source, tokenEvent.Enchantment!);
            TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(source.Player);
            tokenControl.AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // GlobalEnchantmentSpells.pas:476
    public virtual bool AICanCastSpell(Troop source)
    {
        bool result = AIBasePriority is not null && source.CanCastSpell(SpellId).IsAllowed;
        return result && CanActivate(source).IsAllowed;
    }

    // GlobalEnchantmentSpells.pas:419
    public virtual GlobalEnchantment? CreateEnchantment() => null;

    // GlobalEnchantmentSpells.pas:424
    public virtual void SetupEnchantment(Troop source, GlobalEnchantment enchantment) => enchantment.EnchantmentManaUpkeep = ManaUpkeep;

    // GlobalEnchantmentSpells.pas:484
    public int AIUpkeepPriority()
    {
        // { Original creates the base enchantment here. }
        GlobalEnchantment enchantment = new(null)
        {
            Holder = CreationHolder()
        };
        int result = enchantment.GetAIUpkeepPriority();
        enchantment.Dispose();
        return result;
    }
}
