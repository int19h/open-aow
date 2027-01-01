// Translated from PageTurnCtrl.pas.
using System.Runtime.InteropServices;
using Aow.Game.Draw;
using Aow.Rtl;
using static Aow.Rtl.DelphiAssert;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.UI.Grids;

public sealed class PageTurnControl
{
    // Delphi stores the inverse cosine as array[0..(InverseCosineCount - 1)].
    private const int InverseCosineCount = 512;

    // PageTurnCtrl.pas names this step. The table walks the angle by it.
    private const double AngleStep = 1E-05;

    // The constructor and a right turn use this shade. A left turn uses the other.
    private const float DefaultShade = 2;
    private const float LeftPageShade = 3.5f;

    // The shadow is this part of the curl radius.
    private const float ShadowToRadius = 0.5f;

    // A left curl and a right curl change the radius at different speeds.
    private const double LeftRadiusSpeed = 1.25;
    private const double RightRadiusSpeed = 1.5;

    // An open or a close runs through a half turn, and the sine takes degrees.
    private const int HalfTurnDegrees = 180;

    // The curled arc is this fraction of the circle.
    private const double ArcFraction = 0.25;

    // The curl at 45 degrees. The original stores the truncated values.
    private const double CosineOf45Degrees = 0.707;
    private const double ShadowHeightFactor = 3.4142;

    // A spread is two pages. The source strip holds three page widths.
    private const int SpreadPageCount = 2;
    private const int SourceStripPageCount = 3;

    // Four quadrants. The curl divides and multiplies by pi over this count.
    private const double Quadrants = 4;

    private readonly float _scale;
    private float _shade;
    private float _halfWidth;

    public int Speed { get; set; }

    private PageTurnMode _mode;
    private int _width;
    private int _pageHeight;
    private int _height;
    private LockedSurface _source1;
    private int _sourceX1;
    private int _sourceY1;
    private LockedSurface _source2;
    private int _sourceX2;
    private int _sourceY2;
    private readonly float[] _inverseCosine = new float[InverseCosineCount];
    private float _radius;
    private float _shadow;
    private int _position;

    // PageTurnCtrl.pas:51
    public PageTurnControl()
    {
        _scale = (float)0.5;
        Speed = 2;
        _shade = DefaultShade;
        GenerateInverseCosineTable();
    }

    // PageTurnCtrl.pas:60
    public void SetPageDimensions(int width, int height)
    {
        _width = width;
        _pageHeight = height;
        _halfWidth = _width >>> 1;
    }

    // PageTurnCtrl.pas:67
    public float GetInverseCosine(float cosine)
    {
        Assert((double)cosine is >= -1 and <= 1, message: "", file: "PageTurnCtrl.pas", line: 85);
        if ((double)cosine >= 0)
        {
            return _inverseCosine[Round((double)cosine * (InverseCosineCount - 1))];
        }
        else
        {
            double pi = Math.PI;
            return (float)((double)pi - _inverseCosine[Round((double)-cosine * (InverseCosineCount - 1))]);
        }
    }

    // PageTurnCtrl.pas:90
    public void GenerateInverseCosineTable()
    {
        float angle = 0;
        int tableIndex = InverseCosineCount - 1;
        while ((double)angle < Math.PI / 2)
        {
            float cosine = (float)Math.Cos(angle);
            float target = (float)((double)tableIndex / (InverseCosineCount - 1));
            if ((double)((double)cosine - target) > 0)
            {
                _inverseCosine[tableIndex] = angle;
            }
            else
            {
                tableIndex -= 1;
            }

            angle = (float)((double)angle + AngleStep);
        }
    }

