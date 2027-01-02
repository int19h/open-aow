namespace Aow.Game.World.Map;

// What the map shows after the image got another size (issue 824).
public sealed partial class HexSpriteMapViewer
{
    // The view that the player chose last, and the view that the last new size made of it.
    private SceneAnchor? _sceneAnchor;

    /// <summary>
    /// Gives the scene the size that it has on an image of another size. The middle of the scene stays the middle. The
    /// army or the unit that is selected stays in the scene when it was there. The edges of the map limit both.
    /// </summary>
    /// <remarks>
    /// Every size starts from the view that the player chose last, so a row of sizes does not move the map, and the
    /// size of that view brings it back to the pixel. The view counts as the same one until the scene is somewhere else.
    /// </remarks>
    public void ResizeScene(int width, int height)
    {
        if (_hexSpriteMap is null || width <= 0 || height <= 0 || (width, height) == (_sceneWidth, _sceneHeight))
        {
            return;
        }

        SceneView present = new(_sceneX, _sceneY, _sceneL, _sceneWidth, _sceneHeight);
        MapCoordinate? selection = _hexSpriteMap.SelectedSprite?.MapCoordinate;
        SceneAnchor anchor = _sceneAnchor is { } last && last.Made == present && last.Chosen != present
            ? last
            : new SceneAnchor(Chosen: present, Middle: MiddlePixel, Selection: selection, Made: present);
        PixelPoint? kept = selection is { } place && MiddleOf(place) is var middle && present.Shows(middle, level: place.MapLevel) ? middle : null;
        (_sceneWidth, _sceneHeight) = (width, height);
        SceneView chosen = anchor.Chosen;
        if ((width, height) == (chosen.Width, chosen.Height) && (kept is null || selection == anchor.Selection))
        {
            (SceneX, SceneY) = (chosen.X, chosen.Y);
        }
        else
        {
            SceneX = StartOf(chosen.X, middle: anchor.Middle.X, length: width, kept: kept?.X);
            SceneY = StartOf(chosen.Y, middle: anchor.Middle.Y, length: height, kept: kept?.Y);
        }

        _sceneAnchor = anchor with { Made = new SceneView(_sceneX, _sceneY, _sceneL, width, height) };
    }

    private static PixelPoint MiddleOf(MapCoordinate place)
    {
        (int x, int y) = HexGeometry.HexToPixel(place.X, place.Y);
        return new PixelPoint(x + (HexGeometry.ColumnPixels / 2), y + (HexGeometry.RowPixels / 2));
    }

    // The first pixel of a scene with this middle and this length. The kept pixel has a whole hex of scene at each side.
    private static int StartOf(int chosenStart, int middle, int length, int? kept)
    {
        int start = chosenStart + EvenWay(middle - (length >>> 1) - chosenStart);
        if (kept is not { } pixel)
        {
            return start;
        }

        int margin = Math.Min(HexGeometry.ColumnPixels, val2: length / 2);
        int first = pixel + margin - length;
        int last = pixel - margin;
        return start < first ? start + EvenWay(first - start + 1) : start > last ? start - EvenWay(start - last + 1) : start;
    }

    // The fog is a pattern of every second pixel. It flickers when the map moves an odd way below it.
    private static int EvenWay(int way) => way / 2 * 2;

    private readonly record struct SceneView(int X, int Y, int Level, int Width, int Height)
    {
        public bool Shows(PixelPoint pixel, int level)
            => level == Level && pixel.X >= X && pixel.X < X + Width && pixel.Y >= Y && pixel.Y < Y + Height;
    }

    private readonly record struct SceneAnchor(SceneView Chosen, PixelPoint Middle, MapCoordinate? Selection, SceneView Made);
}
