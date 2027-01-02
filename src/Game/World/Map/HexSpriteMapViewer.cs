// Translated from HSEngine.pas.
using Aow.Game.Draw;
using Aow.Graphics;

using Aow.Rtl;

namespace Aow.Game.World.Map;

// shows a map on a surface. FStaticSurface (the static scene, kept between frames),
// _sceneWidth, _sceneHeight, _sceneX, _sceneY, _sceneL, _staticSurfaceValid, OnSceneChanged
// (published), FHSMap. SetHSMap points the map's OnCenterView, OnChangeView and OnViewLevel at
// CenterScene, ChangeScene and SceneL
public sealed partial class HexSpriteMapViewer : Component
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private int _sceneWidth;
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private int _sceneHeight;
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private int _sceneX;
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private int _sceneY;
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private int _sceneL;

    [Published]
    public event EventHandler? SceneChanged;
    private GameMap? _hexSpriteMap;

    // Port extension: the scene drawn under the original clamp before ShowCenteredMap centers it.
    internal Surface? CenteredSurface { get; private set; }

    // HSEngine.pas:4670
    public HexSpriteMapViewer(Component? owner) : base(owner)
    {
        StaticSurfaceValid = false;
        SceneChanged = null;
    }

    // HSEngine.pas:4678
    // { Leaves the map's OnChangeView set (original slip). }
    public override void Dispose()
    {
        if (_hexSpriteMap is not null)
        {
            _hexSpriteMap.SetCenterViewHandler(null);
            _hexSpriteMap.SetViewLevelHandler(null);
        }
        base.Dispose();
    }

    // HSEngine.pas:4718
    public void SetHexSpriteMap(GameMap? hexSpriteMap)
    {
        _hexSpriteMap = hexSpriteMap;
        _sceneAnchor = null;
        if (_hexSpriteMap is not null)
        {
            // { Install viewer callbacks on the assigned map. }
            _hexSpriteMap.SetCenterViewHandler(CenterScene);
            _hexSpriteMap.SetChangeViewHandler(ChangeScene);
            _hexSpriteMap.SetViewLevelHandler(value => SceneL = value);
        }
    }

    // HSEngine.pas:4794
    public void VerifyStaticSurface(Surface surface)
    {
        if (StaticSurface is not null && StaticSurface.ReadPixelFormatId() != surface.ReadPixelFormatId())
        {
            StaticSurface = null;
        }

        if (StaticSurface is null || StaticSurface.Width != _sceneWidth || StaticSurface.Height != _sceneHeight)
        {
            if (StaticSurface is null)
            {
                PixelFormat pixelFormatId = surface.ReadPixelFormatId();
                StaticSurface = new DataSurface(_sceneWidth, _sceneHeight, pixelFormatId, palette: null);
            }
            else
            {
                _ = StaticSurface.Resize(_sceneWidth, _sceneHeight);
            }

            // ShowScene draws only with a map.
            _hexSpriteMap!.StaticSceneInvalid = true;
            StaticSurfaceValid = false;
        }
    }

    // HSEngine.pas:4689
    public void ChangeScene(int pixelX, int pixelY, int mapLevel)
    {
        if (_hexSpriteMap is not null)
        {
            SceneX = pixelX;
            SceneY = pixelY;
            SceneL = mapLevel;
            if (_hexSpriteMap.SetViewPort(_sceneX, _sceneY, mapLevel: _sceneL, _sceneWidth, _sceneHeight) && SceneChanged is not null)
            {
                SceneChanged(this, EventArgs.Empty);
            }
        }
    }

    // HSEngine.pas:4702
    public void CenterScene(int hexX, int hexY, int hexLevel)
    {
        if (_hexSpriteMap is not null)
        {
            CenterSceneOn(hexX, hexY);
            SceneL = hexLevel;
            if (_hexSpriteMap.SetViewPort(_sceneX, _sceneY, mapLevel: _sceneL, _sceneWidth, _sceneHeight) && SceneChanged is not null)
            {
                SceneChanged(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Moves the scene so that the middle of this hex stands in its middle, as far as the edges of the map let it.</summary>
    internal void CenterSceneOn(int hexX, int hexY)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(hexX, hexY);
        SceneX = pixelX + (HexGeometry.ColumnPixels / 2) - (_sceneWidth >>> 1);
        SceneY = pixelY + (HexGeometry.RowPixels / 2) - (_sceneHeight >>> 1);
    }

    /// <summary>The pixel of the map that stands in the middle of the shown scene.</summary>
    internal PixelPoint MiddlePixel
    {
        get
        {
            // A map smaller than the scene stands in its middle, so the point is always on the map.
            (int x, int y) = SceneToMapMouse(_sceneWidth >>> 1, _sceneHeight >>> 1)!.Value;
            return new PixelPoint(x + _sceneX, y + _sceneY);
        }
    }

    // HSEngine.pas:4837
    public void ResetStaticSurface() => StaticSurface = null;

    // HSEngine.pas:4843
    public void ShowScene(int surfaceX, int surfaceY, Surface surface)
    {
        Rect sceneRectangle = default;
        Surface target = surface;
        int targetX = surfaceX;
        int targetY = surfaceY;
        try
        {
            object? storedMap = _hexSpriteMap;
            if (storedMap is not null)
            {
                // The field holds the map. The object-typed copy belongs to #150.
                GameMap map = (GameMap)storedMap;
                if (map.SetViewPort(_sceneX, _sceneY, mapLevel: _sceneL, _sceneWidth, _sceneHeight) && SceneChanged is not null)
                {
                    SceneChanged(this, EventArgs.Empty);
                }

                // Port extension: a scene larger than the map draws as the original does into
                // FCenteredSurface, then ShowCenteredMap centers the map on Target and fills the rest black.
                if (SceneExceedsMap)
                {
                    surface = VerifyCenteredSurface(target);
                    surfaceX = 0;
                    surfaceY = 0;
                }
                else
                {
                    CenteredSurface = null;
                }

                VerifyStaticSurface(surface);
                sceneRectangle.Left = surfaceX;
                sceneRectangle.Right = _sceneWidth + surfaceX;
                sceneRectangle.Top = surfaceY;
                sceneRectangle.Bottom = _sceneHeight + surfaceY;
                LockedSurface lockedSurface;
                if (map.StaticSceneInvalid)
                {
                    map.UpdateStaticScene();
                    map.UpdateDynamicScene();
                    if (surface.Lock(sceneRectangle) is { IsReady: true } ready)
                    {
                        lockedSurface = ready.Surface;
                        map.DrawStaticScene(in lockedSurface);
                        map.DrawDynamicScene(lockedSurface);
                        _ = surface.Unlock(lockedSurface);
                    }

                    StaticSurfaceValid = false;
                }
                else
                {
                    if (StaticSurfaceValid)
                    {
                        // VerifyStaticSurface above made the surface.
                        _ = StaticSurface!.BlitClipped(surface, surfaceX, surfaceY);
                        map.UpdateDynamicScene();
                        if (surface.Lock(sceneRectangle) is { IsReady: true } ready)
                        {
                            lockedSurface = ready.Surface;
                            map.DrawDynamicScene(lockedSurface);
                            _ = surface.Unlock(lockedSurface);
                        }
                    }
                    else
                    {
                        map.UpdateStaticScene();
                        // VerifyStaticSurface above made the surface.
                        if (StaticSurface!.Lock() is { IsReady: true } ready)
                        {
                            lockedSurface = ready.Surface;
                            map.DrawStaticScene(in lockedSurface);
                            _ = StaticSurface.Unlock();
                            StaticSurfaceValid = true;
                        }

                        if (StaticSurface.BlitClipped(surface, surfaceX, surfaceY) >= 0)
                        {
                            map.UpdateDynamicScene();
                            if (surface.Lock(sceneRectangle) is { IsReady: true } sceneReady)
                            {
                                lockedSurface = sceneReady.Surface;
                                map.DrawDynamicScene(lockedSurface);
                                _ = surface.Unlock(lockedSurface);
                            }
                        }
                    }
                }

                if (surface != target)
                {
                    ShowCenteredMap(target, targetX, targetY);
                }
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(HexSpriteMapViewer)))
            {
                throw;
            }
        }
    }

    // Port extension: the original never showed a scene wider or taller than the map. SceneX and
    // SceneY keep the original clamp there, so the view port and the saved view stay the original's.
    public bool SceneExceedsMap => _hexSpriteMap is not null && (_sceneWidth > _hexSpriteMap.MaxPixelX - HexGeometry.ColumnPixels || _sceneHeight > _hexSpriteMap.MaxPixelY - HexGeometry.RowPixels);

    // Port extension: the part of the scene that shows the map under the original clamp. On an axis
    // where the scene fits inside the map it spans the scene.
    public Rect MapSceneRectangle
    {
        get
        {
            Rect rectangle = default;
            if (_hexSpriteMap is not null)
            {
                rectangle.Left = Math.Max((HexGeometry.ColumnPixels / 2) - _sceneX, 0);
                rectangle.Top = Math.Max((HexGeometry.RowPixels / 2) - _sceneY, 0);
                rectangle.Right = Math.Min(_hexSpriteMap.MaxPixelX - (HexGeometry.ColumnPixels / 2) - _sceneX, _sceneWidth);
                rectangle.Bottom = Math.Min(_hexSpriteMap.MaxPixelY - (HexGeometry.RowPixels / 2) - _sceneY, _sceneHeight);
            }

            return rectangle;
        }
    }

    // Port extension: where ShowScene shows the map, centered in the scene. It equals
    // GetMapSceneRect when the scene fits inside the map.
    public Rect MapDisplayRectangle
    {
        get
        {
            Rect rectangle = MapSceneRectangle;
            int width = rectangle.Right - rectangle.Left;
            int height = rectangle.Bottom - rectangle.Top;
            rectangle.Left = (_sceneWidth - width) >> 1;
            rectangle.Top = (_sceneHeight - height) >> 1;
            rectangle.Right = rectangle.Left + width;
            rectangle.Bottom = rectangle.Top + height;
            return rectangle;
        }
    }

    // Port extension: turns a point of the shown scene into the scene point of the original clamp,
    // which the map mouse takes. A point outside the centered map gives null.
    public PixelPoint? SceneToMapMouse(int sceneX, int sceneY)
    {
        if (!SceneExceedsMap)
        {
            return new PixelPoint(sceneX, sceneY);
        }

        Rect shown = MapDisplayRectangle;
        if (sceneX < shown.Left || sceneX >= shown.Right || sceneY < shown.Top || sceneY >= shown.Bottom)
        {
            return null;
        }

        Rect source = MapSceneRectangle;
        return new PixelPoint(sceneX + source.Left - shown.Left, sceneY + source.Top - shown.Top);
    }

    // Port extension: the scene-sized surface that ShowScene draws on when the scene exceeds the map.
    public Surface VerifyCenteredSurface(Surface surface)
    {
        if (CenteredSurface is not null && CenteredSurface.ReadPixelFormatId() != surface.ReadPixelFormatId())
        {
            CenteredSurface = null;
        }

        if (CenteredSurface is null)
        {
            CenteredSurface = new DataSurface(_sceneWidth, _sceneHeight, pixelFormatId: surface.ReadPixelFormatId(), palette: null);
        }
        else if (CenteredSurface.Width != _sceneWidth || CenteredSurface.Height != _sceneHeight)
        {
            _ = CenteredSurface.Resize(_sceneWidth, _sceneHeight);
        }

        return CenteredSurface;
    }

    // Port extension: fills the scene outside the centered map black and copies the map part of
    // FCenteredSurface into the centered rectangle.
    public void ShowCenteredMap(Surface target, int surfaceX, int surfaceY)
    {
        Rect source = MapSceneRectangle;
        Rect shown = MapDisplayRectangle;
        if (target.Lock(new Rect(surfaceX, surfaceY, surfaceX + _sceneWidth, surfaceY + _sceneHeight)) is { IsReady: true } ready)
        {
            LockedSurface lockedSurface = ready.Surface;
            FillOutsideRectangle(shown, lockedSurface);
            _ = target.Unlock(lockedSurface);
        }

        // ShowScene drew on the centered surface before this step.
        _ = CenteredSurface!.BlitClipped(target, sourceRectangle: source, surfaceX + shown.Left, surfaceY + shown.Top);
    }

    // Port extension: fills every pixel of SD outside Inside black.
    public static void FillOutsideRectangle(Rect inside, in LockedSurface lockedSurface)
    {
        _ = PixelFormats.ColorFillSurfaceDescription(new Rect(0, 0, lockedSurface.Width, inside.Top), color: Color.Black, lockedSurface);
        _ = PixelFormats.ColorFillSurfaceDescription(new Rect(0, inside.Bottom, lockedSurface.Width, lockedSurface.Height), color: Color.Black, lockedSurface);
        _ = PixelFormats.ColorFillSurfaceDescription(new Rect(0, inside.Top, inside.Left, inside.Bottom), color: Color.Black, lockedSurface);
        _ = PixelFormats.ColorFillSurfaceDescription(new Rect(inside.Right, inside.Top, lockedSurface.Width, inside.Bottom), color: Color.Black, lockedSurface);
    }

    public GameMap? HexSpriteMap { get => _hexSpriteMap; set => SetHexSpriteMap(value); }
    public Surface? StaticSurface { get; private set; }
    public bool StaticSurfaceValid { get; private set; }

    public int SceneX
    {
        get => _sceneX;
        set
        {
            if (_hexSpriteMap is not null)
            {
                if (value < HexGeometry.ColumnPixels / 2)
                {
                    value = HexGeometry.ColumnPixels / 2;
                }

                _sceneX = _hexSpriteMap.MaxPixelX < _sceneWidth + value + (HexGeometry.ColumnPixels / 2) ? _hexSpriteMap.MaxPixelX - _sceneWidth - (HexGeometry.ColumnPixels / 2) : value;
            }
        }
    }

    public int SceneY
    {
        get => _sceneY;
        set
        {
            if (_hexSpriteMap is not null)
            {
                if (value < HexGeometry.RowPixels / 2)
                {
                    value = HexGeometry.RowPixels / 2;
                }

                _sceneY = _hexSpriteMap.MaxPixelY - (HexGeometry.RowPixels / 2) < _sceneHeight + value ? _hexSpriteMap.MaxPixelY - _sceneHeight - (HexGeometry.RowPixels / 2) : value;
            }
        }
    }

    public int SceneL
    {
        get => _sceneL;
        set
        {
            if (_hexSpriteMap is not null)
            {
                if (value < 0)
                {
                    value = 0;
                }

                if (value >= _hexSpriteMap.MapContainer.LevelCount)
                {
                    value = _hexSpriteMap.MapContainer.LevelCount - 1;
                }

                _sceneL = value;
            }
        }
    }

    public int SceneWidth
    {
        get => _sceneWidth;
        set
        {
            GameMap? map = _hexSpriteMap;
            if (map is not null && value > 0)
            {
                _sceneWidth = value;
                SceneX = _sceneX;
            }
        }
    }

    public int SceneHeight
    {
        get => _sceneHeight;
        set
        {
            GameMap? map = _hexSpriteMap;
            if (map is not null && value > 0)
            {
                _sceneHeight = value;
                SceneY = _sceneY;
            }
        }
    }
}