    // PageTurnCtrl.pas:119
    public void BlitVerticalScanLine(int sourceX, int destinationX, int destinationY, in LockedSurface destination, int top, int bottom)
    {
        bool isFirstSource = sourceX < _width * SpreadPageCount;
        LockedSurface source = isFirstSource ? _source1 : _source2;
        int sourceColumn = isFirstSource ? _sourceX1 + sourceX : _sourceX2 + sourceX - (_width * SpreadPageCount);
        int sourceTop = isFirstSource ? _sourceY1 : _sourceY2;
        // Only what the source holds is copied, as in BlitSurfaceDescriptionRectangleClipped (issue 774).
        top = Math.Max(top, source.ClipRectangle.Top - sourceTop);
        bottom = Math.Min(bottom, source.ClipRectangle.Bottom - sourceTop);
        if (destination.ClipRectangle.Left <= destinationX && destinationX < destination.ClipRectangle.Right
            && source.ClipRectangle.Left <= sourceColumn && sourceColumn < source.ClipRectangle.Right)
        {
            int sourceY = top;
            int y = destinationY + top;
            int height = bottom - top;
            if (y < destination.ClipRectangle.Top)
            {
                height -= destination.ClipRectangle.Top - y;
                sourceY += destination.ClipRectangle.Top - y;
                y = destination.ClipRectangle.Top;
            }

            if (height + y > destination.ClipRectangle.Bottom)
            {
                height -= height + y - destination.ClipRectangle.Bottom;
            }

            if (height > 0)
            {
                // The pointers of the original are byte indexes into the surfaces' memory.
                int sourceP = source.DataIndex + (sourceColumn * sizeof(ushort)) + ((sourceTop + sourceY) * source.Pitch);
                byte[]? destinationPixels = destination.Data;
                int destinationP = destination.DataIndex + (destinationX * sizeof(ushort)) + (destination.Pitch * y);
                BlitColumn(source.Data, source: sourceP, sourcePitch: source.Pitch, destinationMemory: destinationPixels, destination: destinationP, destinationPitch: destination.Pitch, height);
            }
        }
    }

    // PageTurnCtrl.pas:151
    public void Start(PageTurnMode mode)
    {
        _mode = mode;
        switch (_mode)
        {
            case PageTurnMode.Left:
                _radius = _halfWidth;
                _shadow = _radius * ShadowToRadius;
                _position = _width;
                break;
            case PageTurnMode.Right:
                _radius = 1;
                _shadow = _radius * ShadowToRadius;
                _position = 0;
                break;
            case PageTurnMode.Open:
                _position = 0;
                break;
            case PageTurnMode.Close:
                _position = HalfTurnDegrees;
                break;
            default:
                break;
        }
    }

    // PageTurnCtrl.pas:164
    public bool UpdateScene()
    {
        switch (_mode)
        {
            case PageTurnMode.Left:
                _shade = LeftPageShade;
                if (_position > 0)
                {
                    _position -= Speed;
                    if (_position < 0)
                    {
                        _position = 0;
                    }
                }
                else
                {
                    if ((double)_radius > 0)
                    {
                        double pi = Math.PI;
                        _radius = (float)(_radius - ((double)((double)(Speed * LeftRadiusSpeed) * 2) / pi));
                        if ((double)_radius < 1)
                        {
                            _radius = 0;
                        }

                        _shadow = _radius * ShadowToRadius;
                    }
                }

                return (double)_radius >= 1;
            case PageTurnMode.Right:
                _shade = DefaultShade;
                if ((double)_radius < _halfWidth)
                {
                    double pi = Math.PI;
                    _radius = (float)(_radius + ((double)((double)(Speed * RightRadiusSpeed) * 2) / pi));
                    if ((double)_radius > _halfWidth)
                    {
                        _radius = _halfWidth;
                    }

                    _shadow = _radius * ShadowToRadius;
                }
                else
                {
                    _position += Speed;
                    if (_position > _width)
                    {
                        _position = _width;
                    }
                }

                return _position < _width;
            case PageTurnMode.Open:
                _position += Speed;
                if (_position > HalfTurnDegrees)
                {
                    _position = HalfTurnDegrees;
                }

                return _position < HalfTurnDegrees;
            case PageTurnMode.Close:
                _position -= Speed;
                if (_position < 0)
                {
                    _position = 0;
                }

                return _position > 0;
            default:
                return false;
        }
    }

