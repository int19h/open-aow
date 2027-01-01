
using Aow.Rtl;

namespace Aow.Graphics;

public static partial class Blit
{
    public static void DrawLine16(int startX, int startY, int endX, int endY, int skip, ushort color, SurfaceView destination)
    {
        Rect clip = destination.Clip;
        if (endX < startX)
        {
            (startX, endX) = (endX, startX);
            (startY, endY) = (endY, startY);
        }
        int deltaX = endX - startX, deltaY = Math.Abs(endY - startY), sign = endY >= startY ? 1 : -1;
        bool steep = deltaY >= deltaX;
        int major = steep ? deltaY : deltaX, minor = steep ? deltaX : deltaY, error = (2 * minor) - major, count = 0, x = startX, y = startY;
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
