using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Aow.Game.Tests;

/// <summary>
/// A folder or a file that this process is not allowed to read: a rule of Windows, or the mode on the other systems.
/// A privileged process on Linux or macOS reads it all the same, and <see cref="IsEffective"/> is false then.
/// </summary>
internal sealed class RefusedPath : IDisposable
{
    private readonly string _path;
    private readonly UnixFileMode _mode;

    public RefusedPath(string path, UnixFileMode mode = UnixFileMode.None)
    {
        _path = path;
        if (OperatingSystem.IsWindows())
        {
            SetRule(AccessControlModification.Add);
        }
        else
        {
            _mode = File.GetUnixFileMode(path);
            File.SetUnixFileMode(path, mode: mode);
        }
    }

    public static bool IsEffective => OperatingSystem.IsWindows() || !Environment.IsPrivilegedProcess;

    public void Dispose()
    {
        if (OperatingSystem.IsWindows())
        {
            SetRule(AccessControlModification.RemoveSpecific);
        }
        else
        {
            File.SetUnixFileMode(_path, mode: _mode);
        }
    }

    [SupportedOSPlatform("windows")]
    private void SetRule(AccessControlModification change)
    {
        FileSystemAccessRule rule = new(WindowsIdentity.GetCurrent().User!, fileSystemRights: FileSystemRights.ReadData, type: AccessControlType.Deny);
        if (Directory.Exists(_path))
        {
            DirectoryInfo folder = new(_path);
            DirectorySecurity security = folder.GetAccessControl();
            _ = security.ModifyAccessRule(change, rule: rule, modified: out _);
            folder.SetAccessControl(security);
        }
        else
        {
            FileInfo file = new(_path);
            FileSecurity security = file.GetAccessControl();
            _ = security.ModifyAccessRule(change, rule: rule, modified: out _);
            file.SetAccessControl(security);
        }
    }
}
