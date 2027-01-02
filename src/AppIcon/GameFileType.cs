namespace Aow.AppIcon;

/// <summary>
/// A kind of file that a player opens in the file manager of the system: what macOS, iPadOS, iOS and Linux know about it
/// (docs/specs/platform.md section 3.2).
/// </summary>
internal sealed class GameFileType(string label, string extension, string typeId, string mimeType, bool isOwn, bool isSave)
{
    /// <summary>What the file manager calls it.</summary>
    public string Label { get; } = label;

    /// <summary>The extension without its dot.</summary>
    public string Extension { get; } = extension;

    /// <summary>The type identifier of Apple.</summary>
    public string TypeId { get; } = typeId;

    /// <summary>The type of Linux.</summary>
    public string MimeType { get; } = mimeType;

    /// <summary>The format of OpenAoW. The other files belong to the original game, and OpenAoW only offers to open them.</summary>
    public bool IsOwn { get; } = isOwn;

    /// <summary>The game writes this kind of file.</summary>
    public bool IsSave { get; } = isSave;

    public static IReadOnlyList<GameFileType> All { get; } =
    [
        new("OpenAoW Saved Game", extension: "oasg", typeId: "org.int19h.openaow.save", mimeType: "application/x-openaow-save", isOwn: true, isSave: true),
        new("OpenAoW Saved Campaign", extension: "oacg", typeId: "org.int19h.openaow.campaign-save", mimeType: "application/x-openaow-campaign-save", isOwn: true, isSave: true),
        new("OpenAoW Map", extension: "ohsm", typeId: "org.int19h.openaow.map", mimeType: "application/x-openaow-map", isOwn: true, isSave: false),
        new("Age of Wonders Saved Game", extension: "asg", typeId: "org.int19h.openaow.original-save", mimeType: "application/x-age-of-wonders-save", isOwn: false, isSave: true),
        new("Age of Wonders Saved Campaign", extension: "acg", typeId: "org.int19h.openaow.original-campaign-save", mimeType: "application/x-age-of-wonders-campaign-save", isOwn: false, isSave: true),
        new("Age of Wonders Map", extension: "hsm", typeId: "org.int19h.openaow.original-map", mimeType: "application/x-age-of-wonders-map", isOwn: false, isSave: false),
    ];

    /// <summary>
    /// The entries of an Info.plist. OpenAoW owns its own files. It imports the types of the original files, because they
    /// belong to another program, and it stands behind each other program that opens them.
    /// </summary>
    /// <param name="iconName">The icon of the own files, or null where the system makes one from the icon of the application.</param>
    public static string PlistEntries(string? iconName)
    {
        List<string> lines = ["\t<key>CFBundleDocumentTypes</key>", "\t<array>"];
        foreach (GameFileType type in All)
        {
            lines.Add("\t\t<dict>");
            AddText("CFBundleTypeName", value: type.Label);
            AddText("CFBundleTypeRole", value: type is { IsOwn: true, IsSave: true } ? "Editor" : "Viewer");
            AddText("LSHandlerRank", value: type.IsOwn ? "Owner" : "Alternate");
            AddArray("\t\t\t", name: "LSItemContentTypes", value: type.TypeId);
            if (type.IsOwn && iconName is not null)
            {
                AddText("CFBundleTypeIconFile", value: iconName);
            }

            lines.Add("\t\t</dict>");
        }

        lines.Add("\t</array>");
        AddDeclarations("UTExportedTypeDeclarations", isOwn: true);
        AddDeclarations("UTImportedTypeDeclarations", isOwn: false);
        return string.Join('\n', values: lines);

        void AddDeclarations(string name, bool isOwn)
        {
            lines.AddRange([$"\t<key>{name}</key>", "\t<array>"]);
            foreach (GameFileType type in All.Where(type => type.IsOwn == isOwn))
            {
                lines.Add("\t\t<dict>");
                AddText("UTTypeIdentifier", value: type.TypeId);
                AddText("UTTypeDescription", value: type.Label);
                if (isOwn && iconName is not null)
                {
                    AddText("UTTypeIconFile", value: iconName);
                }

                AddArray("\t\t\t", name: "UTTypeConformsTo", value: "public.data");
                lines.AddRange(["\t\t\t<key>UTTypeTagSpecification</key>", "\t\t\t<dict>"]);
                AddArray("\t\t\t\t", name: "public.filename-extension", value: type.Extension);
                AddArray("\t\t\t\t", name: "public.mime-type", value: type.MimeType);
                lines.AddRange(["\t\t\t</dict>", "\t\t</dict>"]);
            }

            lines.Add("\t</array>");
        }

        void AddText(string name, string value) => lines.AddRange([$"\t\t\t<key>{name}</key>", $"\t\t\t<string>{value}</string>"]);

        void AddArray(string indent, string name, string value)
            => lines.AddRange([$"{indent}<key>{name}</key>", $"{indent}<array>", $"{indent}\t<string>{value}</string>", $"{indent}</array>"]);
    }

    /// <summary>
    /// The types for the shared MIME database of Linux. Another program that knows the original files better wins, because
    /// the patterns for them have less than the usual weight of 50.
    /// </summary>
    public static string MimePackage()
    {
        List<string> lines = ["""<?xml version="1.0" encoding="UTF-8"?>""", """<mime-info xmlns="http://www.freedesktop.org/standards/shared-mime-info">"""];
        foreach (GameFileType type in All)
        {
            lines.Add($"  <mime-type type=\"{type.MimeType}\">");
            lines.Add($"    <comment>{type.Label}</comment>");
            if (type.IsOwn)
            {
                lines.Add($"    <icon name=\"{ApplicationIdentity.DocumentIconName}\"/>");
            }

            lines.Add($"    <glob pattern=\"*.{type.Extension}\"{(type.IsOwn ? "" : " weight=\"40\"")}/>");
            lines.Add("  </mime-type>");
        }

        lines.AddRange(["</mime-info>", ""]);
        return string.Join('\n', values: lines);
    }
}
