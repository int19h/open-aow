using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Hexes;
using Aow.Game.World.Terrain;

namespace Aow.Game.Tests;

// The fold-2 queries. Each fact that can build its receiver holds a hit, a miss and an empty list.
[Collection("Engine")]
[EngineState]
public sealed class QueryFold2Tests
{
    [Fact]
    public void ItemStringJoinsTheUsedItemsInInvariantText()
    {
        FrameTableList empty = new();
        FrameTableList used = new();
        try
        {
            Assert.Equal("", empty.GetItemString());
            Assert.Equal(0, used.Add(5));
            Assert.True(used.List.Length > used.Count);
            Assert.Equal("5", used.GetItemString());
            _ = used.Add(-2);
            Assert.Equal("5,-2", used.GetItemString());
            Assert.DoesNotContain("9", used.GetItemString(), comparisonType: StringComparison.Ordinal);
        }
        finally
        {
            empty.Dispose();
            used.Dispose();
        }
    }

    [Fact]
    public void SystemCountIsTheNumberOfDifferentIds()
    {
        RemotePlayerCommunicationControl remote = new(EngineFixture.Engine, sendData: (_, _) => false);
        try
        {
            remote.Setup(count: 0, localSystemId: 1);
            Assert.Equal(0, remote.GetSystemCount());

            remote.Setup(count: 4, localSystemId: 1);
            remote.SetSystemId(0, systemId: 7);
            remote.SetSystemId(1, systemId: 7);
            remote.SetSystemId(2, systemId: 3);
            remote.SetSystemId(3, systemId: 9);
            Assert.Equal(3, remote.GetSystemCount());
        }
        finally
        {
            remote.Release();
        }
    }

    [Fact]
    public void IncomingDecisionKeyListsTheAddressAndThenEachGame()
    {
        string previous = EngineFixture.Engine.Registry.GetLocalEmailAddress();
        EmailGameControl control = new(null) { Holder = EngineFixture.Engine };
        try
        {
            EngineFixture.Engine.Registry.SetLocalEmailAddress("ada@example.test");
            Assert.Equal("16:ada@example.test", control.IncomingDecisionKey());

            EmailGame kept = control.CreateEmailGame(name: "kept", emailAddress: "kept@example.test");
            string key = control.IncomingDecisionKey();
            Assert.StartsWith("16:ada@example.test\n", key, comparisonType: StringComparison.Ordinal);
            Assert.Contains(GameLine(kept), key, comparisonType: StringComparison.Ordinal);
            Assert.DoesNotContain("absent", key, comparisonType: StringComparison.Ordinal);

            EmailGame second = control.CreateEmailGame(name: "second", emailAddress: "second@example.test");
            Assert.Equal(
                "16:ada@example.test\n" + GameLine(kept) + "\n" + GameLine(second),
                control.IncomingDecisionKey());
        }
        finally
        {
            EngineFixture.Engine.Registry.SetLocalEmailAddress(previous);
            control.Dispose();
        }
    }

    [Fact]
    public void HolyAndUnholyDamageKeepTheLastMatchingTroop()
    {
        HolyGround holy = new(null) { Holder = EngineFixture.Engine };
        UnholyGround unholy = new(null) { Holder = EngineFixture.Engine };
        Army empty = new(null) { Holder = EngineFixture.Engine };
        Assert.False(holy.CanDoDamage(empty.Units));
        Assert.False(unholy.CanDoDamage(empty.Units));

        Army missed = ArmyOf(
            new AlignedTroop(null, alignment: Alignment.Neutral, flying: false, immunity: DamageTypes.None),
            new AlignedTroop(null, alignment: Alignment.Unaligned, flying: false, immunity: DamageTypes.None),
            new AlignedTroop(null, alignment: Alignment.Evil, flying: true, immunity: DamageTypes.None),
            new AlignedTroop(null, alignment: Alignment.Evil, flying: false, immunity: DamageTypes.Holy));
        Assert.False(holy.CanDoDamage(missed.Units));
        Assert.False(unholy.CanDoDamage(missed.Units));

        Army holyHit = ArmyOf(
            new AlignedTroop(null, alignment: Alignment.Evil, flying: false, immunity: DamageTypes.None),
            new AlignedTroop(null, alignment: Alignment.Neutral, flying: false, immunity: DamageTypes.None));
        Assert.True(holy.CanDoDamage(holyHit.Units));
        Assert.False(unholy.CanDoDamage(holyHit.Units));

        Army unholyHit = ArmyOf(
            new AlignedTroop(null, alignment: Alignment.Neutral, flying: false, immunity: DamageTypes.None),
            new AlignedTroop(null, alignment: Alignment.Good, flying: false, immunity: DamageTypes.None));
        Assert.False(holy.CanDoDamage(unholyHit.Units));
        Assert.True(unholy.CanDoDamage(unholyHit.Units));
    }

