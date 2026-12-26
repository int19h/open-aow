using static Aow.Rtl.DelphiFiles;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.RtlHost;

namespace Aow.Rtl.Tests;

public sealed class FilesProbeTests
{
    [ProbeFact("files")]
    public void FilesFixture()
    {
        if (!OperatingSystem.IsWindows())
        {
            FilesFixtureOnNonWindows();
            return;
        }

        using ProbeDirectory directory = new();
        ProbeLines probe = new("files");
        _ = Directory.CreateDirectory("probe-files");
        File.SetAttributes("probe-files", fileAttributes: FileAttributes.Directory);
        static int Attributes(int attributeBits) => (attributeBits & 0b111) | ((attributeBits & 0b1000) != 0 ? 32 : 0);
        void Make(string name, int attributes)
        {
            File.WriteAllBytes(Path.Combine("probe-files", name), bytes: [65, 0, 255]);
            File.SetAttributes(Path.Combine("probe-files", name), fileAttributes: (FileAttributes)attributes);
        }
        foreach (string name in new[] { "zeta.txt", "alpha.TXT", "Beta.txt", "a-2.txt", "a_1.TXT", ".dot", "NoExt" })
        {
            Make(name, attributes: 0);
        }

        for (int index = 15; index >= 0; index--)
        {
            Make($"f{index:X2}.dat", attributes: Attributes(index));
        }

        for (int index = 7; index >= 0; index--)
        {
            string path = Path.Combine("probe-files", $"d{index:X2}");
            _ = Directory.CreateDirectory(path);
            File.SetAttributes(path, fileAttributes: (FileAttributes)(FileAttributeDirectory | Attributes(index)));
        }
        // The search lists entries without the Delphi result codes. The recording holds them, and with the
        // probe's files they follow from the count: 0 then 18 for a search with entries, 2 then 2 for one
        // whose pattern matches no name.
        void Enumerate(string tag, string pattern, int attribute)
        {
            IReadOnlyList<RtlFileEntry> entries = Files.FindEntries($"probe-files\\{pattern}", attributes: attribute);
            probe.Fact($"{tag}_first_code", value: entries.Count == 0 ? 2 : 0);
            int entryIndex = 0;
            foreach (RtlFileEntry entry in entries)
            {
                probe.Fact($"{tag}_name_{entryIndex}", value: entry.Name);
                probe.Fact($"{tag}_attr_{entryIndex}", value: entry.Attribute);
                probe.Fact($"{tag}_size_{entryIndex}", value: entry.Size);
                entryIndex++;
            }
            probe.Fact($"{tag}_terminal_code", value: entries.Count == 0 ? 2 : 18);
            probe.Fact($"{tag}_count", value: entryIndex);
        }
        for (int mask = 0; mask <= FileAttributeAnyFile; mask++)
        {
            Enumerate($"mask_{mask:X2}", pattern: "*", attribute: mask);
        }

        Enumerate("all_dot_star", pattern: "*.*", attribute: FileAttributeAnyFile);
        Enumerate("txt", pattern: "*.txt", attribute: FileAttributeAnyFile);
        Enumerate("a_prefix", pattern: "A*", attribute: FileAttributeAnyFile);
        Enumerate("no_extension", pattern: "*.", attribute: FileAttributeAnyFile);
        Enumerate("missing", pattern: "absent*", attribute: FileAttributeAnyFile);
        void PathFacts(string tag, string path)
        {
            probe.Fact($"{tag}_input", value: path);
            probe.Fact($"{tag}_name", value: ExtractFileName(path));
            probe.Fact($"{tag}_path", value: ExtractFilePath(path));
            probe.Fact($"{tag}_dir", value: ExtractFileDir(path));
            probe.Fact($"{tag}_ext", value: ExtractFileExt(path));
            probe.Fact($"{tag}_changed", value: ChangeFileExt(path, extension: ".new"));
            probe.Fact($"{tag}_removed", value: ChangeFileExt(path, extension: ""));
        }
        foreach ((string? tag, string? path) in new[] { ("plain", "alpha.TXT"), ("nested", "sub\\alpha.tar.gz"), ("relative", ".\\sub\\..\\alpha.txt"), ("trailing", "sub\\"), ("empty", ""), ("dotfile", ".hidden"), ("noext", "NoExt"), ("trailing_dot", "name."), ("drive", "C:alpha.txt"), ("forward", "sub/name.ext"), ("dotted_dir", "sub.ext\\name") })
        {
            PathFacts(tag, path);
        }

        foreach ((string? tag, string? path) in new[] { ("empty", ""), ("dot", "."), ("parent", ".."), ("file", "probe-files\\alpha.TXT"), ("collapse", ".\\probe-files\\d00\\..\\Beta.txt"), ("back_to_base", "probe-files\\.."), ("nonexistent", "probe-files\\missing\\..\\new.txt"), ("forward", "probe-files/alpha.TXT") })
        {
            string full = ExpandFileName(path).ToString(), root = Files.CurrentDirectory;
            string relative = full.Length == 0 ? "" : full == root ? "." : full == Path.GetDirectoryName(root) ? ".." : $".\\{Path.GetRelativePath(root, path: full).Replace('/', '\\')}";
            probe.Fact($"expand_{tag}_input", value: path);
            probe.Fact($"expand_{tag}_relative", value: relative);
        }
        probe.End();
    }

