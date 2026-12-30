using Aow.Game.Magic.Spells;

namespace Aow.Game.Tests;

// AoWSpellBook.pas line 345 drops a spell when its id is at least 100 and its battle effect is none.
// 100 is Solar Flare, the first combat spell. Every spell GameClasses registers at that number or above
// is a CombatSpell, and every CombatSpell is in that range.
// The fixture engine does not run GameClasses.Register. Each spell class that nothing else extends is one
// RegisterSpell call there.
[Collection("Engine")]
[EngineState]
public sealed class SpellBookCombatSpellTests
{
    [Fact]
    public void EveryRegisteredSpellMatchesTheSolarFlareRangeAndCombatSpell()
    {
        SpellControl control = EngineFixture.Engine.GamePack.SpellControl;
        int countBefore = control.RegisteredSpells.Count;
        List<Spell> created = [];
        try
        {
            foreach (Type type in LeafSpellTypes())
            {
                Spell spell = (Spell)Activator.CreateInstance(type, args: [null, EngineFixture.Engine])!;
                created.Add(spell);
                control.RegisterSpell(spell);
            }

            int seen = 0;
            int combat = 0;
            foreach (Spell? spell in control.RegisteredSpells)
            {
                if (spell is null)
                {
                    continue;
                }

                seen++;
                bool oldAnswer = spell.SpellId.Value >= SpellId.SolarFlare.Value;
                bool newAnswer = spell is CombatSpell;
                Assert.Equal(oldAnswer, actual: newAnswer);
                if (newAnswer)
                {
                    combat++;
                }
            }

            Assert.Equal(108, seen);
            Assert.True(seen > combat && combat > 0, userMessage: $"registered {seen}, combat {combat}");
        }
        finally
        {
            foreach (Spell spell in created)
            {
                if (ReferenceEquals(control.FindSpell(spell.SpellId), spell))
                {
                    control.UnregisterSpell(spell);
                }
                else
                {
                    spell.Dispose();
                }
            }

            if (control.RegisteredSpells.Count > countBefore)
            {
                control.RegisteredSpells.RemoveRange(countBefore, count: control.RegisteredSpells.Count - countBefore);
            }
        }
    }

    // A spell class with a subclass is a base such as CombatSpell. GameClasses registers the leaves.
    private static List<Type> LeafSpellTypes()
    {
        Type[] types = typeof(Spell).Assembly.GetTypes();
        List<Type> leaves = [];
        foreach (Type type in types)
        {
            if (type.IsAbstract || !type.IsSubclassOf(typeof(Spell)))
            {
                continue;
            }

            bool hasSubclass = false;
            foreach (Type other in types)
            {
                if (other != type && type.IsAssignableFrom(other))
                {
                    hasSubclass = true;
                    break;
                }
            }

            if (!hasSubclass)
            {
                leaves.Add(type);
            }
        }

        return leaves;
    }
}
