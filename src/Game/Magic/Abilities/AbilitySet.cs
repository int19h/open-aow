// A set of abilities in the order of the catalog. The order is the order of the walks of the original: ascending ids.
global using AbilitySet = Aow.Engine.Collections.ImmutableOrderedSet<Aow.Game.Magic.Abilities.Ability, Aow.Game.Magic.CatalogPosition>;

namespace Aow.Game.Magic.Abilities;

/// <summary>
/// The questions of a rule that names an ability by its id. An id that no element has is an answer and no
/// error: a unit has no ability of a mod that is not loaded, and none with the id of "no ability".
/// </summary>
public static class AbilitySetExtensions
{
    extension(AbilitySet abilities)
    {
        /// <summary>True when the set holds the ability with this id.</summary>
        public bool Contains(AbilityId abilityId) => abilities.ContainsKey(new CatalogPosition(abilityId.Value));

        /// <summary>The ability with this id, or null when the set does not hold it.</summary>
        public Ability? Find(AbilityId abilityId) => abilities.GetValueOrDefault(new CatalogPosition(abilityId.Value));

        /// <summary>The set without the ability with this id, or the same set when it does not hold it.</summary>
        public AbilitySet Remove(AbilityId abilityId) => abilities.RemoveKey(new CatalogPosition(abilityId.Value));
    }
}
