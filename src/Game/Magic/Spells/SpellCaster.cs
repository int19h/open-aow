// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// (spell ID, source)
public class SpellCaster(CustomNode? owner) : EngineObject(owner)
{
    public SpellId CasterSpellId { get; set; }

    /// <summary>The unit that casts. It can leave the game while the player chooses, see <see cref="Source"/>.</summary>
    public Troop? CasterUnit { get; set; }

    // The dialog the input opens for this caster. The base caster opens none.
    public virtual SpellCasterView InputView => SpellCasterView.None;

    // Spells.PAS:789
    public virtual bool Cast() => true;

    // Spells.PAS:769
    // Null when the caster left the game while its casting window was open.
    public Troop? Source => CasterUnit is { IsInPlay: true } ? CasterUnit : null;

    /// <summary>
    /// The caster while the map lists it. A dead hero stays listed, so this can answer where <see cref="Source"/>
    /// does not.
    /// </summary>
    protected Troop? ListedSource => CasterUnit is { IsInUnitControl: true } ? CasterUnit : null;

    /// <summary>
    /// Whether every unit that the cast needs is still in the game. The casting window closes when this is false
    /// (deviations.md section 141).
    /// </summary>
    public virtual bool Valid() => Source is not null;

    public virtual Verdict CanCast() => Valid() ? Verdict.Allow : new Verdict.Refused();
}
