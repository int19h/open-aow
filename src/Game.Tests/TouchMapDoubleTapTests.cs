using Aow.Engine.Nodes;
using Aow.Game.Draw.Images;
using Aow.Game.Host;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

// Issue 721, review finding 1. The map double click reads the hex the mouse already holds.
[Collection("Engine")]
[EngineState]
public sealed class TouchMapDoubleTapTests
{
    // The same window as the gesture tests, so three times Slop still reaches a neighbor hex.
    private static readonly DisplayViewport s_viewport = DisplayViewport.Fit(1212, imageHeight: 480, windowWidth: 2424, windowHeight: 1080);

    [Fact]
    public void ASecondTapOnTheNeighborHexDoubleClicksTheFirstHex()
    {
        const int firstImageX = 88;
        const int firstImageY = 80;
        const int secondImageX = 116;
        const int secondImageY = 96;
        float firstX = Output(s_viewport.Left, image: firstImageX);
        float firstY = Output(s_viewport.Top, image: firstImageY);
        float secondX = Output(s_viewport.Left, image: secondImageX);
        float secondY = Output(s_viewport.Top, image: secondImageY);
        Assert.Equal((firstImageX, firstImageY, true), s_viewport.Map(firstX, firstY));
        Assert.Equal((secondImageX, secondImageY, true), s_viewport.Map(secondX, secondY));
        HexGeometry.PixelToHex(firstImageX, vertical: firstImageY, out int firstHexX, out int firstHexY);
        HexGeometry.PixelToHex(secondImageX, vertical: secondImageY, out int secondHexX, out int secondHexY);
        Assert.Equal(1, HexGeometry.DeltaHexToRadius(firstHexX, firstHexY, secondHexX, secondHexY));
        float traveledX = secondX - firstX;
        float traveledY = secondY - firstY;
        float distance = MathF.Sqrt((traveledX * traveledX) + (traveledY * traveledY));
        Assert.True(distance <= 3 * Math.Max(8, s_viewport.OutputWidth / 100f));

        using GamePack pack = CreatePack();
        using IDisposable packScope = EngineFixture.UsePack(pack);
        using StrategicMap map = new(null, holder: EngineFixture.Engine);
        using IDisposable mapScope = EngineFixture.UseMap(map);
        _ = CreateGrid(map);
        MapMouseSink sink = new(map.Mouse);
        TouchGestures touch = new(new InputMapper());
        touch.Down(finger: 7, milliseconds: 1_000, x: firstX, y: firstY, s_viewport, sink: sink);
        touch.Up(finger: 7, milliseconds: 1_060, s_viewport, sink: sink);
        touch.ReleasePendingTap(1_090, s_viewport, sink: sink);
        touch.SettleHold(1_090, s_viewport, sink: sink);
        touch.Down(finger: 7, milliseconds: 1_400, x: secondX, y: secondY, s_viewport, sink: sink);
        touch.Up(finger: 7, milliseconds: 1_460, s_viewport, sink: sink);

        Assert.Equal((firstHexX, firstHexY), sink.PressHex);
        Assert.Equal((firstHexX, firstHexY), sink.DoubleHex);
    }

    private static float Output(int origin, int image) => origin + (image * s_viewport.Scale) + 0.5f;

    private static GamePack CreatePack()
    {
        GamePack pack = EngineFixture.CreateGamePack(new ImageLibraryManager(null));
        pack.RoadControl.AttachToEngineAfterChildren(EngineFixture.Engine);
        pack.HexControl.AttachToEngineAfterChildren(EngineFixture.Engine);
        return pack;
    }

    private static MapContainer CreateGrid(StrategicMap map)
    {
        MapContainer container = new(map) { Holder = EngineFixture.Engine, Map = map };
        MapLevel level = new(container);
        level.CreateMapFieldList(width: 6, height: 6);
        map.MapContainer = container;
        container.Width = 6;
        container.Height = 6;
        container.LevelCount = 1;
        IEngineAttachment.WalkAttachToEngine(level, engine: EngineFixture.Engine);
        for (int x = 0; x < 6; x++)
        {
            for (int y = 0; y < 6; y++)
            {
                MapField field = container.GetField(x, y, level: 0);
                field.SetTerrain(TerrainType.Grass);
                field.OverlayType = null;
            }
        }

        return container;
    }

    private sealed class MapMouseSink(HexSpriteMapMouse mouse) : IDisplayEvents
    {
        public (int X, int Y) PressHex { get; private set; }

        public (int X, int Y) DoubleHex { get; private set; }

        public void MouseMove(ShiftStates shift, int x, int y) => mouse.Move(shift, x, y);

        public void MouseDown(MouseButton button, ShiftStates shift, int x, int y)
        {
            mouse.Down(button, shift, x, y);
            if (button == MouseButton.Left)
            {
                PressHex = (mouse.HexX, mouse.HexY);
            }
        }

        public void MouseUp(MouseButton button, ShiftStates shift, int x, int y) => mouse.Up(button, shift, x, y);

        public void DoubleClick()
        {
            DoubleHex = (mouse.HexX, mouse.HexY);
            mouse.DoubleClick();
        }

        public FingerDrag DragAt(int x, int y) => new(FingerDragTarget.Map);
    }
}
