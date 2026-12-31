using System.Reflection;
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Tests;

// Issue 330. Each fact holds an absence whose old number compared differently from null.
[Collection("Engine")]
[EngineState]
public sealed class ScreensNothingTests
{
    [Fact]
    public void AStoneWallHasNoFortifyPriceAndTheOrderRefuses()
    {
        City city = new(null, holder: EngineFixture.Engine) { WallType = 2 };
        Assert.Null(city.FortifyCost());
        Assert.False(new Fortify().CanExecute(city.Production).IsAllowed);
    }

    [Fact]
    public void ARaceTheCityAlreadyIsHasNoMigrationTime()
    {
        City city = new(null, holder: EngineFixture.Engine);
        Assert.Null(city.MigrationTime(city.Race));
    }

    [Fact]
    public void AHeroHasNoTrainingPrice()
    {
        Arena arena = new(null) { Holder = EngineFixture.Engine };
        Hero hero = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(arena.UnitTrainCost(hero));
    }

    [Fact]
    public void ATowerWithoutASpellHasNoPrice()
    {
        WizardsTower tower = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(tower.BuyCost());
    }

    [Fact]
    public void AMissingEnchantmentHasNoDispelMana()
    {
        StrategicMap map = new(null, holder: EngineFixture.Engine);
        using (EngineFixture.UseMap(map))
        {
            DisjunctionSpellCaster caster = new(null) { Holder = EngineFixture.Engine };
            Assert.Null(caster.GetMana());
        }

        map.Dispose();
    }

    [Fact]
    public void AnEmptyArmyHasNoTransporterAndTheFirstSlotStillCounts()
    {
        Army army = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(army.IndexOfTransporter(TroopSelection.All(army)));
        Carrier carrier = new(null) { Holder = EngineFixture.Engine };
        Assert.NotEqual(-1, army.AddChild(carrier));
        Assert.Equal(0, army.IndexOfTransporter(TroopSelection.All(army)));
    }

    [Fact]
    public void AStoredDayOfZeroIsSeenAndAStoredGapIsNot()
    {
        Player player = new(null) { Holder = EngineFixture.Engine, PlayerIndex = PlayerId.Player2 };
        player.FirstDaySeen.Add(0);
        player.FirstDaySeen.Add(player.FirstDaySeenDefault);
        Assert.Equal(0, player.GetFirstDaySeen(PlayerId.FromOriginal(0)));
        Assert.Null(player.GetFirstDaySeen(PlayerId.Player1));
        Assert.Equal(0, player.GetFirstDaySeen(player.PlayerIndex));
    }

    [Fact]
    public void ANegativeScenarioIdIsNoScenarioAndZeroStaysZero()
    {
        Campaign campaign = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(campaign.CurrentScenarioId);
        Assert.Null(campaign.NextScenarioId);
        campaign.CurrentScenarioId = -1;
        Assert.Null(campaign.CurrentScenarioId);
        campaign.CurrentScenarioId = 0;
        Assert.Equal(0, campaign.CurrentScenarioId);
        campaign.SelectNextScenario(-1);
        Assert.Null(campaign.NextScenarioId);
        campaign.SelectNextScenario(4);
        Assert.Equal(4, campaign.NextScenarioId);
    }

    [Fact]
    public void ANegativePathIsNoneAndPathZeroStays()
    {
        WorldMapCampaignScenario scenario = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(scenario.GetPath(0));
        scenario.SetPath(0, path: 0);
        Assert.Equal(0, scenario.GetPath(0));
        scenario.SetPath(1, path: null);
        Assert.Null(scenario.GetPath(1));
    }

    [Fact]
    public void AnyRaceIsNullAndRaceZeroStays()
    {
        RemotePlayer player = new(null) { Holder = EngineFixture.Engine };
        Assert.Equal(0, player.PreferredRace);
        player.PreferredRace = 255;
        Assert.Null(player.PreferredRace);
        player.PreferredRace = -1;
        Assert.Null(player.PreferredRace);
        player.PreferredRace = 3;
        Assert.Equal(3, player.PreferredRace);
    }

