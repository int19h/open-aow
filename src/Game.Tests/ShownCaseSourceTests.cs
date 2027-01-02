using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 536. English folds a translated word to small letters, the way the original does. Another language keeps the case
/// the translator wrote. A fold of a path, a sort key or a font stays. The check reads the game, the platform and the two
/// phone hosts, and it exempts one line at a time.
/// </summary>
public sealed class ShownCaseSourceTests
{
    // A path, a sort key or the case of a font. None of these is a translated caption. The key is the file and the line.
    private static readonly HashSet<string> s_allowed =
    [
        "src/Game/Audio/AudioPlayback.cs|string extension = UpperCase(ExtractFileExt(fileName));",
        "src/Game/Audio/SfxManager.cs|_ = Sfx.Add(UpperCase(directory + entry.Name));",
        "src/Game/Audio/SfxManager.cs|_ = directories.Add($\"{directory}{UpperCase(entry.Name)}\\\\\");",
        "src/Game/Audio/SfxManager.cs|SearchPath = UpperCase(path);",
        "src/Game/Audio/SfxManager.cs|SearchPath = UpperCase(Files.ExtractRelativePath(AudioHost.BaseSoundEnginePath, destination: SearchPath));",
        "src/Game/Audio/SongList.cs|_ = Songs.Add(UpperCase(path + entry.Name));",
        "src/Game/Draw/Images/ImageLibraryFont.cs|EditCharCase.LowerCase => TextWidth(LowerCase(text)),",
        "src/Game/Draw/Images/ImageLibraryFont.cs|EditCharCase.UpperCase => TextWidth(UpperCase(text)),",
        "src/Game/Draw/Images/ImageLibraryFont.cs|EditCharCase.LowerCase => LowerCase(text),",
        "src/Game/Draw/Images/ImageLibraryFont.cs|EditCharCase.UpperCase => UpperCase(text),",
        "src/Game/Draw/Images/ImageLibraryFont.cs|ShowText(x, y, text: LowerCase(text), lockedSurface);",
        "src/Game/Draw/Images/ImageLibraryFont.cs|ShowText(x, y, text: UpperCase(text), lockedSurface);",
        "src/Game/Draw/Images/ImageLibraryFont.cs|casedText = LowerCase(text);",
        "src/Game/Draw/Images/ImageLibraryFont.cs|casedText = UpperCase(text);",
        "src/Game/Draw/Images/ImageLibraryFont.Font.cs|EditCharCase.LowerCase => DelphiTextCompare.LowerCase(text),",
        "src/Game/Draw/Images/ImageLibraryFont.Font.cs|EditCharCase.UpperCase => DelphiTextCompare.UpperCase(text),",
        "src/Game/Draw/Images/ImageLibraryManager.cs|_ = DiskList.AddImageLibraryFile(subDirectory + UpperCase(entry.Name));",
        "src/Game/Draw/Images/ImageLibraryManager.cs|_ = list.Add($\"{subDirectory}{UpperCase(entry.Name)}\\\\\");",
        "src/Game/Draw/Images/ImageLibraryManager.cs|SearchPath = UpperCase(path);",
        "src/Game/Draw/Images/ImageLibraryManager.cs|SearchPath = UpperCase(Files.CurrentDirectory);",
        "src/Game/Draw/Images/ImageLibraryManager.cs|string fullName = SearchPath + UpperCase(fileName);",
        "src/Game/Draw/Images/ImageLibraryManagerList.cs|fileName = UpperCase(fileName);",
        "src/Game/Draw/Images/ImageLibraryManagerList.cs|string key = UpperCase(name);",
        "src/Game/UI/Dialogs/FileDialogWindow.cs|string extension = LowerCase(ExtractFileExt(entry.Name));",
        "src/Game/UI/Dialogs/General.cs|if (CompareStr(UpperCase(sortedColumn.Items[itemIndex]), UpperCase(ascendingItem)) < 0)",
        "src/Game/UI/Dialogs/General.cs|if (CompareStr(UpperCase(sortedColumn.Items[itemIndex]), UpperCase(descendingItem)) > 0)",
        "src/Game/UI/Dialogs/SoundDialog.cs|if (UpperCase(Copy(entry.Name, index: entry.Name.Length - 3, count: 4)) == \".S3M\" || UpperCase(Copy(entry.Name, index: entry.Name.Length - 2, count: 3)) == \".IT\")",
        "src/Platform/LayeredFileSystem.cs|return listed.OrderBy(entry => entry.Name.ToUpperInvariant(), comparer: StringComparer.Ordinal).ThenBy(entry => entry.Name, comparer: StringComparer.Ordinal).ToArray();",
    ];

    private static readonly string[] s_folds = ["LowerCase(", "UpperCase(", "AnsiLowerCase(", "AnsiUpperCase(", ".ToLower(", ".ToUpper(", "ToLowerInvariant(", "ToUpperInvariant("];

    [Fact]
    public void TranslatedTextKeepsTheCaseOutsideThePathAndTheFont()
    {
        string root = TestData.RepositoryRoot ?? throw new DirectoryNotFoundException(TestData.MissingRootMessage);
        List<string> faults = [];
        int gameCount = CountFolds(root, tree: "src/Game", faults: faults);
        int platformCount = CountFolds(root, tree: "src/Platform", faults: faults);
        int iosCount = CountFolds(root, tree: "src/Ios", faults: faults);
        int androidCount = CountFolds(root, tree: "src/Android", faults: faults);
        Assert.True(gameCount > 400, userMessage: $"Only {gameCount} game files were read.");
        Assert.True(platformCount > 0, userMessage: $"Only {platformCount} platform files were read.");
        Assert.True(iosCount > 0, userMessage: $"Only {iosCount} iOS files were read.");
        Assert.True(androidCount > 0, userMessage: $"Only {androidCount} Android files were read.");
        Assert.True(faults.Count == 0, userMessage: $"These lines change the case of a text. A translated word goes through ShownCase, and only an English game folds it.\n{string.Join('\n', values: faults)}");
    }

    private static int CountFolds(string root, string tree, List<string> faults)
    {
        int fileCount = 0;
        foreach (string path in Directory.EnumerateFiles(Path.Combine(root, tree), searchPattern: "*.cs", searchOption: SearchOption.AllDirectories))
        {
            string shown = Path.GetRelativePath(root, path).Replace('\\', newChar: '/');
            if (shown.Contains("/obj/", comparisonType: StringComparison.Ordinal) || shown.Contains("/bin/", comparisonType: StringComparison.Ordinal))
            {
                continue;
            }

            fileCount++;
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                int comment = lines[i].IndexOf("//", comparisonType: StringComparison.Ordinal);
                string code = comment < 0 ? lines[i] : lines[i][..comment];
                if (!s_folds.Any(fold => code.Contains(fold, comparisonType: StringComparison.Ordinal)))
                {
                    continue;
                }

                string place = $"{shown}|{lines[i].Trim()}";
                if (!s_allowed.Contains(place))
                {
                    faults.Add($"{shown}:{i + 1}: {lines[i].Trim()}");
                }
            }
        }

        return fileCount;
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
