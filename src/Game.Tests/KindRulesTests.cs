using System.Collections.Immutable;
using System.Reflection;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;

namespace Aow.Game.Tests;

/// <summary>What the lookups by kind promise, for each kind that the enum or the interface has.</summary>
public sealed class KindRulesTests
{
    private static readonly PlayerType[] s_byStrength = [PlayerType.Cpu1, PlayerType.Cpu2, PlayerType.Cpu3, PlayerType.Cpu4, PlayerType.Cpu5];

    [Fact]
    public void AStrongerComputerPlayerIsNeverWorseOff()
    {
        foreach ((PlayerType weaker, PlayerType stronger) in s_byStrength.Zip(s_byStrength.Skip(1)))
        {
            PlayerTypeRules less = weaker.Rules;
            PlayerTypeRules more = stronger.Rules;
            Assert.True(more.ProcessCyclesMax >= less.ProcessCyclesMax);
            Assert.True(more.ValidTargetLimit >= less.ValidTargetLimit);
            Assert.True(more.IncomeFactor >= less.IncomeFactor);
            Assert.True(more.IncomeBonus >= less.IncomeBonus);
            Assert.True(more.ManaConversionFactor > less.ManaConversionFactor);
            Assert.True(more.DailyExperienceBonus > less.DailyExperienceBonus);
            Assert.True(more.StartBonus >= less.StartBonus);
            Assert.True(more.IsAdvanced || !less.IsAdvanced);
            Assert.True(more.SearchesMovePathToDefend || !less.SearchesMovePathToDefend);
        }
    }

    [Fact]
    public void ACampaignSettingMovesAComputerPlayerToOneOnTheRightSide()
    {
        foreach (PlayerType playerType in Enum.GetValues<PlayerType>())
        {
            int strength = Array.IndexOf(s_byStrength, value: playerType);
            PlayerTypeRules rules = playerType.Rules;
            Assert.Equal(expected: strength >= 0, actual: rules.IsComputerPlayer);
            Assert.True(rules.EasierType is not { } easier || (Array.IndexOf(s_byStrength, value: easier) is var easierStrength && easierStrength >= 0 && easierStrength < strength));
            Assert.True(rules.HarderType is not { } harder || (strength >= 0 && Array.IndexOf(s_byStrength, value: harder) > strength));
        }
    }

    [Fact]
    public void EachModuleOfTheInterfaceHasASlot()
    {
        FieldInfo field = typeof(UIContext).GetField("s_moduleTypes", bindingAttr: BindingFlags.Static | BindingFlags.NonPublic)!;
        ImmutableArray<Type> slots = (ImmutableArray<Type>)field.GetValue(null)!;
        // The debug window lives in the form of the confirmation dialog.
        IEnumerable<Type> modules = typeof(UIContext).GetProperties()
            .Select(static property => property.PropertyType)
            .Where(static type => type.IsAssignableTo(typeof(DataModule)) && type != typeof(DebugWindow));

        Assert.Equal(modules.Select(static type => type.Name).Order(StringComparer.Ordinal), slots.Select(static type => type.Name).Order(StringComparer.Ordinal));
    }
}
