namespace Aow.Game.Magic.Spells;

/// <summary>
/// What a cast on the map is good for. A seat that plays without the windows finds its target and its place in the list
/// of casts by it (deviations.md section 363). The first value is the most urgent one.
/// </summary>
public enum SpellPurpose
{
    /// <summary>Takes the army of the caster away from here.</summary>
    Escape,

    /// <summary>Takes the army of the caster to an own town.</summary>
    Retreat,

    /// <summary>Harms an enemy army and what is around it.</summary>
    Strike,

    /// <summary>Gives an own unit its hit points back.</summary>
    Mend,

    /// <summary>Gives the units of an area their hit points back.</summary>
    MendArea,

    /// <summary>Enchants an own town.</summary>
    Prosper,

    /// <summary>Shows the land around the caster.</summary>
    Scout,

    /// <summary>Makes a way for own units over water.</summary>
    Bridge,

    /// <summary>Brings a unit or a hero to the caster.</summary>
    Summon,

    /// <summary>Enchants an own unit.</summary>
    Strengthen,

    /// <summary>Harms a town of an enemy, or takes a razed one.</summary>
    Raid,

    /// <summary>Changes the rules of the whole realm.</summary>
    Rule,

    /// <summary>Puts something harmful on fields that an enemy army passes.</summary>
    Block,

    /// <summary>Has no clear use without a plan of its own, or needs a choice in a window.</summary>
    Other,
}
