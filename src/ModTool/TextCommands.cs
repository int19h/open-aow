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
        output.WriteLine($"{export.Files.Sum(file => file.Document.Entries.Count)} texts in {export.Files.Count} files.");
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
    }

    public void Open(Options options)
    {
        string folder = options["--out"];
        LanguageFolder.RequireEmpty(folder);
        LanguageFolder published = LanguageFolder.Read(options["--in"]);
        Merge(published, export: InstalledGame.Export(options["--game"], tag: "", includesAddedMaps: HasAddedMaps(published), progress: output), folder);
    }

    private static bool HasAddedMaps(LanguageFolder folder) => folder.Files.Any(file => file.Name == LanguageExport.AddedMapsFile);

    private void Merge(LanguageFolder old, LanguageFolder export, string folder)
    {
        LanguageFolder.RequireEmpty(folder);
        LanguageFolder merged = LanguageMerge.Merge(old, export, out MergeCounts counts);
        merged.Write(folder);
        output.WriteLine($"{counts.KeptCount} translations kept, {counts.ToCheckCount} to check, {counts.UntranslatedCount} texts without a translation, {counts.OldCount} old entries.");
    }
}