    // PageTurnCtrl.pas:215
    public void RenderLeftRightScene(int x, int y, in LockedSurface destination)
    {
        Rect sourceRectangle = default;
        if ((double)_radius >= 1)
        {
            float height = (float)((double)_shadow * _scale);
            float width = (float)((double)_radius * _scale);
            sourceRectangle.Left = _sourceX1;
            sourceRectangle.Top = _sourceY1;
            sourceRectangle.Right = _sourceX1 + _width + _position;
            sourceRectangle.Bottom = _sourceY1 + _height;
            _ = LockedSurface.BlitSurfaceDescriptionRectangleClipped(_source1, sourceRectangle: sourceRectangle, destination, x, y);
            sourceRectangle.Left = _sourceX2 + _width + _position;
            sourceRectangle.Top = _sourceY2;
            sourceRectangle.Right = (_width * SpreadPageCount) + _sourceX2;
            sourceRectangle.Bottom = _sourceY2 + _height;
            _ = LockedSurface.BlitSurfaceDescriptionRectangleClipped(_source2, sourceRectangle: sourceRectangle, destination, x + _width + _position, y);
            double pi = Math.PI;
            int originalLength = Round((double)((double)pi * _radius) * ArcFraction);
            int arcLength = Round((double)((double)pi * _radius) * ArcFraction);
            int sourceBase = _width + _position;
            float radiusFactor = (float)((double)(2 / Math.PI) * arcLength);
            int baseX = x + _width + _position;
            int span = Round(_shadow);
            int limit = _width - _position;
            float step = (float)((double)1 / _shadow);
            float cosine = 0;
            int sourceOffset = 0;
            int column = 0;
            int offset;
            float angle;
            while (sourceOffset < limit && column < span)
            {
                angle = GetInverseCosine(cosine);
                sourceOffset = arcLength - Round((double)radiusFactor * angle);
                offset = Round((double)height - ((double)Math.Sin(angle) * height));
                if (sourceOffset < limit)
                {
                    if (arcLength - sourceOffset + arcLength < limit)
                    {
                        BlitVerticalScanLine(sourceBase + sourceOffset, x + _width + _position + column, y - offset, destination, top: _height - Round(width), bottom: _height);
                    }
                    else
                    {
                        BlitVerticalScanLine(sourceBase + sourceOffset, baseX + column, y - offset, destination, top: 0, bottom: _height);
                    }
                }

                cosine = (float)((double)cosine + step);
                column += 1;
            }

            arcLength = Round((double)((double)pi * _radius) * ArcFraction);
            sourceBase = (_width * SourceStripPageCount) - _position - arcLength;
            radiusFactor = (float)((double)(2 / Math.PI) * arcLength);
            baseX = x + _width + _position;
            span = Round(_shadow);
            column = span;
            cosine = 1;
            limit = (_width * SpreadPageCount) - sourceBase;
            while (sourceOffset >= limit && column >= 0)
            {
                angle = GetInverseCosine(cosine);
                sourceOffset = -Round((double)radiusFactor * angle);
                offset = Round((double)((double)Math.Sin(angle) * height) + height);
                if (sourceOffset >= limit)
                {
                    BlitVerticalScanLine(sourceBase + sourceOffset, baseX + column, y - offset, destination, top: 0, bottom: _height);
                }

                cosine = (float)((double)cosine - step);
                column -= 1;
            }

            arcLength = Round((double)((double)((double)pi * _radius) * ArcFraction) * _shade);
            sourceBase = (_width * SourceStripPageCount) - _position - (originalLength * 2) - arcLength;
            span = Round((double)_shadow * _shade);
            baseX = x + _width + _position - span;
            height = (float)((double)((double)_shadow * _scale) * ShadowHeightFactor);
            width = (float)((double)((double)_radius * _scale) * CosineOf45Degrees);
            limit = (_width * SpreadPageCount) - sourceBase;
            sourceOffset = Round(arcLength);
            column = span;
            cosine = 0;
            step = (float)(CosineOf45Degrees / ((double)_shadow * _shade));
            if ((double)step > 1)
            {
                step = 1;
            }

            while (sourceOffset >= limit && column >= 0)
            {
                angle = GetInverseCosine(cosine);
                sourceOffset = Round((double)(arcLength * ((double)angle - ((double)pi / Quadrants))) * (Quadrants / pi));
                offset = Round((double)((double)Math.Sin(angle) * height) - width);
                if (sourceOffset >= limit)
                {
                    BlitVerticalScanLine(sourceBase + sourceOffset, baseX + column, y - offset, destination, top: 0, bottom: _height);
                }

                cosine = (float)((double)cosine + step);
                column -= 1;
            }

            baseX = x + _width + _position - (span * 2);
            sourceOffset = 0;
            column = span;
            while (sourceOffset >= limit && column >= 0 && (double)cosine > 0)
            {
                cosine = (float)((double)cosine - step);
                angle = GetInverseCosine(cosine);
                sourceOffset = -Round((double)(arcLength * (Quadrants / pi)) * ((double)angle - ((double)pi / Quadrants)));
                offset = Round((double)(1 - Math.Sin(angle)) * height);
                if (sourceOffset >= limit)
                {
                    BlitVerticalScanLine(sourceBase + sourceOffset, baseX + column, y - offset, destination, top: 0, bottom: _height);
                }

                column -= 1;
            }

            sourceRectangle.Left = _sourceX2;
            sourceRectangle.Top = _sourceY2;
            sourceRectangle.Right = _sourceX2 + _width - _position - Round(originalLength * ((double)((double)2 * _shade) + 2));
            sourceRectangle.Bottom = _sourceY2 + _height;
            if (sourceRectangle.Right > sourceRectangle.Left)
            {
                _ = LockedSurface.BlitSurfaceDescriptionRectangleClipped(_source2, sourceRectangle: sourceRectangle, destination, baseX - (sourceRectangle.Right - sourceRectangle.Left), y);
            }
        }
    }

