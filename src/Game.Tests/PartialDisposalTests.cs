using Aow.Game.Combat;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class PartialDisposalTests
{
    private sealed class PartialCombatMap : CombatMap
    {
        internal static PartialCombatMap? Captured { get; private set; }

        public PartialCombatMap() : base(null, holder: EngineFixture.Engine) { }

        internal static void Reset() => Captured = null;

        public override GameMapMouse CreateMouse()
        {
            Captured = this;
            throw new InvalidOperationException("mouse creation");
        }
    }

    // The CombatMap pre-inherited step stores the map in the engine slot, and
    // the GameMap body then builds its mouse and lists. A mouse failure leaves
    // those lists unset, and disposal of the stored map clears the slot with
    // no second exception.
    [Fact]
    public void PartialCombatMapDisposalClearsTheSlotWithoutASecondException()
    {
        using IDisposable combatScope = EngineFixture.UseCombatMap(null);
        PartialCombatMap.Reset();
        try
        {
            _ = Assert.Throws<InvalidOperationException>(() => new PartialCombatMap());
            PartialCombatMap map = PartialCombatMap.Captured!;
            Assert.Same(map, EngineFixture.Engine.CombatMapOrNull);
            Assert.Null(Record.Exception(map.Dispose));
            Assert.Null(EngineFixture.Engine.CombatMapOrNull);
        }
        finally
        {
            PartialCombatMap.Reset();
        }
    }
}
