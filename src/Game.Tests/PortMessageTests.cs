using System.Collections.Immutable;
using System.Reflection;
using System.Text.RegularExpressions;
using Aow.Game.Text;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 536, the messages of the port (deviations.md section 361). Their values are numbered, a translation can put them in
/// another order, and a failure of the lookup shows the English text.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class PortMessageTests
{
    [Fact]
    public void EachTranslationHasTheNumberedValuesOfItsText()
    {
        foreach (string tag in new[] { "de", "fr", "it", "es" })
        {
            foreach (TextEntry entry in EmbeddedTexts.Read(tag).Entries)
            {
                if (entry.References is ["ResStr"])
                {
                    // The values of a text of the original have no numbers.
                    Assert.All(entry.Plural is null ? [entry.Translation] : entry.PluralTranslations, translation => Assert.True(ModTool.Texts.TextValues.AreSame(entry.Plural ?? entry.Text, translation)));
                }
                else if (entry.Plural is null)
                {
                    Assert.Equal(Values(entry.Text), Values(entry.Translation));
                }
                else
                {
                    // Each of the four languages writes the number in both forms. French uses the first one for 0 too.
                    Assert.All(entry.PluralTranslations, translation => Assert.Equal(Values(entry.Plural), Values(translation)));
                }
            }
        }

        static string[] Values(string text)
        {
            string[] values = [.. Regex.Matches(text, pattern: "%[0-9]+:[ds]").Select(match => match.Value).Distinct().Order(StringComparer.Ordinal)];
            Assert.Equal(text.Count(character => character == '%'), Regex.Matches(text, pattern: "%[0-9]+:[ds]").Count);
            return values;
        }
    }

    [Fact]
    public void TheValuesOfATranslationFollowItsOwnOrder()
    {
        Assert.Equal(
            "Check E-mail skipped new.asg because an earlier copy is still at old.asg. Move that file out of EmailIn to receive new.asg.",
            PortMessage.Format(PortText.StagedCopyExists, arguments: ["new.asg", "old.asg"]));
        using SavedLanguage german = new(GameSettings.Language.German);
        Assert.Equal(
            "Unter old.asg liegt noch eine frühere Kopie, deshalb wurde new.asg übersprungen. Verschieben Sie diese Kopie aus EmailIn, um new.asg zu empfangen.",
            PortMessage.Format(PortText.StagedCopyExists, arguments: ["new.asg", "old.asg"]));
    }

    [Fact]
    public void AFaultIsToldInGermanAndLoggedInEnglish()
    {
        using SavedLanguage german = new(GameSettings.Language.German);
        WarningLogger logger = new();
        using (logger.Isolate())
        {
            string saved = Path.Combine("Postmortem", "one.oasg");
            Assert.Equal($"Ein Fehler ist aufgetreten. Das Spiel läuft weiter. Zur Fehlersuche wurde es unter {saved} gespeichert.", ShowFault(saved));
            Assert.Equal("Ein Fehler ist aufgetreten. Das Spiel läuft weiter. Es konnte nicht zur Fehlersuche gespeichert werden.", ShowFault(saved: null));
            Assert.Equal("Beim Zeichnen ist ein Fehler aufgetreten. Dieser Teil des Bildes fehlt. Einzelheiten stehen in openaow.log.", InputFault.DrawMessage(logPath: null));
            using (RtlHost.IsolatePlayerSeesFiles(sees: false))
            {
                Assert.Equal("Beim Zeichnen ist ein Fehler aufgetreten. Dieser Teil des Bildes fehlt.", InputFault.DrawMessage(logPath: null));
            }

            Assert.Contains($"A postmortem save was written to {saved}.", collection: logger.Texts);
            Assert.Contains("The postmortem save failed.", collection: logger.Texts);
            Assert.DoesNotContain(logger.Texts, filter: text => text.Contains("Fehler", comparisonType: StringComparison.Ordinal));
        }
    }

    /// <summary>Every text with a value that a caller fills in, among them the one of <see cref="InputFault.DrawMessage"/>.</summary>
    [Fact]
    public void ValuesThatFitNoTextShowTheEnglishTextAndWriteOneLine()
    {
        string[] texts = [.. new[] { typeof(PortText), typeof(InputFaultText) }
            .SelectMany(static type => type.GetFields(BindingFlags.Static | BindingFlags.NonPublic))
            .Where(static field => field.IsLiteral)
            .Select(static field => (string)field.GetRawConstantValue()!)
            .Where(static text => text.Contains('%'))];
        Assert.Contains(InputFaultText.DrawLeftOutWithLog, collection: texts);
        foreach (GameSettings.Language language in new[] { GameSettings.Language.English, GameSettings.Language.German })
        {
            using SavedLanguage saved = new(language);
            foreach (string text in texts)
            {
                WarningLogger logger = new();
                using (logger.Isolate())
                {
                    Assert.Equal(text, PortMessage.Format(text, arguments: []));
                    _ = Assert.Single(logger.Texts);
                    Assert.Equal(text, PortMessage.Format(text, arguments: [1.5, 1.5, 1.5]));
                    Assert.Equal(2, logger.Texts.Count);
                    Assert.Equal(text, PortMessage.FormatEnglish(text, arguments: []));
                }
            }
        }
    }

    public static TheoryData<string> BrokenLookups() => ["no settings", "settings that throw", "texts that do not load", "a wrong kind of value", "a value that is not there"];

    [Theory]
    [MemberData(nameof(BrokenLookups))]
    public void AFaultIsToldInEnglishWhenTheLookupFails(string broken)
    {
        using SavedLanguage german = new(GameSettings.Language.German);
        try
        {
            switch (broken)
            {
                case "no settings":
                    RtlHost.Settings = null;
                    break;
                case "settings that throw":
                    RtlHost.Settings = new BrokenSettings();
                    break;
                case "texts that do not load":
                    LocalizationRuntime.Install(new Texts(static () => throw new InvalidOperationException("no texts")));
                    break;
                default:
                    string value = broken == "a wrong kind of value" ? "%0:d" : "%7:s";
                    LocalizationRuntime.Install(new Texts(() =>
                    [
                        new(InputFaultText.ContinuedWithSave, Translation: $"Fehler {value}", References: [], Flags: []),
                        new(InputFaultText.DrawLeftOutWithLog, Translation: $"Fehler {value}", References: [], Flags: []),
                    ]));
                    break;
            }

            string saved = Path.Combine("Postmortem", "one.oasg");
            Assert.Equal($"The game hit an error and continued. A postmortem save was written to {saved}.", ShowFault(saved));
            Assert.Equal("The game hit an error while drawing and left that part out. The detail is in openaow.log.", InputFault.DrawMessage(logPath: null));
        }
        finally
        {
            LanguageFiles.Install();
        }
    }

    private static string ShowFault(string? saved)
    {
        using IDisposable isolation = InputFault.IsolateForTests();
        string shown = "";
        InputFault.WritePostmortem = () => saved;
        InputFault.ShowMessage = text => shown = text;
        InputFault.NoteIgnored(new InvalidOperationException("probe"));
        return shown;
    }

    private sealed class Texts(Func<ImmutableArray<TextEntry>> load) : ITextSource
    {
        public TextFiles Read(string tag, string folder) => new(load(), HasFolder: false, Faults: []);
    }

    private sealed class BrokenSettings : ISettingsStore
    {
        public object? Read(string key) => throw new IOException("no settings");

        public void Write(string key, object value) => throw new IOException("no settings");
    }
}