    // PageTurnCtrl.pas:324
    public void RenderOpenCloseScene(int x, int y, in LockedSurface destination)
    {
        Rect sourceRectangle = default;
        sourceRectangle.Left = _sourceX2 + _width;
        sourceRectangle.Top = _sourceY2;
        sourceRectangle.Right = _sourceX2 + (_width * SpreadPageCount);
        sourceRectangle.Bottom = _sourceY2 + _height;
        _ = LockedSurface.BlitSurfaceDescriptionRectangleClipped(_source2, sourceRectangle: sourceRectangle, destination, x + _width, y);
        double pi = Math.PI;
        int height = Round((double)Math.Sin((double)(_position * pi) / HalfTurnDegrees) * _width);
        double mathPI = Math.PI;
        int width = Round((double)Math.Cos((double)(_position * mathPI) / HalfTurnDegrees) * _width);
        int baseX;
        float step;
        float sourceX;
        int offset;
        if (width > 0)
        {
            step = (float)((double)_width / width);
            baseX = x + _width;
            int pageWidth = _width;
            sourceX = pageWidth;
            for (int column = 0; column <= width - 1; column++)
            {
                offset = Round((double)((double)((double)column / width) * height) * _scale);
                BlitVerticalScanLine(Round(sourceX), baseX + column, y - offset, destination, top: 0, bottom: _height);
                sourceX = (float)((double)sourceX + step);
            }
        }
        else
        {
            if (width < 0)
            {
                width = -width;
                step = (float)((double)_width / width);
                baseX = x + _width;
                sourceX = _width * SourceStripPageCount;
                for (int column = 0; column <= width - 1; column++)
                {
                    offset = Round((double)((double)((double)column / width) * height) * _scale);
                    BlitVerticalScanLine(Round(sourceX), baseX - column, y - offset, destination, top: 0, bottom: _height);
                    sourceX = (float)((double)sourceX - step);
                }
            }
        }
    }

