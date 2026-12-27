// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// (spell ID, source ID)
public class SpellCaster(CustomNode? owner) : EngineObject(owner)
{
    public SpellId CasterSpellId { get; set; }
    public int CasterSourceId { get; set; }

    // The dialog the input opens for this caster. The base caster opens none.
    public virtual SpellCasterView InputView => SpellCasterView.None;

    // Spells.PAS:789
    public virtual bool Cast() => true;

    // Spells.PAS:769
    // Null when the caster left the game while its casting window was open.
    public Troop? Source => GetEngine().StrategicMap.UnitControl.FindUnitInPlay(CasterSourceId);

    /// <summary>
    /// Whether every unit that the cast needs is still in the game. The casting window closes when this is false
    /// (deviations.md section 141).
    /// </summary>
    public virtual bool Valid() => Source is not null;

    public virtual Verdict CanCast() => Valid() ? Verdict.Allow : new Verdict.Refused();
}
