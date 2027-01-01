using Aow.Formats.Texts;
using Aow.ModTool.Texts;
using Aow.Rtl.Localize;

namespace Aow.ModTool;

/// <summary>The commands for language files. Each one reads its input folders and writes one new folder.</summary>
internal sealed class TextCommands(TextWriter output)
{
    public void Export(Options options)
    {
        string folder = options["--out"];
        string tag = options.Find("--language") ?? "";
        if (tag.Length != 0 && !LocalizationLanguage.IsTag(tag))
        {
            throw new UsageException($"{tag} is no tag of a language.");
        }

        LanguageFolder.RequireEmpty(folder);
        LanguageFolder export = InstalledGame.Export(options["--game"], tag, includesAddedMaps: options.Has(Program.AddedMaps), progress: output);
        export.Write(folder);
        WriteCounts(export);
        output.WriteLine("The folder holds texts of the original game. Keep it to yourself, and pass on what \"text publish\" writes.");
    }

    public void Merge(Options options)
    {
        LanguageFolder export = LanguageFolder.Read(options["--new"]);
        if (export.Files.Any(file => file.Document.Entries.Any(entry => entry.Text.IsCode)))
        {
            throw new ToolException("The new folder has codes in place of texts. Use \"text export\" to make it.");
        }

        LanguageFolder old = LanguageFolder.Read(options["--old"]);
        if (HasAddedMaps(old) && !HasAddedMaps(export))
        {
            throw new ToolException($"The translation has texts of added maps in {LanguageExport.AddedMapsFile}, and the export has none. Make the export with {Program.AddedMaps}.");
        }

        Merge(old, export, folder: options["--out"]);
    }

    public void Publish(Options options)
    {
        string folder = options["--out"];
        LanguageFolder.RequireEmpty(folder);
        List<string> warnings = [];
        LanguageFolder published = PublicForm.From(LanguageFolder.Read(options["--in"]), warnings);
        published.Write(folder);
        foreach (string warning in warnings)
        {
            output.WriteLine(warning);
        }

        output.WriteLine($"{published.Files.Sum(file => file.Document.Entries.Count)} entries in {published.Files.Count} files.");
        output.WriteLine(PublicForm.SearchLimit);
    }

    public void Open(Options options)
    {
        string folder = options["--out"];
        LanguageFolder.RequireEmpty(folder);
        LanguageFolder published = LanguageFolder.Read(options["--in"]);
        Merge(published, export: InstalledGame.Export(options["--game"], tag: "", includesAddedMaps: HasAddedMaps(published), progress: output), folder);
    }

    /// <summary>Whether the files have no mistake.</summary>
    public bool Check(string folder, Options options)
    {
        LanguageCheck check;
        List<string> missing = [];
        if (options.Find("--game") is { } game)
        {
            check = LanguageCheck.Game(folder, gameFolder: game, progress: output, missing: missing);
            output.WriteLine();
        }
        else
        {
            check = LanguageCheck.Files(folder);
        }

        if (missing.Count != 0)
        {
            output.WriteLine($"Texts of the game without a translation at these places. They show English, and they are no mistake: {missing.Count}");
            LanguageCheck.WriteLines(output, lines: missing, showsAll: options.Has(Program.All));
            output.WriteLine();
        }

        check.Write(output, showsAll: options.Has(Program.All));
        return check.Mistakes.Count == 0;
    }

    public void Pseudo(Options options)
    {
        string folder = options["--out"];
        LanguageFolder.RequireEmpty(folder);
        LanguageFolder export = InstalledGame.Export(options["--game"], tag: TestLanguage.Tag, includesAddedMaps: options.Has(Program.AddedMaps), progress: output);
        TestLanguage.Fill(export);
        export.Write(folder);
        WriteCounts(export);
        output.WriteLine($"Copy the files into the folder Text/{TestLanguage.Tag} of the player and pick {TestLanguage.Tag} in the settings. The folder holds texts of the original game. Keep it to yourself.");
    }

    private void WriteCounts(LanguageFolder export)
    {
        PoEntry[] entries = [.. export.Files.SelectMany(file => file.Document.Entries)];
        output.WriteLine($"{entries.Length} texts in {export.Files.Count} files. {entries.Count(entry => entry.TextNotes.Contains(LanguageExport.UnreachedNote))} of them have the note that the game does not seem to show them.");
    }

    private static bool HasAddedMaps(LanguageFolder folder) => folder.Files.Any(file => file.Name == LanguageExport.AddedMapsFile);

    private void Merge(LanguageFolder old, LanguageFolder export, string folder)
    {
        LanguageFolder.RequireEmpty(folder);
        (LanguageFolder merged, MergeCounts counts) = LanguageMerge.Merge(old, export);
        merged.Write(folder);
        output.WriteLine($"{counts.KeptCount} translations kept, {counts.ToCheckCount} to check, {counts.UntranslatedCount} texts without a translation, {counts.OldCount} old entries.");
    }
}
