using System.Collections.Immutable;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 824. An image of another size keeps the middle of the map in the middle and the selected army in the picture. The
/// way back ends at the same pixel.
/// </summary>
public sealed class SizeChange824Tests : SizeChangeTestBase
{
    private const int StepsOfACorner = 120;

    [InstalledFact]
    public void TheMiddleOfTheMapStaysInTheMiddleFromEachSizeToTheNext() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        // Nothing is selected.
        form.UI.Engine.StrategicMap.Selection.UnselectLocation();
        int freeMoves = 0;
        foreach (((int, int) start, (int, int) end) in SizePairs)
        {
            foreach ((int percentX, int percentY) in s_viewPlaces)
            {
                Turn(form, displayHost, size: start);
                Look(form, percentX, percentY);
                SceneView before = SceneView.Of(form);
                Turn(form, displayHost, size: end);
                SceneView after = SceneView.Of(form);
                after.AssertMiddle(before.MiddleX, before.MiddleY);
                freeMoves += after.IsAtEdge ? 0 : 1;
                Turn(form, displayHost, size: start);
                Assert.Equal(before, SceneView.Of(form));
            }
        }

        // The edge of the map explains only some of the places.
        Assert.True(freeMoves > SizePairs.Length, userMessage: $"{freeMoves}");
    });

    [InstalledFact]
    public void TheSelectedArmyStaysInThePicture() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        ArmyHexSprite army = SeatedArmy(form);
        int keptCount = 0;
        foreach (((int, int) start, (int, int) end) in SizePairs)
        {
            foreach ((int percentX, int percentY) in s_viewPlaces)
            {
                Turn(form, displayHost, size: start);
                SelectArmy(form, army);
                keptCount += CheckSelection(form, displayHost, sprite: army, percentX: percentX, percentY: percentY, start: start, end: end);
            }
        }

        Assert.True(keptCount > SizePairs.Length, userMessage: $"{keptCount}");
    });

    // The turn brings an army into the picture that was outside. The way back loses it again, except when the player has selected it.
    [InstalledFact]
    public void AnArmyThatIsSelectedBetweenTwoChangesStaysInThePicture() => BootWorld(744, 1_133, body: static (form, displayHost) =>
    {
        ArmyHexSprite army = SeatedArmy(form);
        form.UI.Engine.StrategicMap.Selection.UnselectLocation();
        PutInView(form, sprite: army, percentX: 110, percentY: 50);
        SceneView upright = SceneView.Of(form);
        Assert.False(IsInView(form, sprite: army));
        Turn(form, displayHost, size: (1_133, 744));
        Assert.True(IsInView(form, sprite: army));
        Turn(form, displayHost, size: (744, 1_133));
        Assert.Equal(upright, SceneView.Of(form));

        Turn(form, displayHost, size: (1_133, 744));
        SceneView landscape = SceneView.Of(form);
        SelectArmy(form, army);
        Assert.Equal(landscape, SceneView.Of(form));
        Turn(form, displayHost, size: (744, 1_133));
        Assert.True(IsInView(form, sprite: army));
    });

    [InstalledFact]
    public void TheSelectedUnitOfABattleStaysInThePicture() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        StartBattle(form);
        CombatMap combatMap = form.UI.Engine.StrategicMap.CombatMap!;
        for (int i = 0; i < 30; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        TacticalBattleUnitHexSprite unit = FirstUnit(combatMap);
        int keptCount = 0;
        foreach (((int, int) start, (int, int) end) in SizePairs)
        {
            foreach ((int percentX, int percentY) in s_viewPlaces)
            {
                Turn(form, displayHost, size: start);
                SelectUnit(combatMap, unit);
                keptCount += CheckSelection(form, displayHost, sprite: unit, percentX: percentX, percentY: percentY, start: start, end: end);
            }
        }

        Assert.True(keptCount > SizePairs.Length, userMessage: $"{keptCount}");

        // Without a selected unit the middle of the battlefield stays where it is.
        combatMap.Selection.UnselectLocation();
        foreach (((int, int) start, (int, int) end) in SizePairs)
        {
            Turn(form, displayHost, size: start);
            Look(form, 50, 50);
            SceneView before = SceneView.Of(form);
            Turn(form, displayHost, size: end);
            SceneView.Of(form).AssertMiddle(before.MiddleX, before.MiddleY);
            Turn(form, displayHost, size: start);
            Assert.Equal(before, SceneView.Of(form));
        }
    });

    // Every pixel of the way is an image of its own, and no one rounds the place of the one before.
    [InstalledFact]
    public void APulledCornerDoesNotMoveTheMap() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        form.UI.Engine.StrategicMap.Selection.UnselectLocation();
        Look(form, 50, 50);
        SceneView first = SceneView.Of(form);
        for (int i = 1; i <= 2 * StepsOfACorner; i++)
        {
            int change = i <= StepsOfACorner ? i : (2 * StepsOfACorner) - i;
            Turn(form, displayHost, size: (1_366 - change, 1_024 - (change * 2 / 3)));
            SceneView.Of(form).AssertMiddle(first.MiddleX, first.MiddleY);
        }

        Assert.Equal(first, SceneView.Of(form));
    });

    public static TheoryData<int> Seeds => [824, 1, 2, 3, 5, 8, 13, 21];

    /// <summary>A row of random sizes that comes back to the first one.</summary>
    [InstalledManifestTheory]
    [MemberData(nameof(Seeds))]
    public void ARowOfSizesEndsWhereItBegan(int seed) => BootWorld(1_366, 1_024, body: (form, displayHost) =>
    {
        // The seed makes the same row on every machine.
#pragma warning disable CA5394
        Random random = new(seed);
        ArmyHexSprite army = SeatedArmy(form);
        for (int round = 0; round < 6; round++)
        {
            (int, int) start = (random.Next(640, 1_921), random.Next(372, 1_134));
            Turn(form, displayHost, size: start);
            bool isSelected = round % 2 == 0;
            if (isSelected)
            {
                SelectArmy(form, army);
                PutInView(form, sprite: army, percentX: random.Next(5, 96), percentY: random.Next(5, 96));
            }
            else
            {
                form.UI.Engine.StrategicMap.Selection.UnselectLocation();
                Look(form, random.Next(0, 101), random.Next(0, 101));
            }

            SceneView first = SceneView.Of(form);
            bool wasInView = isSelected && IsInView(form, sprite: army);
            for (int i = 0; i < 12; i++)
            {
                Turn(form, displayHost, size: (random.Next(640, 1_921), random.Next(372, 1_134)));
                if (wasInView)
                {
                    Assert.True(IsInView(form, sprite: army), userMessage: $"round {round}, size {i}");
                }
                else
                {
                    SceneView.Of(form).AssertMiddle(first.MiddleX, first.MiddleY);
                }
            }

            Turn(form, displayHost, size: start);
            Assert.Equal(first, SceneView.Of(form));
        }
#pragma warning restore CA5394
    });

    // A tablet turns by another way than a pulled window: its output changes, and the game chooses the scale for it.
    [InstalledFact]
    public void TheTurnOfATabletAndAScaleStepKeepTheMap()
        => TitleSceneSizeTests.Boot(
            fullscreen: true,
            2_266,
            1_488,
            outputSize: (2_266, 1_488),
            storedScale: 2,
            loadSave: true,
            minimumImage: (Host.VideoScale.MobileMinimumWidth, Host.VideoScale.MobileMinimumHeight),
            capability: Host.FullscreenCapability.ReadOnly,
            body: static (form, displayHost) =>
            {
                VideoSettingsTests.SystemWindowDouble systemWindow = new() { FillsScreen = true, ScreenPixels = (2_266, 1_488) };
                displayHost.SystemWindow = systemWindow;
                EnterWorld(form);
                form.UI.VideoDialog.SetPlayScene();
                TitleSceneSizeTests.Step(form);
                form.UI.Engine.StrategicMap.Selection.UnselectLocation();
                Look(form, 50, 50);
                SceneView before = SceneView.Of(form);
                Output(1_488, 2_266);
                SceneView upright = SceneView.Of(form);
                Assert.True(upright.Height > upright.Width);
                upright.AssertMiddle(before.MiddleX, before.MiddleY);
                Output(2_266, 1_488);
                Assert.Equal(before, SceneView.Of(form));

                void Output(int width, int height)
                {
                    systemWindow.ScreenPixels = (width, height);
                    displayHost.OutputSize = (width, height);
                    form.DesktopChanged();
                    TitleSceneSizeTests.Step(form);
                    TitleSceneSizeTests.Step(form);
                }
            });

    private static readonly ImmutableArray<(int PercentX, int PercentY)> s_viewPlaces = [(50, 50), (10, 85), (95, 40)];

    // One when the army had to move the picture away from its middle.
    private static int CheckSelection(MainForm form, HeadlessDisplayHost displayHost, HexSprite sprite, int percentX, int percentY, (int, int) start, (int, int) end)
    {
        PutInView(form, sprite: sprite, percentX: percentX, percentY: percentY);
        Assert.True(IsInView(form, sprite: sprite));
        Assert.Same(sprite, form.UI.MapWindow.MapViewer.HexSpriteMap!.SelectedSprite);
        SceneView before = SceneView.Of(form);
        Turn(form, displayHost, size: end);
        Assert.True(IsInView(form, sprite: sprite), userMessage: $"{start} to {end}: {before}");
        SceneView after = SceneView.Of(form);
        Turn(form, displayHost, size: start);
        Assert.Equal(before, SceneView.Of(form));
        return Math.Abs(after.MiddleX - before.MiddleX) > 2 || Math.Abs(after.MiddleY - before.MiddleY) > 2 ? 1 : 0;
    }
}
