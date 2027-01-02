using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Aow.Platform;

/// <summary>
/// The console of a console program. The manifest (src/Aow/app.manifest) tells Windows 11 24H2 and later to open none for a
/// double click. An older Windows opens one, and this lets go of it.
/// </summary>
[SupportedOSPlatform("windows")]
internal static unsafe class WindowsConsole
{
    private const uint DiskFile = 1;
    private const uint Pipe = 3;
    private const int InputHandle = -10;
    private const int OutputHandle = -11;
    private const int ErrorHandle = -12;

    /// <summary>Lets go of a console that no other process uses, and tells whether one stays.</summary>
    public static bool KeepsConsole()
    {
        uint process;
        uint count = GetConsoleProcessList(&process, count: 1);
        if (count != 1)
        {
            return count != 0;
        }

        // Output that goes to a file or to another program stays.
        bool isInput = IsConsole(InputHandle), isOutput = IsConsole(OutputHandle), isError = IsConsole(ErrorHandle);
        _ = FreeConsole();
        Close(InputHandle, isConsole: isInput);
        Close(OutputHandle, isConsole: isOutput);
        Close(ErrorHandle, isConsole: isError);
        return false;
    }

    /// <summary>Whether the output or the error output goes to a file or to another program. The null device has no reader.</summary>
    public static bool HasOutput() => IsOpen(OutputHandle) || IsOpen(ErrorHandle);

    /// <summary>A message box of Windows, which needs no library of the game.</summary>
    public static void ShowError(string title, string text) => _ = MessageBox(window: 0, text: text, caption: title, type: 0x0001_0010);

    private static bool IsConsole(int kind)
    {
        uint mode;
        return GetConsoleMode(GetStdHandle(kind), mode: &mode);
    }

    private static void Close(int kind, bool isConsole)
    {
        if (isConsole)
        {
            _ = SetStdHandle(kind, handle: 0);
        }
    }

    private static bool IsOpen(int kind) => GetStdHandle(kind) is not (0 or -1) and var handle && GetFileType(handle) is DiskFile or Pipe;

    [DllImport("kernel32.dll")]
    private static extern uint GetConsoleProcessList(uint* processes, uint count);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool FreeConsole();

    [DllImport("kernel32.dll")]
    private static extern nint GetStdHandle(int kind);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetStdHandle(int kind, nint handle);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(nint handle, uint* mode);

    [DllImport("kernel32.dll")]
    private static extern uint GetFileType(nint handle);

    [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(nint window, string text, string caption, uint type);
}