    [Fact]
    public void CompatibleResourceKeepsAMatchingOverlayFromTheLastHex()
    {
        MapObjectResourceList list = new(null);
        TerrainMapObjectResource own = Resource(terrainType: 3);
        own.AttachToEngineAfterChildren(EngineFixture.Engine);
        _ = list.AddChild(own);
        ListedTerrain terrain = new(list);
        terrain.SetResource(own);
        Assert.Null(terrain.FindCompatibleResource(terrainType: 3, overlayType: 1, decorationType: -1));

        TerrainMapObjectResource empty = Resource(terrainType: 3);
        empty.AttachToEngineAfterChildren(EngineFixture.Engine);
        _ = list.AddChild(empty);
        Assert.Same(empty, terrain.FindCompatibleResource(terrainType: 3, overlayType: 1, decorationType: -1));

        TerrainMapObjectResource mismatched = Resource(terrainType: 3);
        mismatched.TerrainList.SetOverlay(0, overlayNumber: 4);
        mismatched.AttachToEngineAfterChildren(EngineFixture.Engine);
        _ = list.AddChild(mismatched);
        _ = list.RemoveChild(empty);
        Assert.Null(terrain.FindCompatibleResource(terrainType: 3, overlayType: 1, decorationType: -1));

        TerrainMapObjectResource laterHexRejects = Resource(terrainType: 3);
        laterHexRejects.TerrainList.SetOverlay(0, overlayNumber: 1);
        laterHexRejects.TerrainList.SetOverlay(1, overlayNumber: 4);
        laterHexRejects.AttachToEngineAfterChildren(EngineFixture.Engine);
        _ = list.AddChild(laterHexRejects);
        _ = list.RemoveChild(mismatched);
        Assert.Null(terrain.FindCompatibleResource(terrainType: 3, overlayType: 1, decorationType: -1));

        TerrainMapObjectResource noneThenMatch = Resource(terrainType: 3);
        noneThenMatch.TerrainList.SetOverlay(0, overlayNumber: 1);
        noneThenMatch.TerrainList.SetOverlay(1, overlayNumber: -2);
        noneThenMatch.AttachToEngineAfterChildren(EngineFixture.Engine);
        _ = list.AddChild(noneThenMatch);
        _ = list.RemoveChild(laterHexRejects);
        Assert.Same(noneThenMatch, terrain.FindCompatibleResource(terrainType: 3, overlayType: 1, decorationType: -1));
    }

    [Fact]
    public void ArmyFaceDrawsTheFirstSelectedUnit()
    {
        using UIContext ui = new(EngineFixture.Engine);
        using Component owner = new();
        ArmyInfoDialog dialog = new(ui);
        DialogControls.Fill(dialog, owner);
        ArmyInfoEventLog log = new(null, holder: EngineFixture.Engine);
        ArmyInfoDialog.ShowArmyInfo(dialog, eventValue: log, done: null);
        dialog.FaceFramePreDraw(default);

        FaceTroop first = new(null) { Holder = EngineFixture.Engine };
        FaceTroop second = new(null) { Holder = EngineFixture.Engine };
        Assert.True(log.ArmyView.AddUnit(first));
        Assert.True(log.ArmyView.AddUnit(second));
        log.Selection = 0;
        dialog.FaceFramePreDraw(default);
        Assert.Equal(0, first.FaceReads);
        Assert.Equal(0, second.FaceReads);

        log.Selection = 2;
        dialog.FaceFramePreDraw(default);
        Assert.Equal(0, first.FaceReads);
        Assert.Equal(1, second.FaceReads);
        _ = log.Release();
    }