    [Fact]
    public void AnEntryWithoutSideIconsHasNone()
    {
        EventLog log = new(null, holder: EngineFixture.Engine);
        Assert.Null(log.MiddleIcon);
        Assert.Null(log.RightIcon);
    }

    [Fact]
    public void ASpriteThatIsNotMovingHasNoStep()
    {
        UnitHexSprite sprite = new(null) { Holder = EngineFixture.Engine };
        Assert.Null(sprite.MoveStep);
        Assert.False(sprite.Moving());
        Assert.Null(sprite.GetMoveStatus());
        Assert.Null(sprite.MoveNext());
        sprite.MoveStep = 0;
        Assert.True(sprite.Moving());
        sprite.SetMoveStatus(-1);
        Assert.Null(sprite.MoveStep);
        Assert.False(sprite.Moving());
    }

    [Fact]
    public void AnIdleArmyHoldsTheStepItsOwnMoveCountAllows()
    {
        ArmyHexSprite sprite = new(null) { Holder = EngineFixture.Engine };
        UnitGraphicsResource graphics = new(null) { Holder = EngineFixture.Engine, MoveAnimationSpeed = 2 };
        sprite.UnitGraphicsResource = graphics;
        MemberNames.Field(typeof(ArmyHexSprite), name: nameof(ArmyHexSprite.MoveSteps))!.SetValue(sprite, value: 2);
        Assert.Null(sprite.MoveStep);
        sprite.SetMoveStatus(50);
        Assert.Equal(2, sprite.MoveStep);
    }

    [Fact]
    public void ATitleButtonLightsOnHoverAndAReleaseOutsideClearsThePress()
    {
        UIContext ui = new(EngineFixture.Engine);
        ImageLibrary images = new(null);
        TitleScene title = ui.Add(new TitleScene(ui));
        images.SetImage(10, image: new LibraryImage(images) { Width = 80 });
        MemberNames.Field(typeof(TitleScene), name: nameof(TitleScene.TitleSceneImages))!.SetValue(title, value: images);
        MemberNames.Field(typeof(TitleScene), name: "_sceneRectangle")!.SetValue(title, value: new Rect(0, 0, 640, 480));
        SetButton(title, name: "_pressedButton", value: null);
        SetButton(title, name: "_hoverButton", value: null);

        title.WindowMouseMove(shift: default, x: 320, y: 420);
        Assert.Equal(TitleScene.TitleButton.Tutorial, title.HitTest());
        Assert.Null(Button(title, name: "_pressedButton"));
        Assert.Equal(TitleScene.TitleButton.Tutorial, Button(title, name: "_hoverButton")!);

        title.WindowMouseDown(MouseButton.Left, shift: default, x: 320, y: 420);
        Assert.Equal(TitleScene.TitleButton.Tutorial, Button(title, name: "_pressedButton")!);

        title.WindowMouseMove(shift: default, x: 10, y: 10);
        Assert.Null(title.HitTest());
        Assert.Null(Button(title, name: "_hoverButton"));
        Assert.Equal(TitleScene.TitleButton.Tutorial, Button(title, name: "_pressedButton")!);
        Assert.Equal(TitleScene.TitleButton.Scenario, Button(title, name: "_selectedButton")!);

        title.WindowMouseUp(MouseButton.Left, shift: default, x: 10, y: 10);
        Assert.Null(Button(title, name: "_pressedButton"));
        Assert.Equal(TitleScene.TitleButton.Scenario, Button(title, name: "_selectedButton")!);
    }

