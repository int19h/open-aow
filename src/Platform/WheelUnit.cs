namespace Aow.Platform;

/// <summary>What the number of a wheel event says about its device, from the least to the most like a wheel.</summary>
public enum WheelStep
{
    /// <summary>A fraction that no wheel gives: two fingers on a trackpad.</summary>
    Fingers,

    /// <summary>A part of a notch that fingers give too.</summary>
    Unclear,

    /// <summary>Whole notches, or a part of one that fingers almost never give. One of them alone proves nothing.</summary>
    Notch,
}

/// <summary>
/// What the number 1 of a wheel event of SDL means on one system. An event has no mark for a trackpad,
/// so its numbers tell.
/// </summary>
/// <param name="Points">How far two fingers go on a trackpad for one unit, in points of the display.</param>
/// <param name="NotchParts">The parts of a notch that a wheel reports and that fingers almost never give: 1 for whole notches only. It is 0 where the numbers of a wheel and of fingers look alike, and then every event is of fingers.</param>
/// <param name="HasServerTime">An event can have the time of the X server, in milliseconds instead of nanoseconds.</param>
public readonly record struct WheelUnit(float Points, int NotchParts, bool HasServerTime = false)
{
    /// <summary>
    /// The pixels of the image that the map moves for one notch: three hexes, a fifth of the smallest image.
    /// A web browser moves a page by about as much. It is even, so no half of a pair of pixels stays behind.
    /// </summary>
    public const int NotchDistance = 96;

    // More than the error of a float, and less than the steps of 1/256 point of Wayland show.
    private const float NotchTolerance = 0.001f;

    /// <summary>
    /// The unit of a video driver, from the source of SDL at ea7a2da, the revision of the package. Null for
    /// a driver that is not known. docs/specs/platform.md section 3 has the table.
    /// </summary>
    public static WheelUnit? Find(string? videoDriver) => videoDriver switch
    {
        // SDL_cocoamouse.m multiplies the points of a trackpad by 0.1. A wheel gives whole lines.
        "cocoa" => new(Points: 10, NotchParts: 1),
        // SDL_uikitevents.m passes the number of GCMouse on, and Apple names no unit for it.
        "uikit" => new(Points: 10, NotchParts: 0),
        // SDL_waylandevents.c divides the points of a trackpad by 10 and the parts of a notch by 120. A wheel
        // with fine steps gives eighths of a notch.
        "wayland" => new(Points: 10, NotchParts: 8),
        // SDL_x11xinput2.c divides by the increment that the driver of the device names, and passes the time
        // of the X server on as if it was nanoseconds. Xwayland names 10 points and libinput 15 for a trackpad.
        "x11" => new(Points: 10, NotchParts: 8, HasServerTime: true),
        // Android scrolls its own views by 64 points for one unit of AXIS_VSCROLL.
        "android" => new(Points: 64, NotchParts: 1),
        // SDL_windowsevents.c divides by WHEEL_DELTA. Windows turns the way of two fingers into the same number,
        // for programs that move three lines, about 100 points, for each WHEEL_DELTA.
        "windows" => new(Points: 100, NotchParts: 1),
        _ => null,
    };

    /// <summary>For a driver that is not known. The map goes a short way, so a wrong guess makes it slow and never makes it jump.</summary>
    public static WheelUnit Unknown { get; } = new(Points: 10, NotchParts: 1);

    /// <summary>The time of a wheel event in milliseconds. Only the time between two events has a meaning.</summary>
    /// <param name="eventTime">The time in the event.</param>
    // The X server counts in 32 bits. On X11 a wheel that comes as a button has the nanoseconds of SDL, and
    // they are above that number a few seconds after the start.
    public ulong Milliseconds(ulong eventTime) => HasServerTime && eventTime <= uint.MaxValue ? eventTime : eventTime / 1_000_000;

    /// <summary>What the amount on one axis says. No amount counts as whole notches, so the other axis decides.</summary>
    public WheelStep StepOf(float amount)
    {
        float parts = amount * NotchParts;
        float wholeParts = MathF.Round(parts);
        return NotchParts == 0 || MathF.Abs(parts - wholeParts) >= NotchTolerance
            ? WheelStep.Fingers
            // Fingers that go by whole points give a half, and no other part of a notch.
            : wholeParts % NotchParts != 0 && wholeParts % (NotchParts / 2f) == 0
                ? WheelStep.Unclear
                : WheelStep.Notch;
    }
}