    // PageTurnCtrl.pas:387
    public Rect RenderScene(int x, int y, in LockedSurface destination, int firstSourceX, int firstSourceY, in LockedSurface firstSource, int secondSourceX, int secondSourceY, in LockedSurface secondSource)
    {
        Rect area = default;
        // An image lower than the book cuts the window and its surfaces off, and the page ends there
        // (issue 774). The size can change while the page turns, so each picture takes it again.
        _height = Math.Min(_pageHeight, Math.Min(firstSource.ClipRectangle.Bottom - firstSourceY, secondSource.ClipRectangle.Bottom - secondSourceY));
        switch (_mode)
        {
            case PageTurnMode.Left:
                _source1 = firstSource;
                _sourceX1 = firstSourceX;
                _sourceY1 = firstSourceY;
                _source2 = secondSource;
                _sourceX2 = secondSourceX;
                _sourceY2 = secondSourceY;
                RenderLeftRightScene(x, y, destination);
                area.Left = x;
                area.Right = x + (_width * SpreadPageCount);
                area.Top = y - (Round((double)_scale * _radius) + 1);
                area.Bottom = y + _height;
                break;
            case PageTurnMode.Right:
                _source1 = secondSource;
                _sourceX1 = secondSourceX;
                _sourceY1 = secondSourceY;
                _source2 = firstSource;
                _sourceX2 = firstSourceX;
                _sourceY2 = firstSourceY;
                RenderLeftRightScene(x, y, destination);
                area.Left = x;
                area.Right = x + (_width * SpreadPageCount);
                area.Top = y - (Round((double)_scale * _radius) + 1);
                area.Bottom = y + _height;
                break;
            case PageTurnMode.Open:
                _source1 = firstSource;
                _sourceX1 = firstSourceX;
                _sourceY1 = firstSourceY;
                _source2 = secondSource;
                _sourceX2 = secondSourceX;
                _sourceY2 = secondSourceY;
                RenderOpenCloseScene(x, y, destination);
                area.Left = x;
                area.Right = x + (_width * SpreadPageCount);
                double pi = Math.PI;
                double openPageSine = Math.Sin((double)(_position * pi) / HalfTurnDegrees);
                area.Top = y - Round((double)((double)((double)openPageSine * _scale) * _width) + 1);
                area.Bottom = y + _height;
                break;
            case PageTurnMode.Close:
                _source1 = secondSource;
                _sourceX1 = secondSourceX;
                _sourceY1 = secondSourceY;
                _source2 = firstSource;
                _sourceX2 = firstSourceX;
                _sourceY2 = firstSourceY;
                RenderOpenCloseScene(x, y, destination);
                area.Left = x;
                area.Right = x + (_width * SpreadPageCount);
                double mathPI = Math.PI;
                double closePageSine = Math.Sin((double)(_position * mathPI) / HalfTurnDegrees);
                area.Top = y - Round((double)((double)((double)closePageSine * _scale) * _width) + 1);
                area.Bottom = y + _height;
                break;
            default:
                break;
        }

        return area;
    }

    // PageTurnCtrl.pas BltColumn at 5580ACC8. Height is unsigned, so a count of 0 still copies one pixel.
    // BlitVerticalScanLine is the only caller. It calls this only when height is positive (PageTurnControl.cs:107, PageTurnCtrl.pas:160).
    // The pair loop and the trailing pixel write the same words. One copy site is what the layout census allows.
    // Internal so a test can pass height 0 and record the routine. The zero case is not a frame the game draws.
    internal static void BlitColumn(ReadOnlySpan<byte> sourceMemory, int source, int sourcePitch, Span<byte> destinationMemory, int destination, int destinationPitch, int height)
    {
        uint count = (uint)height;
        if (count == 0)
        {
            count = 1;
        }

        do
        {
            ushort pixel = MemoryMarshal.Read<ushort>(sourceMemory.Slice(source, length: sizeof(ushort)));
            MemoryMarshal.Write(destinationMemory.Slice(destination, length: sizeof(ushort)), value: in pixel);
            source += sourcePitch;
            destination += destinationPitch;
            count--;
        }
        while (count != 0);
    }
}
