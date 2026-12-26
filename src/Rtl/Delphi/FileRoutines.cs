using static Aow.Rtl.DelphiDateTime;
using static Aow.Rtl.RtlHost;

namespace Aow.Rtl;

public static class DelphiFiles
{
    public const int FileAttributeReadOnly = 1, FileAttributeHidden = 2, FileAttributeDirectory = 16, FileAttributeAnyFile = 63;

    public static int FileAge(string name) => Files.LastWriteTime(name) is { } time ? FileDate(time) : -1;
}
