// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Rtl;

namespace Aow.Game.Units;

// gold, mana, structures, army strength, heroes
public sealed class TurnInfoItem(CustomNode? owner) : EngineObject(owner)
{
    private const int ArmyStrengthSuperiorityDivisor = 100;
    private const int StructureSuperiorityWeight = 10;
    private const int ResourceSuperiorityShift = 3;
    private const int HeroSuperiorityWeight = 100;

    public new const int ClassId = 131_739;

    public int Gold { get; set; }
    public int Mana { get; set; }
    public int Structures { get; set; }
    public int ArmyStrength { get; set; }
    public int Heroes { get; set; }

    // Player.PAS:161
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Gold = persister.Int32("Gold", value: Gold);
        Mana = persister.Int32("Mana", value: Mana);
        Structures = persister.Int32("Structures", value: Structures);
        ArmyStrength = persister.Int32("ArmyStrength", value: ArmyStrength);
        Heroes = persister.Byte("Heroes", value: Heroes.TruncateToByte());
    }

    // Player.PAS:171
    public int Superiority => (ArmyStrength / ArmyStrengthSuperiorityDivisor) + (Structures * StructureSuperiorityWeight) + (Gold >>> ResourceSuperiorityShift) + (Mana >>> ResourceSuperiorityShift) + (Heroes * HeroSuperiorityWeight);
}
