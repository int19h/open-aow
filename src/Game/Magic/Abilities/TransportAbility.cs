// Translated from AoWE.pas.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Rtl.Localize;

namespace Aow.Game.Magic.Abilities;

public class TransportAbility : MultiLevelAbility
{
    // AoWAb.PAS:939
    public TransportAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.Transport)
    {
        SelectionTypes = AbilitySelectionTypes.Unit;
        MaxLevel = 7;
    }

    // AoWAb.PAS:947
    public override string GetLevelName(int level) => AbilityRules.Format(AbilityRules.TranslatePlural(Engine, text: s_transportUnitsFormat, count: level), arguments: [level.ToString(CultureInfo.InvariantCulture)]);

    private static readonly PluralText s_transportUnitsFormat = new("Transport (%s units)");
}