    [Fact]
    public void HeroFaceDrawsTheFirstSelectedUnitWhenTheHeroHasNoFace()
    {
        using UIContext ui = new(EngineFixture.Engine);
        using Component owner = new();
        HeroInfoDialog dialog = new(ui);
        DialogControls.Fill(dialog, owner);
        ArmyInfoEventLog log = new(null, holder: EngineFixture.Engine);
        HeroInfoDialog.ShowHeroInfo(dialog, eventValue: log, done: null);
        _ = Assert.Throws<NullReferenceException>(() => dialog.FaceFramePreDraw(default));

        FaceTroop troop = new(null) { Holder = EngineFixture.Engine };
        FaceHero hero = new(null)
        {
            Holder = EngineFixture.Engine,
            HeroResource = new HeroResource(null) { Holder = EngineFixture.Engine },
        };
        Assert.True(log.ArmyView.AddUnit(troop));
        Assert.True(log.ArmyView.AddUnit(hero));
        log.Selection = 2;
        dialog.FaceFramePreDraw(default);
        Assert.Equal(0, troop.FaceReads);
        Assert.Equal(2, hero.FaceReads);

        log.Selection = 3;
        dialog.FaceFramePreDraw(default);
        Assert.Equal(1, troop.FaceReads);
        Assert.Equal(3, hero.FaceReads);
        _ = log.Release();
    }

    private static string GameLine(EmailGame game)
        => string.Join(
            separator: "|",
            values:
            [
                game.UniqueLocalId.ToString(CultureInfo.InvariantCulture),
                game.UniqueId.ToString(CultureInfo.InvariantCulture),
                game.LastDay.ToString(CultureInfo.InvariantCulture),
                game.SecurityId.ToString(CultureInfo.InvariantCulture),
                $"{game.Name.Length}:{game.Name}",
                $"{game.EmailAddress.Length}:{game.EmailAddress}",
            ]);

    private static Army ArmyOf(params AlignedTroop[] troops)
    {
        Army army = new(null) { Holder = EngineFixture.Engine };
        foreach (AlignedTroop troop in troops)
        {
            troop.Holder = EngineFixture.Engine;
            Assert.True(army.AddUnit(troop));
        }

        return army;
    }

    private static TerrainMapObjectResource Resource(int terrainType)
        => new(null) { Holder = EngineFixture.Engine, TerrainType = terrainType, DecorationType = -1 };

    private sealed class ListedTerrain(MapObjectResourceList resources) : TerrainMapObject(null)
    {
        public override MapObjectResourceList GetResourceList(GameEngine engine) => resources;
    }

    private sealed class AlignedTroop(CustomNode? owner, Alignment alignment, bool flying, DamageTypes immunity) : Troop(owner)
    {
        public override Alignment GetAlignment() => alignment;
        public override bool GetAbilityEnabled(AbilityId abilityId) => flying && abilityId == AbilityId.Flying;
        public override DamageTypes GetImmunityTypes() => immunity;
    }

    private sealed class FaceTroop(CustomNode? owner) : Troop(owner)
    {
        public int FaceReads { get; private set; }

        public override LibraryImage? GetFace()
        {
            FaceReads += 1;
            return null;
        }

        public override bool GetAbilityEnabled(AbilityId abilityId) => false;
    }

    private sealed class FaceHero(CustomNode? owner) : Hero(owner)
    {
        public int FaceReads { get; private set; }

        public override LibraryImage? GetFace()
        {
            FaceReads += 1;
            return null;
        }

        public override bool GetAbilityEnabled(AbilityId abilityId) => false;
    }
}
