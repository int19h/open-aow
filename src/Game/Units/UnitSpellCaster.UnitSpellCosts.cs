using Aow.Game.Magic.Abilities;

namespace Aow.Game.Units;

public partial class UnitSpellCaster
{
    // Spells.PAS:909. The recovered casting view aliases the hero. A missing hero has no cost.
    public int? GetRequiredMana() => ListedSource is Hero hero ? GetRequiredMana(hero) : null;

    private int GetRequiredMana(Hero hero) => hero.CastingMana(GetEngine().GamePack.SpellControl[CasterSpellId]) * GetSelectionCount();
}
