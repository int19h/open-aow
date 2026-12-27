using Aow.Game.Magic.Abilities;

namespace Aow.Game.Units;

public partial class UnitSpellCaster
{
    // Spells.PAS:909. The recovered casting view aliases the hero. A missing hero has no cost.
    public int? GetRequiredMana()
    {
        Hero? hero = GetEngine().StrategicMap.UnitControl.FindUnit<Hero>(CasterSourceId);
        return hero is null ? null : hero.CastingMana(GetEngine().GamePack.SpellControl[CasterSpellId]) * GetSelectionCount();
    }
}