    // On non-Windows platforms a name that starts with a dot is hidden and the
    // filesystem stores no hidden, system or archive bits. Linux and macOS share
    // both rules, so this fixture states the non-Windows expectations for both.
    // The Windows recording in files.txt holds those bits and the dot name as a
    // plain file. This fixture checks the same meaning with the non-Windows bits:
    // the listing is sorted by the upper-cased name, a hidden name takes the
    // hidden mask bit, a directory takes the directory mask bit, matching
    // ignores case, and the Delphi path routines keep their backslash rules.
    private static void FilesFixtureOnNonWindows()
    {
        using ProbeDirectory directory = new();
        _ = Directory.CreateDirectory("probe-files");
        foreach (string name in new[] { "zeta.txt", "alpha.TXT", "Beta.txt", "a-2.txt", "a_1.TXT", ".dot", "NoExt" })
        {
            File.WriteAllBytes(Path.Combine("probe-files", name), bytes: [65, 0, 255]);
        }

        _ = Directory.CreateDirectory(Path.Combine("probe-files", "d00"));
        static string[] Names(string pattern, int attribute)
            => [.. Files.FindEntries($"probe-files\\{pattern}", attributes: attribute).Select(entry => entry.Name)];
        Assert.Equal(
            [".", "..", ".dot", "a-2.txt", "alpha.TXT", "a_1.TXT", "Beta.txt", "d00", "NoExt", "zeta.txt"],
            Names("*", attribute: FileAttributeAnyFile));
        Assert.Equal(
            ["a-2.txt", "alpha.TXT", "a_1.TXT", "Beta.txt", "NoExt", "zeta.txt"],
            Names("*", attribute: 0));
        Assert.Equal(
            [".dot", "a-2.txt", "alpha.TXT", "a_1.TXT", "Beta.txt", "NoExt", "zeta.txt"],
            Names("*", attribute: FileAttributeHidden));
        Assert.Equal(
            ["a-2.txt", "alpha.TXT", "a_1.TXT", "Beta.txt", "zeta.txt"],
            Names("*.txt", attribute: FileAttributeAnyFile));
        Assert.Equal([], Names("absent*", attribute: FileAttributeAnyFile));
        Assert.Equal("alpha.TXT", ExtractFileName("sub\\alpha.TXT"));
        Assert.Equal("sub\\", ExtractFilePath("sub\\alpha.TXT"));
        Assert.Equal("sub/name.ext", ExtractFileName("sub/name.ext"));
        Assert.Equal(".new", ChangeFileExt("sub\\alpha.TXT", extension: ".new")[^4..]);
    }
}
