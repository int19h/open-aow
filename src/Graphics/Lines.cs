
using Aow.Rtl;

namespace Aow.Graphics;

public static partial class Blit
{
    public static void DrawLine16(int x1, int y1, int x2, int y2, int skip, ushort color, SurfaceView destination)
    {
        Rect clip = destination.Clip;
        if (x2 < x1)
        {
            (x1, x2) = (x2, x1);
            (y1, y2) = (y2, y1);
        }
        int deltaX = x2 - x1, deltaY = Math.Abs(y2 - y1), sign = y2 >= y1 ? 1 : -1;
        bool steep = deltaY >= deltaX;
        int major = steep ? deltaY : deltaX, minor = steep ? deltaX : deltaY, error = (2 * minor) - major, count = 0, x = x1, y = y1;
        for (int step = 0; step <= major; step++)
        {
            if (count == 0)
            {
                if (Visible(x, y, clip))
                {
                    destination.UInt16((y * destination.Pitch) + (x * 2), value: color);
                }

                count = skip;
            }
            else
            {
                count--;
            }

            if (error >= 0)
            {
                if (steep)
                {
                    x++;
                }
                else
                {
                    y += sign;
                }

                error += 2 * (minor - major);
            }
            else
            {
                error += 2 * minor;
            }

            if (steep)
            {
                y += sign;
            }
            else
            {
                x++;
            }
        }
    }
}
