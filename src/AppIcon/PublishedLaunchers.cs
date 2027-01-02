using System.Diagnostics;
using System.Text;

namespace Aow.AppIcon;

/// <summary>
/// The macOS application bundle and the Linux desktop entry written after publish.
/// </summary>
internal static class PublishedLaunchers
{
    public static void Integrate(string publishDirectory, string runtimeIdentifier, string iconDirectory, string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(publishDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(runtimeIdentifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(iconDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        if (runtimeIdentifier.StartsWith("osx", comparisonType: StringComparison.Ordinal))
        {
            WriteMacBundle(
                publishDirectory,
                iconDirectory,
                shortVersion: ApplicationIdentity.ShortBundleVersion(version),
                bundleVersion: ApplicationIdentity.BundleVersion(version));
        }
        else if (runtimeIdentifier.StartsWith("linux", comparisonType: StringComparison.Ordinal))
        {
            WriteLinux(publishDirectory, iconDirectory);
        }
        else
        {
            throw new ArgumentException($"Runtime {runtimeIdentifier} has no launcher integration.", paramName: nameof(runtimeIdentifier));
        }
    }

    public static string InfoPlist(string shortVersion, string bundleVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(shortVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(bundleVersion);
        string icon = Xml(ApplicationIdentity.MacIconName);
        string executable = Xml(ApplicationIdentity.ExecutableName);
        string name = Xml(ApplicationIdentity.Name);
        string identifier = Xml(ApplicationIdentity.Id);
        string shortText = Xml(shortVersion);
        string bundleText = Xml(bundleVersion);
        return string.Join('\n', values:
        [
            """<?xml version="1.0" encoding="UTF-8"?>""",
            """<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">""",
            """<plist version="1.0">""",
            "<dict>",
            Key("CFBundleName"),
            Text(name),
            Key("CFBundleDisplayName"),
            Text(name),
            Key("CFBundleIdentifier"),
            Text(identifier),
            Key("CFBundleShortVersionString"),
            Text(shortText),
            Key("CFBundleVersion"),
            Text(bundleText),
            Key("CFBundleExecutable"),
            Text(executable),
            Key("CFBundleIconFile"),
            Text(icon),
            Key("CFBundlePackageType"),
            Text("APPL"),
            Key("CFBundleInfoDictionaryVersion"),
            Text("6.0"),
            Key("LSMinimumSystemVersion"),
            Text(Xml(ApplicationIdentity.MinimumMacOsVersion)),
            Key("NSHighResolutionCapable"),
            "<true/>",
            GameFileType.PlistEntries(ApplicationIdentity.MacDocumentIconName),
            "</dict>",
            "</plist>",
            "",
        ]);
    }

    // The file manager puts the file that the player opens in the place of the last word.
    private const string DesktopCommand = $"Exec={ApplicationIdentity.ExecutableName} %f";

    public static string DesktopEntry()
        => string.Join('\n', values:
        [
            "[Desktop Entry]",
            "Type=Application",
            $"Name={ApplicationIdentity.Name}",
            "Comment=A source port of Age of Wonders",
            DesktopCommand,
            $"MimeType={string.Concat(GameFileType.All.Select(static type => type.MimeType + ";"))}",
            $"Icon={ApplicationIdentity.Id}",
            $"StartupWMClass={ApplicationIdentity.Id}",
            "Categories=Game;",
            "Terminal=false",
            "",
        ]);

    public static string LinuxInstallCommands()
        => string.Join('\n', values:
        [
            $$"""
            data="${XDG_DATA_HOME:-$HOME/.local/share}"
            install -d "$data/applications" "$data/icons" "$data/mime/packages"
            exec_path="$(pwd)/{{ApplicationIdentity.ExecutableName}}"
            escaped=$(printf '%s' "$exec_path" | sed 's/[\\"$`]/\\&/g')
            dest="$data/applications/{{ApplicationIdentity.Id}}.desktop"
            : > "$dest"
            while IFS= read -r line
            do
              if [ "$line" = "{{DesktopCommand}}" ]
              then
                printf 'Exec="%s" %%f\n' "$escaped" >> "$dest"
              else
                printf '%s\n' "$line" >> "$dest"
              fi
            done < {{ApplicationIdentity.Id}}.desktop
            cp -a icons/hicolor/. "$data/icons/hicolor/"
            cp {{ApplicationIdentity.MimePackageFile}} "$data/mime/packages/"
            if command -v update-mime-database >/dev/null 2>&1
            then
              update-mime-database "$data/mime"
            fi
            if command -v update-desktop-database >/dev/null 2>&1
            then
              update-desktop-database "$data/applications"
            fi
            """,
        ]);

    public static string LinuxInstallNote()
        => string.Join('\n', values:
        [
            "Linux launcher files for OpenAoW",
            "",
            $"{ApplicationIdentity.Id}.desktop is the desktop entry. StartupWMClass and the icon",
            $"name are {ApplicationIdentity.Id}, the same id the game passes to SDL as SDL_APP_ID.",
            "",
            "icons/hicolor holds the icon at the usual sizes, and the icon of the saves and maps.",
            $"{ApplicationIdentity.MimePackageFile} names the types of these files, so that the file manager",
            "opens them with the game.",
            "",
            "Install for the current user from this directory. The commands use XDG_DATA_HOME",
            "when it is set, and .local/share under the home directory when it is not.",
            "A path with a space or an ampersand stays one argument.",
            "",
            LinuxInstallCommands(),
            "",
            $"Exec then points at the {ApplicationIdentity.ExecutableName} binary in this directory. After a move of",
            "the directory, run the commands again from the new place. The last command refreshes",
            "the application menu when desktop-file-utils is installed.",
            "",
        ]);

    private static void WriteMacBundle(string publishDirectory, string iconDirectory, string shortVersion, string bundleVersion)
    {
        RequireDistinctBundleName();
        RequireExecutable(publishDirectory);
        byte[] icon = AppleIcon.FromDirectory(Path.Combine(iconDirectory, ApplicationIdentity.MacIconDirectory));
        byte[] documentIcon = AppleIcon.FromDirectory(Path.Combine(iconDirectory, ApplicationIdentity.DocumentIconDirectory));
        string bundle = Path.Combine(publishDirectory, $"{ApplicationIdentity.Name}.app");
        RefuseLink(bundle);
        string publishFull = Path.GetFullPath(publishDirectory);
        string outside = Path.GetDirectoryName(publishFull)
            ?? throw new IOException($"The publish directory {publishDirectory} has no parent.");

        // Beside the publish directory, so the copy does not walk into its own staging folder.
        string staging = Path.Combine(outside, ".openaow-bundle-" + Guid.NewGuid().ToString("N"));
        try
        {
            string macOs = Path.Combine(staging, "Contents", "MacOS");
            string resources = Path.Combine(staging, "Contents", "Resources");
            _ = Directory.CreateDirectory(macOs);
            _ = Directory.CreateDirectory(resources);
            CopyTree(publishDirectory, destination: macOs);
            if (OperatingSystem.IsMacOS())
            {
                OrganizeMacPayload(macOs, resources);
            }
            File.WriteAllBytes(Path.Combine(resources, ApplicationIdentity.MacIconFile), bytes: icon);
            File.WriteAllBytes(Path.Combine(resources, $"{ApplicationIdentity.MacDocumentIconName}.icns"), bytes: documentIcon);
            File.WriteAllText(
                Path.Combine(staging, "Contents", "Info.plist"),
                contents: InfoPlist(shortVersion, bundleVersion: bundleVersion),
                encoding: s_utf8);
            VerifyMac(staging, shortVersion, bundleVersion: bundleVersion);
            SwapBundle(staging, bundle);
        }
        finally
        {
            DeleteTree(staging);
        }
    }

    private static void OrganizeMacPayload(string macOs, string resources)
    {
        // .NET looks beside its app host. Keep those paths as relative links while
        // placing native libraries and managed resources in their bundle locations.
        string contents = Path.GetDirectoryName(macOs)!;
        string frameworks = Path.Combine(contents, "Frameworks");
        string managed = Path.Combine(resources, "Runtime");
        _ = Directory.CreateDirectory(frameworks);
        _ = Directory.CreateDirectory(managed);
        foreach (string entry in Directory.GetFileSystemEntries(macOs))
        {
            string name = Path.GetFileName(entry);
            if (name is ApplicationIdentity.ExecutableName or "createdump")
            {
                continue;
            }

            string directory = name.EndsWith(".dylib", comparisonType: StringComparison.Ordinal) ? frameworks : managed;
            string destination = Path.Combine(directory, name);
            string link = Path.GetRelativePath(macOs, path: destination);
            if (Directory.Exists(entry))
            {
                Directory.Move(entry, destDirName: destination);
                _ = Directory.CreateSymbolicLink(entry, pathToTarget: link);
            }
            else
            {
                File.Move(entry, destFileName: destination);
                _ = File.CreateSymbolicLink(entry, pathToTarget: link);
                if (directory == frameworks)
                {
                    _ = File.CreateSymbolicLink(
                        Path.Combine(managed, name),
                        pathToTarget: Path.GetRelativePath(managed, path: destination));
                }
            }
        }

        // CoreCLR resolves its own location before looking for these two files.
        string coreLibrary = Path.Combine(managed, "System.Private.CoreLib.dll");
        if (File.Exists(coreLibrary))
        {
            _ = File.CreateSymbolicLink(
                Path.Combine(frameworks, "System.Private.CoreLib.dll"),
                pathToTarget: Path.GetRelativePath(frameworks, path: coreLibrary));
        }

        string dumpHelper = Path.Combine(macOs, "createdump");
        if (File.Exists(dumpHelper))
        {
            _ = File.CreateSymbolicLink(
                Path.Combine(frameworks, "createdump"),
                pathToTarget: Path.GetRelativePath(frameworks, path: dumpHelper));
        }
    }

    private static void WriteLinux(string publishDirectory, string iconDirectory)
    {
        string documentIcons = Path.Combine(iconDirectory, ApplicationIdentity.DocumentIconDirectory);
        RequireIconSet(iconDirectory);
        RequireIconSet(documentIcons);
        RequireExecutable(publishDirectory);
        File.WriteAllText(Path.Combine(publishDirectory, $"{ApplicationIdentity.Id}.desktop"), contents: DesktopEntry(), encoding: s_utf8);
        File.WriteAllText(Path.Combine(publishDirectory, "README-linux.txt"), contents: LinuxInstallNote(), encoding: s_utf8);
        File.WriteAllText(Path.Combine(publishDirectory, ApplicationIdentity.MimePackageFile), contents: GameFileType.MimePackage(), encoding: s_utf8);
        foreach (int edge in ApplicationIdentity.IconEdges)
        {
            CopyIcon(iconDirectory, edge, context: "apps", name: ApplicationIdentity.Id);
            CopyIcon(documentIcons, edge, context: "mimetypes", name: ApplicationIdentity.DocumentIconName);
        }

        VerifyLinux(publishDirectory);

        void CopyIcon(string from, int edge, string context, string name)
        {
            string destination = Path.Combine(publishDirectory, "icons", "hicolor", $"{edge}x{edge}", context);
            _ = Directory.CreateDirectory(destination);
            File.Copy(Path.Combine(from, $"{edge}.png"), destFileName: Path.Combine(destination, $"{name}.png"), overwrite: true);
        }
    }

    private static void VerifyMac(string bundle, string shortVersion, string bundleVersion)
    {
        string plistPath = Path.Combine(bundle, "Contents", "Info.plist");
        string plist = File.ReadAllText(plistPath);
        if (plist != InfoPlist(shortVersion, bundleVersion: bundleVersion))
        {
            throw new InvalidDataException("The macOS Info.plist does not match the bundle text.");
        }

        string executable = Path.Combine(bundle, "Contents", "MacOS", ApplicationIdentity.ExecutableName);
        if (!File.Exists(executable))
        {
            throw new FileNotFoundException("The macOS bundle is missing the game executable.", fileName: executable);
        }

        foreach (string name in new[] { ApplicationIdentity.MacIconFile, $"{ApplicationIdentity.MacDocumentIconName}.icns" })
        {
            byte[] icns = File.ReadAllBytes(Path.Combine(bundle, "Contents", "Resources", name));
            IReadOnlyList<AppleIconElement> elements = AppleIcon.Read(icns);
            (string Code, int Edge)[] expected = [("ic11", 32), ("ic08", 256), ("ic10", 1_024)];
            foreach ((string code, int edge) in expected)
            {
                if (!elements.Any(element => element.Code == code && element.Edge == edge))
                {
                    throw new InvalidDataException($"The macOS icon {name} is missing {code} at {edge} pixels.");
                }
            }
        }
    }

    private static void VerifyLinux(string publishDirectory)
    {
        string desktopPath = Path.Combine(publishDirectory, $"{ApplicationIdentity.Id}.desktop");
        if (File.ReadAllText(desktopPath) != DesktopEntry())
        {
            throw new InvalidDataException("The Linux desktop entry does not match the launcher text.");
        }

        if (File.ReadAllText(Path.Combine(publishDirectory, "README-linux.txt")) != LinuxInstallNote())
        {
            throw new InvalidDataException("The Linux install note does not match the launcher text.");
        }

        if (File.ReadAllText(Path.Combine(publishDirectory, ApplicationIdentity.MimePackageFile)) != GameFileType.MimePackage())
        {
            throw new InvalidDataException("The Linux file types do not match the launcher text.");
        }

        foreach (int edge in ApplicationIdentity.IconEdges)
        {
            foreach (string name in new[] { $"apps/{ApplicationIdentity.Id}.png", $"mimetypes/{ApplicationIdentity.DocumentIconName}.png" })
            {
                string icon = Path.Combine(publishDirectory, "icons", "hicolor", $"{edge}x{edge}", name);
                if (!File.Exists(icon))
                {
                    throw new FileNotFoundException($"The Linux icon set is missing the {edge} pixel icon.", fileName: icon);
                }
            }
        }
    }

    private static void RequireIconSet(string iconDirectory)
    {
        foreach (int edge in ApplicationIdentity.IconEdges)
        {
            string path = Path.Combine(iconDirectory, $"{edge}.png");
            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"The icon set has no {edge}.png.", fileName: path);
            }

            PngImage.Header header = PngImage.ReadHeader(File.ReadAllBytes(path));
            if (header.Width != edge || header.Height != edge)
            {
                throw new InvalidDataException($"The {edge} pixel icon PNG is {header.Width} by {header.Height}.");
            }
        }
    }

    private static void RequireDistinctBundleName()
    {
        string bundleName = ApplicationIdentity.Name + ".app";
        if (bundleName.Equals(ApplicationIdentity.ExecutableName, comparisonType: StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"The bundle directory {bundleName} and the executable {ApplicationIdentity.ExecutableName} are one name on a file system that ignores case.");
        }
    }

    private static void RequireExecutable(string publishDirectory)
    {
        string executable = Path.Combine(publishDirectory, ApplicationIdentity.ExecutableName);
        if (!File.Exists(executable))
        {
            throw new FileNotFoundException($"The publish directory has no {ApplicationIdentity.ExecutableName} executable.", fileName: executable);
        }
    }

    private static void SwapBundle(string staging, string bundle)
    {
        RefuseLink(bundle);
        // Beside the staging folder, outside the publish directory. CopyTree also skips a leftover
        // whose name starts with .openaow-bundle-.
        string outside = Path.GetDirectoryName(Path.GetFullPath(staging))
            ?? throw new IOException($"The staging path {staging} has no parent.");
        string backup = Path.Combine(outside, ".openaow-bundle-previous-" + Guid.NewGuid().ToString("N"));
        bool moved = false;
        if (Directory.Exists(bundle))
        {
            Directory.Move(bundle, destDirName: backup);
            moved = true;
        }

        try
        {
            Directory.Move(staging, destDirName: bundle);
            SignMacBundle(bundle);
            if (moved)
            {
                DeleteTree(backup);
            }
        }
        catch
        {
            if (Directory.Exists(bundle))
            {
                DeleteTree(bundle);
            }

            if (moved && Directory.Exists(backup) && !Directory.Exists(bundle))
            {
                Directory.Move(backup, destDirName: bundle);
            }

            throw;
        }
    }

    private static void SignMacBundle(string bundle)
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        using Process process = new();
        process.StartInfo.FileName = "codesign";
        process.StartInfo.ArgumentList.Add("--force");
        process.StartInfo.ArgumentList.Add("--sign");
        process.StartInfo.ArgumentList.Add("-");
        process.StartInfo.ArgumentList.Add(bundle);
        process.StartInfo.RedirectStandardError = true;
        process.StartInfo.UseShellExecute = false;
        if (!process.Start())
        {
            throw new InvalidOperationException("codesign did not start.");
        }

        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"codesign failed: {error}");
        }
    }

    private static void RefuseLink(string path)
    {
        if (IsLink(path))
        {
            throw new IOException($"Refusing to replace the link {path}.");
        }
    }

    private static bool IsLink(string path)
        => new DirectoryInfo(path).LinkTarget is not null
            || new FileInfo(path).LinkTarget is not null
            || ((Directory.Exists(path) || File.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0);

    private static void DeleteTree(string path)
    {
        if (IsLink(path))
        {
            throw new IOException($"Refusing to delete the link {path}.");
        }

        if (!Directory.Exists(path))
        {
            return;
        }

        Directory.Delete(path, recursive: true);
    }

    private static void CopyTree(string source, string destination)
    {
        _ = Directory.CreateDirectory(destination);
        foreach (string path in Directory.EnumerateFileSystemEntries(source))
        {
            string name = Path.GetFileName(path);
            // OpenAoW and OpenAoW.app are different names, so a file system that ignores case keeps both.
            // The copy skips the bundle directory by its full name and copies the executable into Contents/MacOS.
            if (name.Equals($"{ApplicationIdentity.Name}.app", comparisonType: StringComparison.Ordinal)
                || name.StartsWith(".openaow-bundle-", comparisonType: StringComparison.Ordinal))
            {
                continue;
            }

            string target = Path.Combine(destination, name);
            FileAttributes attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                CopyLink(path, destination: target);
            }
            else if ((attributes & FileAttributes.Directory) != 0)
            {
                CopyTree(path, destination: target);
            }
            else
            {
                File.Copy(path, destFileName: target, overwrite: true);
            }
        }
    }

    private static void CopyLink(string source, string destination)
    {
        string linked = new FileInfo(source).LinkTarget ?? new DirectoryInfo(source).LinkTarget
            ?? throw new IOException($"The link {source} has no target.");
        bool directory = (File.GetAttributes(source) & FileAttributes.Directory) != 0;
        try
        {
            _ = directory
                ? Directory.CreateSymbolicLink(destination, pathToTarget: linked)
                : File.CreateSymbolicLink(destination, pathToTarget: linked);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            CopyLinkTarget(source, destination: destination);
        }
    }

    private static void CopyLinkTarget(string source, string destination)
    {
        FileSystemInfo resolved = File.ResolveLinkTarget(source, returnFinalTarget: true)
            ?? throw new IOException($"The link {source} has no target.");
        if ((resolved.Attributes & FileAttributes.Directory) != 0)
        {
            CopyTree(resolved.FullName, destination: destination);
        }
        else
        {
            File.Copy(resolved.FullName, destFileName: destination, overwrite: true);
        }
    }

    private static string Key(string name) => $"<key>{name}</key>";

    private static string Text(string value) => $"<string>{value}</string>";

    private static string Xml(string text)
        => text.Replace("&", newValue: "&amp;", comparisonType: StringComparison.Ordinal)
            .Replace("<", newValue: "&lt;", comparisonType: StringComparison.Ordinal)
            .Replace(">", newValue: "&gt;", comparisonType: StringComparison.Ordinal);

    private static readonly UTF8Encoding s_utf8 = new(encoderShouldEmitUTF8Identifier: false);
}
