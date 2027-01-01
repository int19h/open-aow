using System.Reflection;
using System.Runtime.CompilerServices;

using Aow.Engine;
using Aow.Game.AI;
using Aow.Game.Catalog;
using Aow.Game.Combat;
using Aow.Game.Events;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Terrain;
using Aow.Graphics;

using Rectangle = Aow.Game.Draw.Rectangle;

namespace Aow.Game.Tests;

/// <summary>Issue 329: a type that only carries data is a record, and nothing writes its members after construction.</summary>
public sealed class DataRecordTests
{
    [Theory]
    [InlineData(typeof(MappingTableRow))]
    [InlineData(typeof(NewHexSpriteMapSettings))]
    [InlineData(typeof(Rectangle))]
    [InlineData(typeof(GDConnection))]
    [InlineData(typeof(EngineDebugNotification.DebugInfo))]
    [InlineData(typeof(ShowMessageInfo))]
    [InlineData(typeof(AITargetInfo))]
    [InlineData(typeof(StormDamageInfo))]
    [InlineData(typeof(ManaCrystals.CrystalAIInfo))]
    [InlineData(typeof(SeatClock))]
    [InlineData(typeof(SeatReceipt))]
    public void ADataTypeComparesItsValuesAndHasNoSetter(Type type)
    {
        Assert.Contains(typeof(IEquatable<>).MakeGenericType(type), collection: type.GetInterfaces());
        string[] settable = [.. type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(static property => property.SetMethod is { } setter
                && !setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit)))
            .Select(static property => property.Name)];
        Assert.Empty(settable);
    }

    [Fact]
    public void TwoRecordsWithTheSameValuesAreEqual()
    {
        Assert.Equal(new MappingTableRow("name", OriginalIndex: 3, Library: null), new MappingTableRow("name", OriginalIndex: 3, Library: null));
        Assert.NotEqual(new MappingTableRow("name", OriginalIndex: 3, Library: null), new MappingTableRow("name", OriginalIndex: 3, Library: "library"));
        Assert.Equal(new Rectangle(1, 2, 3, 4), new Rectangle(new Rect(1, 2, 3, 4)));
        Assert.Equal(new NewHexSpriteMapSettings(), new NewHexSpriteMapSettings());
        Assert.Equal(new ShowMessageInfo { Text = "text", Color = Color.White }, new ShowMessageInfo { Text = "text", Color = Color.White });
    }

    // A search starts with no player, and a value from the parameterless constructor names the independents.
    [Fact]
    public void ATargetInfoKeepsItsTwoStartValues()
    {
        Assert.Null(default(AITargetInfo).Player);
        Assert.Equal(PlayerId.Independent, new AITargetInfo().Player);
        AITargetInfo changed = new AITargetInfo { Player = null } with { Mode = AITargetMode.Hunt };
        Assert.Null(changed.Player);
        Assert.Equal(AITargetMode.Hunt, changed.Mode);
    }
}
