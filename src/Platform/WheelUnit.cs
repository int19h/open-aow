namespace Aow.Platform;

/// <summary>
/// What the number 1 of a wheel event of SDL means on one system. An event has no mark for a trackpad,
/// so its numbers tell: a wheel with notches gives whole parts of a notch, and two fingers give
/// fractions of them.
/// </summary>
/// <param name="Points">How far two fingers go on a trackpad for one unit, in points of the display.</param>
/// <param name="NotchParts">The number of parts of a notch that a wheel can report one by one. It is 0 where the numbers of a wheel and a trackpad look alike, and then every event counts as a trackpad.</param>
public readonly record struct WheelUnit(float Points, int NotchParts)
{
    /// <summary>
    /// The pixels of the image that the map moves for one notch: three hexes, a fifth of the smallest image.
    /// A web browser moves a page by about as much. It is even, so no half of a pair of pixels stays behind.
    /// </summary>
    public const int NotchDistance = 96;

    // Above the error of a float for a third of a notch, below the 1 in 120 that Windows can report.
    private const float NotchTolerance = 0.001f;

    /// <summary>The unit of a video driver of SDL 3.5.0, from its source. docs/specs/platform.md section 3 has the table.</summary>
    public static WheelUnit Of(string? videoDriver) => videoDriver switch
    {
        // SDL_cocoamouse.m multiplies the points of a trackpad by 0.1. A wheel gives whole lines.
        "cocoa" => new(Points: 10, NotchParts: 1),
        // SDL_uikitevents.m passes the number of GCMouse on, and Apple names no unit for it.
        "uikit" => new(Points: 10, NotchParts: 0),
        // SDL_waylandevents.c divides the points of a trackpad by 10 and the parts of a notch by 120.
        "wayland" => new(Points: 10, NotchParts: 120),
        // SDL_x11xinput2.c divides by the increment of the device: 15 for a trackpad and 120 for a wheel with libinput.
        "x11" => new(Points: 15, NotchParts: 120),
        // Android scrolls its own views by 64 points for one unit of AXIS_VSCROLL.
        "android" => new(Points: 64, NotchParts: 1),
        // SDL_windowsevents.c divides by WHEEL_DELTA. Windows turns the way of two fingers into the same number,
        // for programs that move three lines, about 100 points, for each WHEEL_DELTA.
        _ => new(Points: 100, NotchParts: 1),
    };

    /// <summary>True for a number that a wheel with notches gives, 0 too.</summary>
    public bool IsOfNotches(float amount)
    {
        float parts = amount * NotchParts;
        return NotchParts > 0 && MathF.Abs(parts - MathF.Round(parts)) < NotchTolerance;
    }
}