    [Fact]
    public void AWatcherBurstStartsClearAdvancesAndStopsOnTheLastFrame()
    {
        StrategicMap map = new(null, holder: EngineFixture.Engine);
        using (EngineFixture.UseMap(map))
        {
            MapContainer container = new(map) { Holder = EngineFixture.Engine, Map = map };
            map.MapContainer = container;
            EngineFixture.Engine.ActivateEngineObject(container);
            MapLevel level = new(container) { Holder = EngineFixture.Engine, HexLevel = 0 };
            level.CreateMapFieldList(3, height: 3);
            container.Width = 3;
            container.Height = 3;
            container.LevelCount = 1;
            EngineFixture.Engine.ActivateEngineObject(level);
            MemberNames.Field(typeof(GameMap), name: nameof(GameMap.FogEnabled))!.SetValue(map, value: false);
            map.ExplorationEnabled = false;

            SpellControl control = EngineFixture.Engine.GamePack.SpellControl;
            int previousCount = control.RegisteredSpells.Count;
            Watcher spell = new(null, holder: EngineFixture.Engine);
            Spell? previousSpell = control.RegisteredSpells.Count > SpellId.Watcher.Value ? control.RegisteredSpells[SpellId.Watcher.Value] : null;
            FieldInfo detail = MemberNames.Field(typeof(GameEngine), name: nameof(GameEngine.AnimationDetail))!;
            int previousDetail = (int)detail.GetValue(EngineFixture.Engine)!;
            detail.SetValue(EngineFixture.Engine, value: 0);
            try
            {
                while (control.RegisteredSpells.Count <= SpellId.Watcher.Value)
                {
                    control.RegisteredSpells.Add(null);
                }

                control.RegisteredSpells[SpellId.Watcher.Value] = spell;
                WatcherHexSprite sprite = new(level.GetField(1, 1)) { Holder = EngineFixture.Engine };
                FieldInfo frame = MemberNames.Field(typeof(WatcherHexSprite), name: "_animationFrame")!;
                Assert.Null(frame.GetValue(sprite));
                sprite.Show(0, 0, lockedSurface: default);
                Assert.Null(frame.GetValue(sprite));
                frame.SetValue(sprite, value: 0);
                sprite.Show(0, 0, lockedSurface: default);
                Assert.Equal(1, (int)frame.GetValue(sprite)!);
                frame.SetValue(sprite, value: 99);
                sprite.Show(0, 0, lockedSurface: default);
                Assert.Null(frame.GetValue(sprite));
            }
            finally
            {
                if (control.RegisteredSpells.Count > SpellId.Watcher.Value)
                {
                    control.RegisteredSpells[SpellId.Watcher.Value] = previousSpell;
                }

                while (control.RegisteredSpells.Count > previousCount)
                {
                    control.RegisteredSpells.RemoveAt(control.RegisteredSpells.Count - 1);
                }

                detail.SetValue(EngineFixture.Engine, value: previousDetail);
                spell.Dispose();
            }
        }

        map.Dispose();
    }

    [Fact]
    public void ASanctuaryFadeStartsClearAndNamesItsEnd()
    {
        MagicSanctuaryOverlayHexSprite overlay = new(null) { Holder = EngineFixture.Engine };
        FieldInfo fade = MemberNames.Field(typeof(MagicSanctuaryOverlayHexSprite), name: "_fadeEndFrame")!;
        Assert.Null(fade.GetValue(overlay));
        StrategicMap map = new(null, holder: EngineFixture.Engine);
        using (EngineFixture.UseMap(map))
        {
            overlay.FadeUp();
            Assert.Equal(map.Frame + 20, (int)fade.GetValue(overlay)!);
        }

        map.Dispose();
    }

    private static object? Button(TitleScene title, string name)
        => MemberNames.Field(typeof(TitleScene), name: name)!.GetValue(title);

    private static void SetButton(TitleScene title, string name, object? value)
        => MemberNames.Field(typeof(TitleScene), name: name)!.SetValue(title, value: value);

    private sealed class Carrier(CustomNode? owner) : Unit(owner)
    {
        public override bool IsTransporter() => true;
    }
}
