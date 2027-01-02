using System.Runtime.InteropServices;
using Aow.Game.UI.Commands;
using Aow.Rtl;
using ObjCRuntime;
using static SDL.SDL3;

namespace Aow.Ios;

/// <summary>
/// The files that the player opens with the game in the Files app or in another app (docs/specs/platform.md section 3.2). SDL
/// makes a plain path of the address, and the right to read a file of another folder belongs to the address. So the game
/// takes the address before SDL does. Without the class of SDL its own event brings the path.
/// </summary>
internal static unsafe class SceneFiles
{
    private static readonly Lock s_gate = new();
    private static Action<string>? s_open;
    private static NSUrl? s_waiting;
    private static Task s_reading = Task.CompletedTask;

    /// <summary>Takes the files from here on. SDL has the file of the start soon after it started.</summary>
    public static void Attach()
    {
        // The first call loads the framework, and the class is there after it.
        _ = SDL_GetVersion();
        nint type = Class.GetHandle("SDLUIKitSceneDelegate");
        if (type != 0)
        {
            _ = ReplaceMethod(type, selector: Selector.GetHandle("handleURL:"), implementation: (nint)(delegate* unmanaged<nint, nint, nint, void>)&TakeAddress, types: "v@:@");
        }
    }

    /// <summary>Gives the files to the game. The last file that came before waits for this.</summary>
    public static void Start(Action<string> open)
    {
        NSUrl? waiting;
        lock (s_gate)
        {
            s_open = open;
            waiting = s_waiting;
            s_waiting = null;
        }

        if (waiting is not null)
        {
            Take(waiting);
        }
    }

    private static void Take(NSUrl url)
    {
        lock (s_gate)
        {
            if (s_open is not { } open)
            {
                s_waiting = url;
                return;
            }

            // A large file of a cloud service takes time. The files keep their order, so the last one wins. A file that did
            // not read goes to the game too, which then says so.
            s_reading = s_reading.ContinueWith(
                _ => open(DocumentDialogs.ReadScoped(url) is SaveFileAnswer.Chosen chosen ? chosen.Path : url.Path ?? ""),
                scheduler: TaskScheduler.Default);
        }
    }

    // An exception cannot pass Objective-C.
    [UnmanagedCallersOnly]
    private static void TakeAddress(nint self, nint selector, nint address)
    {
        try
        {
            if (Runtime.GetNSObject<NSUrl>(address) is { } url)
            {
                Take(url);
            }
        }
        catch (Exception error)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: "SceneFiles.TakeAddress");
        }
    }

    [DllImport(Constants.ObjectiveCLibrary, EntryPoint = "class_replaceMethod")]
    private static extern nint ReplaceMethod(nint type, nint selector, nint implementation, [MarshalAs(UnmanagedType.LPUTF8Str)] string types);
}
