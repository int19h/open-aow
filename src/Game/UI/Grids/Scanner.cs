// Translated from Scanner.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Game.World.Map;
using Aow.Graphics;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.UI.Grids;

// { ot=1 }
// half-row inset, libraries, icons, viewport, change event, update steps, map, frame library,
// frame index, map dimensions, level, icons drawn, previous size, drawable height, terrain/icon
// surfaces, update step, incremental
public sealed class Scanner(Component owner) : Control(owner)
{
    private int _halfRowInset;
    /// <summary>The scanner leaves out this many hexes of a battlefield on the left and on the right side. At the top and the bottom, and on the world map, it leaves out the border of the level.</summary>
    internal const int BattlefieldSideBorder = 8;

    // Under EmulateOriginalBugs a moved box moves the map to this many pixels for each hex, one more than a
    // hex is wide, as in the original (AoWSWindow.pas:96).
    private const int OriginalScenePixels = 33;

    private ImageLibrary? _tilesImageLibrary;
    private ImageLibrary? _highlightImageLibrary;
    private ImageLibrary? _fogImageLibrary;
    private ImageLibrary? _objectsImageLibrary;

    private int _tileBoxTop = -1;
    private int _tileBoxHeight = -1;
    private int _tileBoxLeft = -1;
    private int _tileBoxWidth = -1;
    [SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private bool _buildings;
    [SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private bool _armies;
    [SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private bool _naturals;
    [Published]
    public event EventHandler? TileBoxChanged;
    private int _steps = 1;
    private GameMap? _map;

    // The engine of the map or the level that the scanner shows. Its battle map decides the border.
    // SetMap and SetLevel set it before the window shows the scanner. Without a map it is null.
    [AllowNull]
    private GameEngine _engine;
    private InterfaceImageLibrary? _imageLibraryFrame;
    private int _imageLibraryIndexFrame;
    private int _mapWidth;
    private int _mapHeight;

    // SetMap and SetLevel set it before the window shows the scanner. Without a map it is null.
    [AllowNull]
    public MapLevel Level { get; private set; }

    private bool _objectsDrawn;

    public int PreviousWidth { get; set; }

    private int _previousHeight;
    private int _drawableHeight;
    private Surface? _mapSurface;
    private Surface? _objectSurface;

    public int UpdateStep { get; set; }
    public bool Incremental { get; set; }

    // Scanner.pas:398
    public override void Validate()
    {
        InterfaceImageLibrary? frame = _imageLibraryFrame;
        if (frame is not null)
        {
            _imageLibraryFrame = frame.CheckImageLibrary(_imageLibraryIndexFrame, count: 8, sender: this);
        }

        if (_imageLibraryFrame is not null && _tilesImageLibrary is not null && _objectsImageLibrary is not null && _map is not null && _fogImageLibrary is not null && _highlightImageLibrary is not null)
        {
            Valid = true;
        }

        base.Validate();
    }

    // Scanner.pas:409
    public override void SetSize()
    {
        if ((WinWidth != PreviousWidth || WinHeight != _previousHeight) && WinWidth > 0 && WinHeight > 0)
        {
            _halfRowInset = WinHeight / _mapHeight / 2;
            _drawableHeight = WinHeight - _halfRowInset;
            if (_mapSurface is not null)
            {
                // Draw makes the two surfaces together.
                _ = _objectSurface!.Resize(WinWidth, WinHeight);
                _ = _objectSurface.Clear(Color.Lime);
                _ = _mapSurface.Resize(WinWidth, WinHeight);
                LockedSurface lockedSurface = _mapSurface.Lock().SurfaceOrDefault;
                LibraryImage fog = ImageDraw.Required(_fogImageLibrary, index: 0);
                int fogWidth = fog.Width;
                int fogHeight = fog.Height;
                for (int x = 0, last = WinWidth / fogWidth; x <= last; x++)
                {
                    for (int y = 0, lastY = WinHeight / fogHeight; y <= lastY; y++)
                    {
                        fog.ShowClipped(x * fogWidth, y * fogHeight, lockedSurface);
                    }
                }

                _ = _mapSurface.Unlock();
                // The original draws an open small map again in steps, one in each update. A window below a dialog gets no
                // update, so its map stayed empty until the dialog closed (deviations.md section 380).
                if (!Incremental || !GateSwitches.EmulateOriginalBugs)
                {
                    DrawMap(0, 0, _mapWidth, _mapHeight);
                    UpdateStep = _steps;
                }
                else
                {
                    UpdateStep = -1;
                }
            }

            PreviousWidth = WinWidth;
            _previousHeight = WinHeight;
        }

        base.SetSize();
    }

    // Scanner.pas:325
    public override void Update()
    {
        base.Update();
        if (Visible && _mapSurface is not null)
        {
            if (!Incremental)
            {
                Incremental = true;
            }

            if (UpdateStep < _steps)
            {
                if (UpdateStep > -1)
                {
                    DrawMap(0, _mapHeight * UpdateStep / _steps, _mapWidth, (_mapHeight / _steps) + 1);
                }

                UpdateStep += 1;
            }
        }
    }

    internal void ResetSurfaces(PixelFormat pixelFormat)
    {
        if (_mapSurface is not null && _mapSurface.PixelFormatId != pixelFormat)
        {
            // Draw makes the two surfaces together.
            _objectSurface = null;
            _mapSurface = null;
        }
    }

    // Scanner.pas:445
    public override void Draw(LockedSurface lockedSurface)
    {
        LockedSurface surfaceDescription = default;
        try
        {
            if (Valid && Visible)
            {
                RaisePreDraw(lockedSurface: lockedSurface);

                ResetSurfaces(lockedSurface.PixelFormatId);

                if (_mapSurface is null)
                {
                    _objectSurface = new DataSurface(WinWidth, WinHeight, lockedSurface.PixelFormatId, palette: null);
                    _ = _objectSurface.Clear(Color.Lime);
                    _mapSurface = new DataSurface(WinWidth, WinHeight, lockedSurface.PixelFormatId, palette: null);
                    surfaceDescription = _mapSurface.Lock().SurfaceOrDefault;
                    LibraryImage fog = ImageDraw.Required(_fogImageLibrary, index: 0);
                    int fogWidth = fog.Width;
                    int fogHeight = fog.Height;
                    for (int x = 0, last = WinWidth / fogWidth; x <= last; x++)
                    {
                        for (int y = 0, lastY = WinHeight / fogHeight; y <= lastY; y++)
                        {
                            fog.ShowClipped(x * fogWidth, y * fogHeight, lockedSurface: surfaceDescription);
                        }
                    }

                    _ = _mapSurface.Unlock();
                    if (!Incremental)
                    {
                        DrawMap(0, 0, _mapWidth, _mapHeight);
                        UpdateStep = _steps;
                    }
                    else
                    {
                        UpdateStep = -1;
                    }
                }

                if (!_objectsDrawn)
                {
                    DrawObjects();
                }

                Rect sourceRectangle = new(0, 0, WinWidth, WinHeight);
                surfaceDescription = lockedSurface;
                Rect scannerRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, Window.AbsoluteLeft + WinLeft + WinWidth, Window.AbsoluteTop + WinTop + WinHeight);
                if (surfaceDescription.TryNarrowClip(scannerRectangle))
                {
                    lockedSurface = _mapSurface.Lock().SurfaceOrDefault;
                    _ = LockedSurface.BlitSurfaceDescriptionRectangleClipped(lockedSurface, sourceRectangle: sourceRectangle, destination: surfaceDescription, Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop);
                    _ = _mapSurface.Unlock();
                    // Draw makes the two surfaces together.
                    lockedSurface = _objectSurface!.Lock().SurfaceOrDefault;
                    _ = LockedSurface.BlitSpriteClipped16(lockedSurface, sourceRectangle: sourceRectangle, destination: surfaceDescription, Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, colorKey: Color.Lime);
                    _ = _objectSurface.Unlock();
                    if (_mapWidth > 0 && _mapHeight > 0)
                    {
                        SizedRectangle box = BoxRectangle;
                        SizedRectangle viewFrame = new(Window.AbsoluteLeft + WinLeft + box.Left, Window.AbsoluteTop + WinTop + box.Top, box.Width, box.Height);
                        // Validate accepts the control, and picks its style, by the libraries that it has.
                        _imageLibraryFrame!.DrawFrame(_imageLibraryIndexFrame, area: viewFrame, lockedSurface: ref surfaceDescription);
                    }

                    RaiseDraw(lockedSurface: surfaceDescription);
                }
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(Scanner)))
            {
                throw;
            }
        }
    }

    // Scanner.pas:449
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            IsMouseDown = true;
            // The view can stand up to half a hex beside its box, so a press moves it also when the box stays.
            MoveBoxTo(x - Window.AbsoluteLeft - WinLeft, y - Window.AbsoluteTop - WinTop, movesView: !GateSwitches.EmulateOriginalBugs);
        }
    }

    /// <summary>Puts the middle of the box on the hex below this pixel of the scanner. The view follows when the box changes, and always with <paramref name="movesView"/>.</summary>
    private void MoveBoxTo(int x, int y, bool movesView)
    {
        int column = x * _mapWidth / WinWidth;
        int row = y * _mapHeight / _drawableHeight;
        if (!GateSwitches.EmulateOriginalBugs)
        {
            // DrawMap draws the odd columns this much lower. The original leaves it out here.
            int inset = (column & 1) != 0 ? _halfRowInset : 0;
            row = Math.Clamp((y - inset) * _mapHeight / _drawableHeight, min: 0, max: _mapHeight - 1);
        }

        int left = column - (_tileBoxWidth / 2);
        int top = row - (_tileBoxHeight / 2);
        if (movesView || left != _tileBoxLeft || top != _tileBoxTop)
        {
            _tileBoxLeft = left;
            _tileBoxTop = top;
            IsDrawn = false;
            TileBoxChanged?.Invoke(this, e: EventArgs.Empty);
        }
    }

    // The original asks whether a battle goes on. The small map of the world gets its map back while the battle
    // still ends, so it lost its last columns until the player looked at another level.
    private bool ShowsBattlefield => GateSwitches.EmulateOriginalBugs ? _engine.StrategicMap.CombatMap is not null : _map is CombatMap;

    private int LeftBorder => ShowsBattlefield ? BattlefieldSideBorder : MapLevel.BorderWidth;

    /// <summary>Moves the view of the map so that the hex under the middle of the box stands in the middle of the view, as far as the edges of the map let it.</summary>
    public void MoveView(HexSpriteMapViewer viewer)
    {
        if (GateSwitches.EmulateOriginalBugs)
        {
            viewer.SceneX = (TileBoxLeft + MapLevel.BorderWidth) * OriginalScenePixels;
            viewer.SceneY = (TileBoxTop + MapLevel.BorderWidth) * OriginalScenePixels;
            return;
        }

        viewer.CenterSceneOn(TileBoxLeft + (TileBoxWidth / 2) + LeftBorder, TileBoxTop + (TileBoxHeight / 2) + MapLevel.BorderWidth);
    }

    /// <summary>Puts the box around the hexes that the view shows. A viewer that shows another map, such as the battlefield, leaves the box as it is.</summary>
    public void ShowView(HexSpriteMapViewer viewer)
    {
        if (GateSwitches.EmulateOriginalBugs)
        {
            SetTileBoxWidth(viewer.SceneWidth / HexGeometry.ColumnPixels);
            SetTileBoxHeight(viewer.SceneHeight / HexGeometry.RowPixels);
            TileBoxLeft = (viewer.SceneX / HexGeometry.ColumnPixels) - MapLevel.BorderWidth;
            TileBoxTop = (viewer.SceneY / HexGeometry.RowPixels) - MapLevel.BorderWidth;
            return;
        }

        if (viewer.HexSpriteMap != _map)
        {
            return;
        }

        SetTileBoxWidth(NearestOdd(viewer.SceneWidth / HexGeometry.ColumnPixels));
        SetTileBoxHeight(NearestOdd(viewer.SceneHeight / HexGeometry.RowPixels));
        (int middleX, int middleY) = viewer.MiddlePixel;
        TileBoxLeft = ((middleX - HexGeometry.PixelOrigin) >> HexGeometry.PixelShift) - LeftBorder - (TileBoxWidth / 2);

        // The middle of a hex in an odd column lies on the edge between two rows. It counts for the upper one,
        // so the box does not jump between two rows when the view moves sideways.
        TileBoxTop = ((middleY - 1) >> HexGeometry.PixelShift) - MapLevel.BorderWidth - (TileBoxHeight / 2);

        // An odd number of hexes has one hex in its middle.
        static int NearestOdd(int count) => (count / 2 * 2) + 1;
    }

    /// <summary>The place of the box in pixels of the scanner.</summary>
    internal SizedRectangle BoxRectangle
    {
        get
        {
            if (GateSwitches.EmulateOriginalBugs)
            {
                // The original draws two rows more than the view has, and counts the rows without the inset of DrawMap.
                return new(TileBoxLeft * WinWidth / _mapWidth, TileBoxTop * WinHeight / _mapHeight, _tileBoxWidth * WinWidth / _mapWidth, (_tileBoxHeight + 2) * WinHeight / _mapHeight);
            }

            int left = TileBoxLeft * WinWidth / _mapWidth;
            int top = TileBoxTop * _drawableHeight / _mapHeight;
            return new(left, top, ((TileBoxLeft + _tileBoxWidth) * WinWidth / _mapWidth) - left, ((TileBoxTop + _tileBoxHeight) * _drawableHeight / _mapHeight) - top);
        }
    }

    // Scanner.pas:452
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            RaiseMouseUp(button, shift, x, y);
        }

        IsMouseDown = false;
    }

    // Scanner.pas:455
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        base.CheckMouseMove(shift, x, y);
        Handled = false;
        if (x >= Window.AbsoluteLeft + WinLeft && x <= Window.AbsoluteLeft + WinLeft + WinWidth - 1 && y >= Window.AbsoluteTop + WinTop && y <= Window.AbsoluteTop + WinTop + WinHeight - 1)
        {
            Handled = true;
            if (IsMouseDown)
            {
                MoveBoxTo(x - Window.AbsoluteLeft - WinLeft, y - Window.AbsoluteTop - WinTop, movesView: false);
            }

            RaiseMouseMove(shift, x, y);
        }
    }

    // Scanner.pas:133
    public void SetImageLibraryIndexFrame(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexFrame)
        {
            _imageLibraryIndexFrame = imageIndex;
            Valid = false;
        }
    }

    // Scanner.pas:151
    public void SetObjectImageLibrary(ImageLibrary? imageLibrary)
    {
        if (imageLibrary != _objectsImageLibrary)
        {
            Valid = false;
            _objectsImageLibrary = imageLibrary;
        }
    }

    // Scanner.pas:190
    public void SetLevel(MapLevel level)
    {
        Level = level;
        _engine = level.Engine;
        _mapWidth = Level.Width - (2 * LeftBorder);
        _mapHeight = Level.Height - (2 * MapLevel.BorderWidth);
    }

    // Scanner.pas:217
    public int GetTerrain(int x, int y) => Level.GetField(x + LeftBorder, y + MapLevel.BorderWidth).TerrainNumber.TruncateToByte();

    // Scanner.pas:226
    public int GetOverlay(int x, int y)
    {
        return ShowsBattlefield
            ? Level.GetField(x + BattlefieldSideBorder, y + MapLevel.BorderWidth).GetDecorationType() switch
            {
                1 or 2 or 3 or 9 => 1,
                4 or 5 => 9,
                6 or 7 or 8 or (>= 14 and <= 18) => 8,
                10 => 3,
                11 or 12 => 6,
                13 => 2,
                _ => Level.GetField(x + BattlefieldSideBorder, y + MapLevel.BorderWidth).OverlayType.ToOriginal(),
            }
            : Level.GetField(x + MapLevel.BorderWidth, y + MapLevel.BorderWidth).OverlayType.ToOriginal();
    }

    // Scanner.pas:246
    public int GetExplored(int x, int y)
    {
        MapField field = Level.GetField(x + LeftBorder, y + MapLevel.BorderWidth);

        // Validate accepts the scanner only with a map.
        return _map!.ExplorationEnabled
            ? field.GetExplored(_map.SeatedPlayer) ? _map.FogEnabled ? field.FogCount == 0 ? 2 : 1 : 1 : 0
            : _map.FogEnabled ? field.FogCount == 0 ? 2 : 1 : 1;
    }

    // Scanner.pas:280
    public int GetObject(int x, int y) => Level.GetField(x + LeftBorder, y + MapLevel.BorderWidth).GetScannerIcon();

    // Scanner.pas:287
    public int ObjectSize => 1;

    // Scanner.pas:295
    public void SetTilesImageLibrary(ImageLibrary? imageLibrary)
    {
        _tilesImageLibrary = imageLibrary;
        Valid = false;
    }

    // Scanner.pas:301
    public void SetHighlightsImageLibrary(ImageLibrary? imageLibrary)
    {
        _highlightImageLibrary = imageLibrary;
        Valid = false;
    }

    // Scanner.pas:307
    public void SetFogImageLibrary(ImageLibrary? imageLibrary)
    {
        _fogImageLibrary = imageLibrary;
        Valid = false;
    }

    // Scanner.pas:313
    public void SetSteps(int stepCount)
    {
        _steps = stepCount;
        if (_steps < 1)
        {
            _steps = 1;
        }
    }

    // Scanner.pas:319
    public void SetObjectsDrawn(bool areObjectsDrawn)
    {
        _objectsDrawn = areObjectsDrawn;
        if (!_objectsDrawn)
        {
            IsDrawn = false;
        }
    }

    // Scanner.pas:359
    public void SetTileBoxWidth(int width)
    {
        if (width != _tileBoxWidth)
        {
            IsDrawn = false;
            _tileBoxWidth = width;
        }
    }

    // Scanner.pas:368
    public void SetTileBoxHeight(int height)
    {
        if (height != _tileBoxHeight)
        {
            IsDrawn = false;
            _tileBoxHeight = height;
        }
    }

    // Scanner.pas:377
    public void SetMap(GameMap? map)
    {
        _map = map;
        if (_map is not null)
        {
            Level = _map.MapContainer[0];
            _engine = _map.Engine;
            _mapWidth = Level.Width - (2 * LeftBorder);
            _mapHeight = Level.Height - (2 * MapLevel.BorderWidth);

            Incremental = false;
            Sized = false;
        }
        else
        {
            // The level leads to the map, and the map to its battle and its world. Validate accepts the scanner again
            // when it has a map.
            Level = null;
            _engine = null;
            Valid = false;
        }
    }

    // Scanner.pas:440
    public void DrawMap(int x, int y, int width, int height)
    {
        LockedSurface lockedSurface = default;
        try
        {
            if (Valid && _mapSurface is not null && Visible)
            {
                if (x < 0)
                {
                    width += x;
                    x = 0;
                }

                if (y < 0)
                {
                    height += y;
                    y = 0;
                }

                int yOffset = x == x / 2 * 2 ? 0 : _halfRowInset;

                if (_mapSurface.Lock() is { IsReady: true } ready)
                {
                    lockedSurface = ready.Surface;
                    if (_mapWidth < width + x)
                    {
                        width = _mapWidth - x;
                    }

                    if (_mapHeight < y + height)
                    {
                        height = _mapHeight - y;
                    }

                    for (int mapX = x; mapX <= width + x - 1; mapX++)
                    {
                        for (int mapY = y; mapY <= y + height - 1; mapY++)
                        {
                            Rect rectangle = new(WinWidth * mapX / _mapWidth, (_drawableHeight * mapY / _mapHeight) + yOffset, (mapX + 1) * WinWidth / _mapWidth, ((mapY + 1) * _drawableHeight / _mapHeight) + yOffset);
                            lockedSurface.ClipRectangle = rectangle;
                            int explored = GetExplored(mapX, mapY);
                            if (explored == 0)
                            {
                                LibraryImage fog = ImageDraw.Required(_fogImageLibrary, index: 0);
                                int fogWidth = fog.Width;
                                int fogHeight = fog.Height;
                                for (int tileX = WinWidth * mapX / _mapWidth / fogWidth, last = (mapX + 1) * WinWidth / _mapWidth / fogWidth; tileX <= last; tileX++)
                                {
                                    for (int tileY = ((_drawableHeight * mapY / _mapHeight) + yOffset) / fogHeight, lastTileY = (((mapY + 1) * _drawableHeight / _mapHeight) + yOffset) / fogHeight; tileY <= lastTileY; tileY++)
                                    {
                                        fog.ShowClipped(tileX * fogWidth, tileY * fogHeight, lockedSurface);
                                    }
                                }
                            }
                            else
                            {
                                int terrain = GetTerrain(mapX, mapY);
                                int overlay = GetOverlay(mapX, mapY);
                                int overlayIndex = overlay is > 11 or 7 ? 0 : overlay + 1;

                                int imageIndex = (overlayIndex * 16) + terrain;
                                if (terrain == 15)
                                {
                                    LibraryImage fog = ImageDraw.Required(_fogImageLibrary, index: 0);
                                    int fogWidth = fog.Width;
                                    int fogHeight = fog.Height;
                                    for (int tileX = WinWidth * mapX / _mapWidth / fogWidth, last = (mapX + 1) * WinWidth / _mapWidth / fogWidth; tileX <= last; tileX++)
                                    {
                                        for (int tileY = ((_drawableHeight * mapY / _mapHeight) + yOffset) / fogHeight, lastTileY = (((mapY + 1) * _drawableHeight / _mapHeight) + yOffset) / fogHeight; tileY <= lastTileY; tileY++)
                                        {
                                            fog.ShowClipped(tileX * fogWidth, tileY * fogHeight, lockedSurface);
                                        }
                                    }
                                }
                                else
                                {
                                    // Validate accepts the scanner only with its four libraries.
                                    if (imageIndex < _tilesImageLibrary!.Count && ImageDraw.OptionalSlot(_tilesImageLibrary, index: imageIndex) is { } tileImage)
                                    {
                                        for (int tileX = WinWidth * mapX / _mapWidth / tileImage.Width, last = (mapX + 1) * WinWidth / _mapWidth / tileImage.Width; tileX <= last; tileX++)
                                        {
                                            for (int tileY = ((_drawableHeight * mapY / _mapHeight) + yOffset) / tileImage.Height, lastTileY = (((mapY + 1) * _drawableHeight / _mapHeight) + yOffset) / tileImage.Height; tileY <= lastTileY; tileY++)
                                            {
                                                tileImage.ShowClipped(tileX * tileImage.Width, tileY * tileImage.Height, lockedSurface);
                                            }
                                        }
                                    }

                                    if ((overlay is 0 or 10) && HighLights && mapY < _mapHeight - 1 && mapX > 0 && GetOverlay(mapX - 1, mapY + 1) != overlay)
                                    {
                                        ImageDraw.Required(_highlightImageLibrary, index: 1).ShowClipped(lockedSurface.ClipRectangle.Left, lockedSurface.ClipRectangle.Top, lockedSurface);
                                    }

                                    if ((overlay is 0 or 10) && HighLights && mapY > 0 && mapX < _mapWidth - 1 && GetOverlay(mapX + 1, mapY - 1) != overlay)
                                    {
                                        ImageDraw.Required(_highlightImageLibrary, index: 0).ShowClipped(lockedSurface.ClipRectangle.Left, lockedSurface.ClipRectangle.Top, lockedSurface);
                                    }

                                    if (explored == 2)
                                    {
                                        LibraryImage fog = ImageDraw.Required(_fogImageLibrary, index: 1);
                                        int fogWidth = fog.Width;
                                        int fogHeight = fog.Height;
                                        for (int tileX = WinWidth * mapX / _mapWidth / fogWidth, last = (mapX + 1) * WinWidth / _mapWidth / fogWidth; tileX <= last; tileX++)
                                        {
                                            for (int tileY = ((_drawableHeight * mapY / _mapHeight) + yOffset) / fogHeight, lastTileY = (((mapY + 1) * _drawableHeight / _mapHeight) + yOffset) / fogHeight; tileY <= lastTileY; tileY++)
                                            {
                                                fog.ShowClipped(tileX * fogWidth, tileY * fogHeight, lockedSurface);
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        yOffset = yOffset == 0 ? _halfRowInset : 0;
                    }

                    _ = _mapSurface.Unlock();
                    SetObjectsDrawn(false);
                    IsDrawn = false;
                }
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(Scanner)))
            {
                throw;
            }
        }
    }

    // Scanner.pas:443
    public void DrawObjects()
    {
        if (_objectSurface is not null)
        {
            _ = _objectSurface.Clear(Color.Lime);
            if (_objectSurface.Lock() is { IsReady: true } ready)
            {
                LockedSurface lockedSurface = ready.Surface;
                int yOffset = 0;
                for (int x = 0, last = _mapWidth - 1; x <= last; x++)
                {
                    for (int y = 0, lastY = _mapHeight - 1; y <= lastY; y++)
                    {
                        if (GetExplored(x, y) == 1)
                        {
                            int scannerIcon = GetObject(x, y);
                            if (scannerIcon != 0)
                            {
                                int army = scannerIcon & 0xFF;
                                int natural = scannerIcon & 0xFF00;
                                int building = scannerIcon & 0xFF_00_00;
                                int imageIndex;
                                if (building > 0 && _buildings)
                                {
                                    imageIndex = 7 - ((building >>> 22) & 0b0011) + (((building >>> 16) & 0b0011_1111) * 6);
                                    // Validate accepts the scanner only with its four libraries.
                                    if (imageIndex < _objectsImageLibrary!.Count && imageIndex > -1 && ImageDraw.OptionalSlot(_objectsImageLibrary, index: imageIndex) is { } objectImage)
                                    {
                                        objectImage.ShowClipped((WinWidth / (_mapWidth * 2)) + (x * WinWidth / _mapWidth) - (objectImage.Width / 2), (WinHeight / (_mapHeight * 2)) + (y * WinHeight / _mapHeight) - (objectImage.Height / 2) + yOffset, lockedSurface);
                                    }
                                }
                                else
                                {
                                    if (natural > 0 && _naturals)
                                    {
                                        imageIndex = ((natural >>> 8) * 6) + 9;
                                        if (imageIndex < _objectsImageLibrary!.Count && imageIndex > -1 && ImageDraw.OptionalSlot(_objectsImageLibrary, index: imageIndex) is { } objectImage)
                                        {
                                            objectImage.ShowClipped((WinWidth / (_mapWidth * 2)) + (x * WinWidth / _mapWidth) - (objectImage.Width / 2), (WinHeight / (_mapHeight * 2)) + (y * WinHeight / _mapHeight) - (objectImage.Height / 2) + yOffset, lockedSurface);
                                        }
                                    }
                                }

                                if (army > 0 && _armies)
                                {
                                    imageIndex = (army * 6) + 8;
                                    if (imageIndex < _objectsImageLibrary!.Count && imageIndex > -1 && ImageDraw.OptionalSlot(_objectsImageLibrary, index: imageIndex) is { } objectImage)
                                    {
                                        objectImage.ShowClipped((WinWidth / (_mapWidth * 2)) + (x * WinWidth / _mapWidth) - (objectImage.Width / 2), (WinHeight / (_mapHeight * 2)) + (y * WinHeight / _mapHeight) - (objectImage.Height / 2) + yOffset, lockedSurface);
                                    }
                                }
                            }
                        }
                    }

                    yOffset = yOffset == 0 ? _halfRowInset : 0;
                }

                _ = _objectSurface.Unlock();
                IsDrawn = false;
                SetObjectsDrawn(true);
            }
        }
    }

    [Published]
    public ImageLibrary? TilesImageLibrary { get => _tilesImageLibrary; set => SetTilesImageLibrary(value); }

    [Published]
    public ImageLibrary? HighlightsImageLibrary { get => _highlightImageLibrary; set => SetHighlightsImageLibrary(value); }

    [Published]
    public ImageLibrary? FogImageLibrary { get => _fogImageLibrary; set => SetFogImageLibrary(value); }

    [Published]
    public ImageLibrary? ImageLibraryObjects { get => _objectsImageLibrary; set => SetObjectImageLibrary(value); }

    // Scanner.pas:350
    [Published]
    public int TileBoxTop
    {
        get => _tileBoxTop;
        set
        {
            if (value != _tileBoxTop)
            {
                IsDrawn = false;
                _tileBoxTop = value;
            }
        }
    }

    // Scanner.pas:341
    [Published]
    public int TileBoxLeft
    {
        get => _tileBoxLeft;
        set
        {
            if (value != _tileBoxLeft)
            {
                IsDrawn = false;
                _tileBoxLeft = value;
            }
        }
    }

    [Published]
    public int TileBoxWidth { get => _tileBoxWidth; set => SetTileBoxWidth(value); }

    [Published]
    public int TileBoxHeight { get => _tileBoxHeight; set => SetTileBoxHeight(value); }

    [Published]
    public bool HighLights { get; set; }

    [Published]
    public bool AreBuildingsShown
    {
        get => _buildings;
        set
        {
            if (value != _buildings)
            {
                _buildings = value;
                SetObjectsDrawn(false);
                IsDrawn = false;
            }
        }
    }

    [Published]
    public bool AreArmiesShown
    {
        get => _armies;
        set
        {
            if (value != _armies)
            {
                _armies = value;
                SetObjectsDrawn(false);
                IsDrawn = false;
            }
        }
    }

    [Published]
    public bool AreNaturalsShown
    {
        get => _naturals;
        set
        {
            if (value != _naturals)
            {
                _naturals = value;
                SetObjectsDrawn(false);
                IsDrawn = false;
            }
        }
    }

    [Published]
    public int MapDrawSteps { get => _steps; set => SetSteps(value); }

    [Published]
    public InterfaceImageLibrary? ImageLibraryFrame
    {
        get => _imageLibraryFrame;
        set
        {
            if (value != _imageLibraryFrame)
            {
                Valid = false;
                _imageLibraryFrame = value;
            }
        }
    }

    [Published]
    public int ImageLibraryIndexFrame { get => _imageLibraryIndexFrame; set => SetImageLibraryIndexFrame(value); }
}
