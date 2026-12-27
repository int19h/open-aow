// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.World.Map;

namespace Aow.Game.Units;

// (target-unit users, selection bits)
public partial class UnitSpellCaster : SpellCaster
{
    // Spells.PAS:859
    public UnitSpellCaster(CustomNode? owner) : base(owner) => TargetUnits = new UnitUserList(null) { Holder = CreationHolder() };

    public override SpellCasterView InputView => SpellCasterView.UnitTargets;

    public UnitUserList TargetUnits { get; }
    public int SelectionMask { get; private set; }
    public bool AllowMultipleTargets { get; set; }
    public int ValidSelection { get; set; }

    public bool IsDisposed { get; private set; }

    // Spells.PAS:864
    // The input that takes the caster disposes it, or the window that it opens does. That gives back the
    // holds of TargetUnits on its troops.
    public override void Dispose()
    {
        IsDisposed = true;
        TargetUnits.Dispose();
        base.Dispose();
    }

    // Spells.PAS:947
    public override Verdict CanCast()
    {
        StrategicMap strategicMap = GetEngine().StrategicMap;
        if (strategicMap.UnitControl.FindUnitInPlay<Hero>(CasterSourceId) is not { } hero)
        {
            return new Verdict.Refused();
        }

        if (SelectionMask == 0)
        {
            return new Verdict.Refused(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.NoUnitSelectedText));
        }

        if (strategicMap.Players.GetPlayers(hero.Player).MagicControl.GetCheatEnabled())
        {
            return Verdict.Allow;
        }

        // FindUnit can miss a hero that FindUnitInPlay already accepted. The old missing
        // result was -1, and -1 compared as enough mana. Keep that allowance.
        if (GetRequiredMana() is not { } mana)
        {
            return Verdict.Allow;
        }

        if (hero.CastingReady() && hero.CastingSpellId == CasterSpellId)
        {
            // The token charges nothing for the first successful target and one current
            // per-target cost for each later one. The gate credits that current cost, so
            // it asks for the same amount.
            mana -= hero.CastingMana(GetEngine().GamePack.SpellControl[CasterSpellId]);
        }

        return mana > hero.GetCastingPoints()
            ? new Verdict.Refused(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.NotEnoughChannelingPointsText))
            : mana <= strategicMap.Players.GetPlayers(hero.Player).MagicControl.Mana
                ? Verdict.Allow
                : new Verdict.Refused(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.NotEnoughManaText));
    }

    // Spells.PAS:981
    public override bool Cast()
    {
        bool result;
        if (CanCast().IsAllowed)
        {
            Troop? source = GetEngine().StrategicMap.UnitControl.FindUnit(CasterSourceId);
            if (source is not null)
            {
                using UnitUserList targets = new(null)
                {
                    Holder = CreationHolder()
                };
                for (int i = 0, last = TargetUnits.Count - 1; i <= last; i++)
                {
                    if (((1 << i) & SelectionMask) != 0)
                    {
                        _ = targets.AddUnit(TargetUnits.GetUnit(i));
                    }
                }

                result = GetEngine().GamePack.SpellControl.GetSpell<UnitSpell>(CasterSpellId).CastSpell(source, targets);
            }
            else
            {
                return true;
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // Spells.PAS:896
    public int GetSelectionCount()
    {
        int result = 0;
        int bits = SelectionMask;
        while (bits != 0)
        {
            if ((bits & 1) != 0)
            {
                result += 1;
            }

            bits = bits >>> 1;
        }

        return result;
    }

    // Spells.PAS:869
    public void SetSelection(int selection)
    {
        int validSelection = selection;
        Troop? source = GetEngine().StrategicMap.UnitControl.FindUnit(CasterSourceId);
        validSelection = GetEngine().GamePack.SpellControl.GetSpell<UnitSpell>(CasterSpellId).ValidateUnitSelection(source, targets: TargetUnits, selection: validSelection);
        SelectionMask = validSelection;
    }
}
