// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;

using Aow.Game.Magic.Spells;

using Aow.Game.Session;

namespace Aow.Game.AI;

public class ResearchSpellAIPlayerAction(CustomNode? owner) : AIPlayerAction(owner), IAIPlayerActionClass
{
    private const int CastDurationWeightFactor = 100;
    private const int ResearchEstimateBase = 100;

    private readonly record struct ResearchChoice(SpellId Spell, int Value);

    // Spells.PAS:1504
    public override bool Process()
    {
        if (Control.Player.PlayerIndex != PlayerId.Independent && Control.Player.MagicControl.ResearchSpellId is null)
        {
            SpellList spells = new();
            List<ResearchChoice> choices = [];
            Control.Player.MagicControl.ListResearchSpells(spells, spellTypes: SpellTypes.Combat | SpellTypes.Unit | SpellTypes.Global);
            for (int i = 0, last = spells.Count - 1; i <= last; i++)
            {
                // The magic control lists only spells.
                int weight = (spells[i]!.CastDuration * CastDurationWeightFactor) + ResearchEstimateBase;
                Spell spell = spells[i]!;
                int netPowerToResearch = Control.Player.MagicControl.GetNetPowerToResearch();
                weight -= Control.Player.MagicControl.ResearchTurns(netPowerToResearch, points: spell.ResearchCost);
                if (weight <= 0)
                {
                    weight = 1;
                }

                choices.Add(new ResearchChoice(spells[i]!.SpellId, Value: weight));
            }

            if (choices.Count != 0)
            {
                Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
                int index = choices.PickWeightedIndex(weight: choice => choice.Value, bonus: 0, generator: Engine.Random);
                ResearchChoice pickedChoice = choices[index];
                _ = Control.Player.MagicControl.ExecuteResearchSpell(SpellId.FromOriginal(pickedChoice.Spell.Value));
            }
        }

        return false;
    }

    // Spells.PAS:1502
    // inherited player control
    public static new int Priority => 22;

}
