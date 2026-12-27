namespace Aow.Game.Draw;

/// <summary>
/// The answer of <see cref="Surface.Lock()"/>. A ready answer carries the locked surface.
/// A failed answer carries the graphics code and no surface.
/// The answer is a struct so a lock allocates nothing. A film frame locks its picture and
/// <c>FilmPlayerTests.AFrameMakesNoGarbage</c> requires that frame to allocate nothing.
/// </summary>
public readonly struct SurfaceLock
{
    private SurfaceLock(bool isReady, LockedSurface surface, GraphicsResult code)
    {
        IsReady = isReady;
        Surface = surface;
        Code = code;
    }

    public static SurfaceLock NotSupported => Failed(GraphicsResult.NotSupported);

    public static SurfaceLock Ready(LockedSurface surface) => new(isReady: true, surface: surface, code: GraphicsResult.Ok);

    public static SurfaceLock Failed(GraphicsResult code) => new(isReady: false, surface: default, code: code);

    public bool IsReady { get; }

    /// <summary>The locked surface. A failed lock leaves the default descriptor.</summary>
    public LockedSurface Surface { get; }

    private GraphicsResult Code { get; }

    /// <summary>Ok when the surface is ready. The failure code otherwise.</summary>
    public GraphicsResult Result => IsReady ? GraphicsResult.Ok : Code;

    /// <summary>The locked surface, or a default descriptor when the lock failed.</summary>
    public LockedSurface SurfaceOrDefault => Surface;
}
