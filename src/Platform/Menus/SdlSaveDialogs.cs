using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Aow.Game.UI.Commands;
using Aow.Rtl;
using SDL;
using static SDL.SDL3;

namespace Aow.Platform.Menus;

/// <summary>The file dialogs of the system for the saves, through SDL.</summary>
internal sealed unsafe class SdlSaveDialogs(SDL_Window* window) : ISaveFileDialogs
{
    private string _folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public void ChooseFile(IReadOnlyList<string> extensions, Action<SaveFileAnswer> answer)
        => Show(extensions, folder: null, answer: answer, isSave: false);

    public void PutFile(string path, Action<SaveFileAnswer> answer)
        => Show([Path.GetExtension(path)], folder: Path.Combine(_folder, Path.GetFileName(path)), isSave: true, answer: picked => answer(picked is SaveFileAnswer.Chosen chosen ? Move(path, target: chosen.Path) : picked));

    private SaveFileAnswer Move(string path, string target)
    {
        try
        {
            target = WithExtension(target, extension: Path.GetExtension(path));
            // On one volume the finished file takes the place of the old one in one step.
            File.Move(path, destFileName: target, overwrite: true);
            _folder = Path.GetDirectoryName(target) ?? _folder;
            return new SaveFileAnswer.Chosen(target);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: "SdlSaveDialogs.Move");
            return new SaveFileAnswer.Failed(target);
        }
    }

    /// <summary>The name with the extension of a save, so that Open finds it. The player agreed only to replace the name as it was.</summary>
    internal static string WithExtension(string target, string extension)
        => Path.GetExtension(target).Equals(extension, comparisonType: StringComparison.OrdinalIgnoreCase) || File.Exists(target + extension)
            ? target
            : target + extension;

    /// <summary>What the callback of one dialog needs. SDL reads the filter until it gives the answer.</summary>
    private sealed class Question(nint name, nint pattern, SDL_DialogFileFilter* filter, Action<SaveFileAnswer> answer)
    {
        public Action<SaveFileAnswer> Answer { get; } = answer;

        public void Free()
        {
            Marshal.FreeCoTaskMem(name);
            Marshal.FreeCoTaskMem(pattern);
            NativeMemory.Free(filter);
        }
    }

    private void Show(IReadOnlyList<string> extensions, string? folder, bool isSave, Action<SaveFileAnswer> answer)
    {
        nint name = Marshal.StringToCoTaskMemUTF8("Age of Wonders");
        nint pattern = Marshal.StringToCoTaskMemUTF8(string.Join(';', values: extensions.Select(extension => extension.TrimStart('.'))));
        SDL_DialogFileFilter* filter = (SDL_DialogFileFilter*)NativeMemory.Alloc((nuint)sizeof(SDL_DialogFileFilter));
        *filter = new SDL_DialogFileFilter { name = (byte*)name, pattern = (byte*)pattern };
        nint handle = GCHandle.ToIntPtr(GCHandle.Alloc(new Question(name, pattern, filter, answer)));
        if (isSave)
        {
            SDL_ShowSaveFileDialog(&TakeAnswer, userdata: handle, window: window, filters: filter, nfilters: 1, default_location: folder);
        }
        else
        {
            SDL_ShowOpenFileDialog(&TakeAnswer, userdata: handle, window: window, filters: filter, nfilters: 1, default_location: folder, allow_many: false);
        }
    }

    // No list is an error, and an empty list is Cancel. An exception cannot pass SDL.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void TakeAnswer(nint userdata, byte** files, int filter)
    {
        try
        {
            GCHandle handle = GCHandle.FromIntPtr(userdata);
            Question question = (Question)handle.Target!;
            handle.Free();
            string? error = files is null ? SDL_GetError() : null;
            string? path = files is null ? null : Marshal.PtrToStringUTF8((nint)files[0]);
            question.Free();
            if (error is not null)
            {
                HostLog.Warning(RtlHost.Logger, text: $"SDL: file dialog: {error}");
            }

            question.Answer(error is not null ? new SaveFileAnswer.Failed("") : path is null ? new SaveFileAnswer.Cancelled() : new SaveFileAnswer.Chosen(path));
        }
        catch (Exception error)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: "SdlSaveDialogs.TakeAnswer");
        }
    }
}
