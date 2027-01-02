using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Aow.Platform.Import;

/// <summary>
/// The dialogs of the system through SDL. On Linux SDL asks the file chooser portal first, so they also work in a Flatpak. The
/// window thread has to take the events of SDL while a dialog is open.
/// </summary>
internal sealed unsafe class SdlFileDialogs(SDL_Window* window) : IFileDialogs
{
    public Task<string?> ChooseAsync(bool folder)
    {
        TaskCompletionSource<string?> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        nint handle = GCHandle.ToIntPtr(GCHandle.Alloc(answer));
        if (folder)
        {
            SDL_ShowOpenFolderDialog(&TakeAnswer, userdata: handle, window: window, default_location: (byte*)null, allow_many: false);
        }
        else
        {
            // No filter, because the import names a file that it cannot use.
            SDL_ShowOpenFileDialog(&TakeAnswer, userdata: handle, window: window, filters: null, nfilters: 0, default_location: (byte*)null, allow_many: false);
        }

        return answer.Task;
    }

    // SDL calls it once for each dialog, on a thread of its own on some systems. No list is an error, and an empty list is Cancel.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void TakeAnswer(nint userdata, byte** files, int filter)
    {
        GCHandle handle = GCHandle.FromIntPtr(userdata);
        TaskCompletionSource<string?> answer = (TaskCompletionSource<string?>)handle.Target!;
        handle.Free();
        if (files is null)
        {
            answer.SetException(new InvalidOperationException($"SDL: {SDL_GetError()}"));
        }
        else
        {
            answer.SetResult(Marshal.PtrToStringUTF8((nint)files[0]));
        }
    }
}
