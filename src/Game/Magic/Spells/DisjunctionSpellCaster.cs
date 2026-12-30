// Translated from GlobalSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Spells;

// enchantment, dispel chance. inherited spell ID, source unit, references
public class DisjunctionSpellCaster(CustomNode? owner) : SpellCaster(owner)
{
    // GlobalSpells.pas:846. The window will not set a chance above this.
    private const int DispelChanceCeiling = 75;

    // GlobalSpells.pas:805. Each point of the chance takes this share of the enchantment's dispel mana.
    private const double DispelManaChanceFactor = 0.02;

    public override SpellCasterView InputView => SpellCasterView.Disjunction;

    /// <summary>
    /// The enchantment that the player chose, or null for none. It can end while the window is open, see
    /// <see cref="SelectedEnchantment"/>.
    /// </summary>
    public GlobalEnchantment? Enchantment { get; set; }

    public int DispelChance
    {
        get;
        set
        {
            field = value;
            if (field < 1)
            {
                field = 1;
            }

            if (field > DispelChanceCeiling)
            {
                field = DispelChanceCeiling;
            }
        }
    } = 50;

    // GlobalSpells.pas:868
    public override Verdict CanCast()
    {
        // FPlayer is on TAbstractUnit. FCastingProgress is on THero, so only that read tests for a hero.
        Verdict verdict = base.CanCast();
        if (!verdict.IsAllowed)
        {
            return verdict;
        }

        if (SelectedEnchantment() is not { } enchantment)
        {
            return new Verdict.Refused(GateSwitches.EmulateOriginalBugs ? null : EnchantmentNoLongerActiveText);
        }

        if (Engine.StrategicMap.GlobalMagicControl.ActiveEnchantments.Contains(GlobalEnchantmentTypes.SpellWard) && enchantment.EnchantmentType != GlobalEnchantmentType.SpellWard)
        {
            return new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: CannotDispelWhenSpellWardIsActiveText));
        }

        // The base test found the caster.
        Troop source = Source!;
        if (Engine.StrategicMap.Players[source.Player].MagicControl.CanCheat || source is not Hero hero)
        {
            return verdict;
        }

        Spell? spell = Engine.GamePack.SpellControl[SpellId.Disjunction];
        int spellCost = spell.CastingManaWithOriginalSlip;
        // A gone enchantment used to subtract one from the spell cost. Keep that total.
        int needed = GetMana() is { } mana ? spellCost + mana : spellCost - 1;
        return Engine.StrategicMap.Players[source.Player].MagicControl.Mana + hero.CastingProgress >= needed
            ? verdict
            : new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: GameText.NotEnoughManaText));
    }

    // GlobalSpells.pas:901
    public override bool Cast()
    {
        Verdict verdict = CanCast();
        if (verdict.IsAllowed)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            // CanCast found the caster and the enchantment.
            Troop source = Source!;
            if (!strategicMap.Players[source.Player].IsBusy)
            {
                DisjunctionTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
                Spell? spell = Engine.GamePack.SpellControl[SpellId.Disjunction];
                tokenEvent.Initialize(CasterSpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: spell.CastingManaWithOriginalSlip);
                tokenEvent.EnchantmentId = Enchantment!.EnchantmentId;
                tokenEvent.DispelChance = DispelChance;
                TokenControl tokenControl = strategicMap.TokenManager.GetTokenControl(source.Player);
                tokenControl.AddEvent(tokenEvent);
                return true;
            }
            else
            {
                return false;
            }
        }
        else
        {
            Engine.StrategicMap.ShowMessage(verdict.Text ?? "");
        }

        return false;
    }

    // GlobalSpells.pas:817. The original looks the id up again, so an enchantment that ended is no choice any more.
    public GlobalEnchantment? SelectedEnchantment()
        => Enchantment is not null && Engine.StrategicMap.GlobalMagicControl.Enchantments.Contains(Enchantment) ? Enchantment : null;

    // GlobalSpells.pas:828. A gone enchantment has no dispel mana.
    public int? GetMana()
    {
        GlobalEnchantment? enchantment = SelectedEnchantment();
        return enchantment is not null ? Round((double)(enchantment.DispelMana * DispelManaChanceFactor) * DispelChance) : null;
    }

    // GlobalSpells.pas:846
    public int DispelChanceMax => DispelChanceCeiling;

    // GlobalSpells.pas:851
    public bool HasEnoughMana()
    {
        // FPlayer is on TAbstractUnit. FCastingProgress is on THero, so only that read tests for a hero.
        Troop? source = Source;
        if (source is not null && SelectedEnchantment() is not null)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            if (!strategicMap.Players[source.Player].MagicControl.CanCheat)
            {
                if (source is Hero hero)
                {
                    int availableMana = strategicMap.Players[source.Player].MagicControl.Mana + hero.CastingProgress;
                    Spell? spell = Engine.GamePack.SpellControl[SpellId.Disjunction];
                    int spellCost = spell.CastingManaWithOriginalSlip;
                    int needed = GetMana() is { } mana ? spellCost + mana : spellCost - 1;
                    if (availableMana >= needed)
                    {
                        return true;
                    }
                }
            }
            else
            {
                return true;
            }
        }

        return false;
    }

    internal static string CannotDispelWhenSpellWardIsActiveText { get; } = "Cannot dispel when Spell Ward is active";

    internal static string EnchantmentNoLongerActiveText { get; } = "The enchantment can no longer be chosen";

}
