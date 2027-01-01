using Aow.Game.Audio;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 536. The game decided these cases by a translated word. Each test gives every text the same translation, so a
/// comparison of words finds everything equal and only one by kind gives the right answer.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class ComparisonByKindTests
{
    internal const string SameWord = "same";

    [Theory]
    [InlineData(false, "Leader of the unit")]
    [InlineData(true, SameWord)]
    public void LeadershipOfAnItemHasTheNameOfTheItem(bool isFromItem, string expected)
    {
        using SameTranslation same = new();
        using IDisposable previous = EngineFixture.UseMap(EngineFixture.Engine.StrategicMapOrNull);
        using StrategicMap map = new(null, holder: EngineFixture.Engine);
        EngineFixture.SetMap(map);
        AbilityControl control = EngineFixture.Engine.GamePackOrNull!.AbilityControl;
        LeadershipAbility? added = null;
        if (control[AbilityId.Leadership] is null)
        {
            added = new(null, holder: EngineFixture.Engine);
            control.RegisterAbility(added);
        }

        try
        {
            using Item item = new(null) { Holder = EngineFixture.Engine, OwnerName = SameWord };
            using UnitResource resource = new(null) { Holder = EngineFixture.Engine };
            Assert.True(resource.Abilities[(int)Unit.Rank.None].ExpandAbility(AbilityId.Leadership));
            using UnitResource plain = new(null) { Holder = EngineFixture.Engine };
            NamedUnit leader = new(item: isFromItem ? item : null) { Holder = EngineFixture.Engine, UnitId = 1, UnitResource = resource };
            NamedUnit follower = new(item: null) { Holder = EngineFixture.Engine, UnitId = 2, UnitResource = plain };
            using Army army = new(null) { Holder = EngineFixture.Engine, Player = map.Players[PlayerId.Player1].PlayerIndex };
            _ = army.AddChild(leader);
            _ = army.AddChild(follower);
            Assert.True(leader.ExpandAbility(AbilityId.Leadership));
            army.UpdateFormation();
            Assert.Equal(expected, control.GetAbility<LeadershipAbility>(AbilityId.Leadership).GetSourceName(follower));
        }
        finally
        {
            if (added is not null)
            {
                control.UnregisterAbility(added);
            }
        }
    }

    [Fact]
    public void APlaceWithoutAnOrderTellsWhetherItProduces()
    {
        using SameTranslation same = new();
        using Shipyard shipyard = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        using AirNode node = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        using AirNode free = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Independent };
        Assert.False(shipyard.HasCurrentActivity);
        Assert.True(node.HasCurrentActivity);
        Assert.False(free.HasCurrentActivity);
    }

    [Fact]
    public void ASongWhoseTitleIsTheWordForAMissingFilePlays()
    {
        string previous = AudioHost.BaseSoundEnginePath;
        DirectoryInfo folder = Directory.CreateDirectory(Path.Combine(EngineFixture.Root, "comparison-by-kind"));
        try
        {
            File.WriteAllText(Path.Combine(folder.FullName, $"{SameWord}.txt"), contents: "");
            AudioHost.BaseSoundEnginePath = folder.FullName + Path.DirectorySeparatorChar;
            using SameTranslation same = new();
            using StartupSongList songs = new(null) { Holder = EngineFixture.Engine };
            songs.Songs.BeginUpdate();
            _ = songs.Songs.Add($"{SameWord}.txt");
            _ = songs.Songs.Add("missing.it");
            songs.Songs.EndUpdate();
            Assert.Equal(SameWord, songs.SongNames[0]);
            Assert.Equal(SameWord, songs.SongNames[1]);
            Assert.Equal([$"{SameWord}.txt"], songs.PlayableSongs);
            songs.Songs.Clear();
            Assert.Empty(songs.PlayableSongs);
        }
        finally
        {
            AudioHost.BaseSoundEnginePath = previous;
            folder.Delete(true);
        }
    }

    private sealed class NamedUnit(Item? item) : Unit(null)
    {
        public override string GetName() => "Leader of the unit";

        // Morale needs the races of a map.
        public override int GetUnitMoraleValue(PlayerId? player, int independentRelation) => 0;

        public override AbilityOwner? GetAbilityOwner(AbilityId abilityId) => item ?? base.GetAbilityOwner(abilityId);
    }
}

/// <summary>The same for the windows of the installed game.</summary>
public sealed class ComparisonByKindWindowTests
{
    [InstalledFact]
    public void TheListOfPlayersChoosesByKind()
    {
        try
        {
            WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
            {
                using SameTranslation same = new();
                SmallWindowTests.OpenFiles(form);
                FileDialogWindow files = form.UI.FileDialogWindow;
                SmallWindowTests.Click(form, files.FileList.AbsoluteLeft + 20, files.FileList.AbsoluteTop + (files.FileList.ItemHeight * 3 / 2));
                SmallWindowTests.Tap(form, control: files.OpenButton);
                ScenarioSetup setup = form.UI.ScenarioSetup;
                SetupControl control = setup.SetupControl;
                int slot = Enumerable.Range(0, count: 12).First(race => Box(setup, race).Visible);
                int index = control.Settings.IndexOfRace((byte)slot);
                PlayerType[] kinds = [PlayerType.Human, PlayerType.Cpu1, PlayerType.Cpu2, PlayerType.Cpu3, PlayerType.Cpu4, PlayerType.Cpu5, PlayerType.Independent];
                for (int i = 0; i < kinds.Length; i++)
                {
                    ComboBox box = Box(setup, race: slot);
                    Assert.Equal(ComparisonByKindTests.SameWord, box.Items[i]);
                    box.Selected = i;
                    setup.SidePlayerComboBoxChange(box, slot);
                    Assert.Equal(kinds[i], control.Settings[index].Behavior.PlayerType);
                    ScenarioSetup.UpdateScenarioSetup(setup);
                    Assert.Equal(i, Box(setup, race: slot).Selected);
                }
            });
        }
        finally
        {
            LocalizationRuntime.Substitute = null;
        }
    }

    [InstalledFact]
    public void TheProductionWindowTellsWhetherThePlaceProduces()
    {
        try
        {
            WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
            {
                LanguageRunTests.StartFirstScenario(form);
                StrategicMap map = form.UI.Engine.StrategicMap;
                ProductionPlace[] places = [.. SmallPlaceScreenTests.Structures<ProductionPlace>(map).Where(static place => place.ProductionControl.Queue.Count == 0).DistinctBy(static place => place.GetType())];
                using SameTranslation same = new();
                foreach (ProductionPlace place in places)
                {
                    place.Player = map.SeatedPlayer!.Value;
                    form.UI.ProductionScreen.ShowPlace(place);
                    Assert.Equal(place.HasCurrentActivity, actual: form.UI.ProductionScreen.ActiveActionTurnsLabel.Visible);
                }

                Assert.Contains(places, static place => place.HasCurrentActivity);
            });
        }
        finally
        {
            LocalizationRuntime.Substitute = null;
        }
    }

    private static ComboBox Box(ScenarioSetup setup, int race)
        => (ComboBox)typeof(ScenarioSetup).GetProperty($"Side{race + 1}PlayerComboBox")!.GetValue(setup)!;
}

file sealed class SameTranslation : IDisposable
{
    public SameTranslation() => LocalizationRuntime.Substitute = static _ => ComparisonByKindTests.SameWord;

    public void Dispose() => LocalizationRuntime.Substitute = null;
}
