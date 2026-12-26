using Aow.Game.Magic.Abilities;

namespace Aow.Game.Units;

public partial class UnitSpellCaster
{
    // Spells.PAS:909. The recovered casting view aliases the hero.
    public int GetRequiredMana()
    {
        Hero? hero = GetEngine().StrategicMap.UnitControl.FindUnit<Hero>(CasterSourceId);
        return hero is null ? -1 : hero.CastingMana(GetEngine().GamePack.SpellControl[CasterSpellId]) * GetSelectionCount();
    }
}
