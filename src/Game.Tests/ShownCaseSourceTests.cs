using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 536. English folds a translated word to small letters, the way the original does. Another language keeps the case
/// the translator wrote. A fold of a path, a sort key or a font stays.
/// </summary>
public sealed class ShownCaseSourceTests
{
    // A path, a sort key or the case of a font. None of these is a translated caption.
    private static readonly HashSet<string> s_allowed =
    [
        "AudioPlayback.cs",
        "FileDialogWindow.cs",
        "General.cs",
        "ImageLibraryFont.cs",
        "ImageLibraryFont.Font.cs",
        "ImageLibraryManager.cs",
        "ImageLibraryManagerList.cs",
        "SfxManager.cs",
        "SongList.cs",
        "SoundDialog.cs",
    ];

    private static readonly string[] s_folds = ["LowerCase(", "UpperCase(", "AnsiLowerCase(", "AnsiUpperCase(", ".ToLower(", ".ToUpper(", "ToLowerInvariant(", "ToUpperInvariant("];

    [Fact]
    public void TranslatedTextKeepsTheCaseOutsideThePathAndTheFont()
    {
        string root = TestData.RepositoryRoot ?? throw new DirectoryNotFoundException(TestData.MissingRootMessage);
        List<string> faults = [];
        int fileCount = 0;
        foreach (string path in Directory.EnumerateFiles(Path.Combine(root, "src", "Game"), searchPattern: "*.cs", searchOption: SearchOption.AllDirectories))
        {
            string shown = Path.GetRelativePath(root, path).Replace('\\', newChar: '/');
            if (shown.Contains("/obj/", comparisonType: StringComparison.Ordinal) || shown.Contains("/bin/", comparisonType: StringComparison.Ordinal))
            {
                continue;
            }

            fileCount++;
            if (s_allowed.Contains(Path.GetFileName(path)))
            {
                continue;
            }

            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                int comment = lines[i].IndexOf("//", comparisonType: StringComparison.Ordinal);
                string code = comment < 0 ? lines[i] : lines[i][..comment];
                if (s_folds.Any(fold => code.Contains(fold, comparisonType: StringComparison.Ordinal)))
                {
                    faults.Add($"{shown}:{i + 1}: {lines[i].Trim()}");
                }
            }
        }

        Assert.True(fileCount > 400, userMessage: $"Only {fileCount} files were read.");
        Assert.True(faults.Count == 0, userMessage: $"These lines change the case of a text. A translated word goes through ShownCase, and only an English game folds it.\n{string.Join('\n', values: faults)}");
    }

    [Fact]
    public void OnlyTheEnglishLanguageFoldsATranslatedWord()
    {
        ISettingsStore? previous = RtlHost.Settings;
        try
        {
            MemorySettingsStore store = new();
            RtlHost.Settings = store;
            store.Write(LocalizationRuntime.LanguageTagKey, value: "en");
            Assert.Equal("standard", ShownCase.Lower("Standard"));
            Assert.Equal("no limit", ShownCase.Lower("No Limit"));
            store.Write(LocalizationRuntime.LanguageTagKey, value: "en-US");
            Assert.Equal("standard", ShownCase.Lower("Standard"));
            store.Write(LocalizationRuntime.LanguageTagKey, value: "de");
            Assert.Equal("Standard", ShownCase.Lower("Standard"));
            store.Write(LocalizationRuntime.LanguageTagKey, value: "de-DE");
            Assert.Equal("No Limit", ShownCase.Lower("No Limit"));
            store.Write(LocalizationRuntime.LanguageTagKey, value: "jbo");
            Assert.Equal("Standard", ShownCase.Lower("Standard"));
            store.Write(LocalizationRuntime.LanguageTagKey, value: "fr");
            Assert.Equal("No Limit", ShownCase.Lower("No Limit"));
        }
        finally
        {
            RtlHost.Settings = previous;
        }
    }
}
