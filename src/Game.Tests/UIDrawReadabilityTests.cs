using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

// The lines this round moved. Each fact runs one that no earlier test reaches.
[Collection("Engine")]
[EngineState]
public sealed class UIDrawReadabilityTests
{
    private sealed class ModuleHost(UIContext ui) : UIModule(ui)
    {
    }

    [Fact]
    public void ExternalFloaterReachesTheMapTargetHandler()
    {
        GameEngine engine = EngineFixture.Engine;
        StrategicMap map = new(null, holder: engine);
        IDisposable restore = EngineFixture.UseMap(map);
        using UIContext ui = new(engine);
        using ModuleHost host = new(ui);
        MapControl control = new(host);
        try
        {
            int calls = 0;
            control.TargetSelectionChanged += (_, _) => calls += 1;
            Raise(control, map, mode: TargetSelectionModes.ExternalFloater);
            Assert.Equal(1, calls);
            Raise(control, map, mode: TargetSelectionModes.ValidateDistance);
            Assert.Equal(1, calls);
            Raise(control, map, mode: TargetSelectionModes.ExternalFloater | TargetSelectionModes.ValidateDistance);
            Assert.Equal(2, calls);
            Raise(control, map, mode: TargetSelectionModes.None);
            Assert.Equal(2, calls);
        }
        finally
        {
            control.Dispose();
            restore.Dispose();
            map.Dispose();
        }
    }

    [Fact]
    public void FocusedTextFieldWalksChildrenFromTheTop()
    {
        WindowManager manager = new(null);
        Window window = new(null);
        Edit edit = new(null);
        Place(window, owner: manager, left: 0, top: 0, width: 80, height: 40);
        Place(edit, owner: window, left: 4, top: 4, width: 40, height: 16);
        window.SetVisibleWithoutUpdate(true);
        edit.SetVisibleWithoutUpdate(true);
        edit.Valid = true;
        edit.Redraw = true;

        Assert.Same(edit, manager.FocusedTextField());

        edit.Redraw = false;
        Assert.Null(manager.FocusedTextField());
    }

    [Fact]
    public void PaletteManagerWritesEachPalette()
    {
        using PaletteManager manager = new();
        LibraryImagePalette palette = new();
        manager.Palettes.Add(palette);
        MemoryStream stream = new();
        manager.SaveToStream(stream);
        stream.Position = 0;
        using PaletteManager loaded = new();
        loaded.LoadFromStream(stream);
        LibraryImagePalette loadedPalette = Assert.Single(loaded.Palettes);
        Assert.True(palette.Palette.Pixels.SequenceEqual(loadedPalette.Palette.Pixels));
    }

    [Fact]
    public void FastMovementKeepsTheReducedStepCount()
    {
        GameEngine engine = EngineFixture.Engine;
        GameSettings.MovementSpeed previous = engine.Registry.GetMovementSpeed();
        try
        {
            using UnitGraphicsResource graphics = new(null) { Holder = engine, MoveAnimationSpeed = 0 };
            TacticalBattleUnitHexSprite sprite = new(null) { Holder = engine, UnitGraphicsResource = graphics };
            try
            {
                engine.Registry.SetMovementSpeed(GameSettings.MovementSpeed.Fast);
                Assert.Equal(8, sprite.GetMoveSteps());
                engine.Registry.SetMovementSpeed(GameSettings.MovementSpeed.Turbo);
                Assert.Equal(2, sprite.GetMoveSteps());
                engine.Registry.SetMovementSpeed(GameSettings.MovementSpeed.Normal);
                Assert.Equal(12, sprite.GetMoveSteps());
            }
            finally
            {
                // Deactivate reads Abilities, and Activate is what creates that list.
                (MemberNames.Field(sprite.GetType(), name: "Abilities") ?? throw new MissingFieldException("Abilities"))
                    .SetValue(obj: sprite, value: new List<CombatAbilityRef>());
                sprite.Dispose();
            }
        }
        finally
        {
            engine.Registry.SetMovementSpeed(previous);
        }
    }

    [Fact]
    public void ADrawnMemoAssignsTheBackSurface()
    {
        Window window = new(null);
        HtmlMemo memo = new(null)
        {
            Font = new ImageLibraryFont(null),
        };
        memo.SetOwner(window);
        memo.SetWinWidthWithoutInvalidate(100);
        memo.SetWinHeightWithoutInvalidate(30);
        memo.SetVisibleWithoutUpdate(true);
        _ = memo.Items.Add("hello");
        memo.SetSize();
        // SetOwner clears Valid. Draw reads the back surface only while the memo is valid.
        memo.Valid = true;
        // Plain text leaves the change list empty, and Draw reads the first change.
        memo.Changes.Add(new HtmlMemo.ChangeInfo());
        using DataSurface canvas = new(width: 64, height: 32, pixelFormatId: PixelFormat.Rgb565, palette: null);
        LockedSurface locked = canvas.Lock().SurfaceOrDefault;
        try
        {
            memo.Draw(locked);
            Assert.NotNull(memo.BackSurface);
        }
        finally
        {
            _ = canvas.Unlock();
            memo.Dispose();
            window.Dispose();
        }
    }

    private static void Raise(MapControl control, StrategicMap map, TargetSelectionModes mode)
    {
        map.TargetSelection.TargetMode = mode;
        control.TargetSelection_Changed(sender: map.TargetSelection, e: new TargetSelectionChangedEventArgs { Change = TargetSelectionChange.Selected });
    }

    private static void Place(UIComponent component, UIComponent owner, int left, int top, int width, int height)
    {
        component.SetWinLeftWithoutInvalidate(left);
        component.SetWinTopWithoutInvalidate(top);
        component.SetWinWidthWithoutInvalidate(width);
        component.SetWinHeightWithoutInvalidate(height);
        component.SetOwner(owner);
    }
}
