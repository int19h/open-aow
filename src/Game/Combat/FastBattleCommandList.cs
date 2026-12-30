// Translated from AoWE.pas.
using Aow.Engine.Collections;

namespace Aow.Game.Combat;

// source, source side, target side, combat, command list
public sealed class FastBattleCommandList
{
    // AIGroup.pas:6716
    public FastBattleCommandList(CombatObject source, FastBattle combat, CombatSide side)
    {
        _commands = [];
        Source = source;
        Combat = combat;
        SourceSide = side;
        TargetSide = SourceSide.SideIndex == 0 ? Combat.Sides[(int)CombatSideIndex.Defender] : Combat.Sides[(int)CombatSideIndex.Attacker];
    }

    public CombatObject Source { get; }
    public CombatSide SourceSide { get; }
    public CombatSide TargetSide { get; }
    public FastBattle Combat { get; }

    private readonly List<FastBattleCommand> _commands;

    // AIGroup.pas:6734
    public void Clear() => _commands.Clear();

    // AIGroup.pas:6742
    // Only a new command is added, so every slot below the count holds one.
    public FastBattleCommand this[int index] => _commands[index];

    // AIGroup.pas:6747
    public int Count => _commands.Count;

    // AIGroup.pas:6752
    public void Add(FastBattleCommand command) => _commands.Add(command);

    // AIGroup.pas:6757
    public void Delete(int index) => _commands.RemoveAt(index);

    // AIGroup.pas:6768
    public void Sort() => _commands.SortDelphi(CompareFastBattleCommands);

    private static int CompareFastBattleCommands(FastBattleCommand? firstCommand, FastBattleCommand? secondCommand) => secondCommand!.ExpectedDamageValue - firstCommand!.ExpectedDamageValue;
}
