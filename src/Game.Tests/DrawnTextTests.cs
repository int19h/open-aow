using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;
using Aow.Rtl.Localize;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 536. Opens the windows, plays days and a battle while each lookup marks its answer. A text that reaches the
/// screen without a lookup fails, unless <see cref="s_named"/> names its kind (<see cref="DrawnTexts"/>).
/// </summary>
public sealed partial class DrawnTextTests(ITestOutputHelper output)
{
    // The kinds of text that stay as they are in every language. docs/specs/texts.md section 12 has the reasons.
    private static readonly ImmutableArray<(Regex Kind, string Reason)> s_named =
    [
        (FileDates(), "The game writes the time of a file in one form, in every language and on every computer."),
        (Drives(), "The label of a drive is the one of the computer."),
        (Paths(), "A path and the name of a file name something on the disk."),
        (Resolutions(), "The sign between width and height is not a word."),
        (Numerals(), "The number of an order is a Roman numeral."),
    ];

    [InstalledFact]
    public void EveryWindowOfTheTitleLooksItsTextsUp() => Run((form, drawn) =>
    {
        _ = SmallWindowTests.OpenGameType(form);
        Every(form, drawn);
    });

    [InstalledFact]
    public void DaysOfAScenarioABattleAndTheEndLookTheirTextsUp() => Run((form, drawn) =>
    {
        LanguageRunTests.StartFirstScenario(form);
        Play(form, drawn, days: 3);
        Pages(form, drawn);
        StringBuilder report = new();
        EventWindowBattleTestBase.StartBattle(form, report);
        Steps(form, drawn, count: 200);
        EventWindowBattleTestBase.EndBattle(form, report);
        Steps(form, drawn, count: 20);
        Every(form, drawn);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.SynchronizeBegin();
        try
        {
            map.PlayerControl.GameOver(map.SeatedPlayer!.Value, status: GameOverStatus.Won);
        }
        finally
        {
            map.SynchronizeEnd();
        }

        Steps(form, drawn, count: 60);
    });

    [InstalledFact]
    public void TheStartOfACampaignLooksItsTextsUp() => Run((form, drawn) =>
    {
        CampaignJoinDialog dialog = SmallCampaignPagesTests.OpenIntro(form, side: 0);
        Steps(form, drawn, count: 5);
        dialog.DefaultBtnClick();
        WorldMap world = form.UI.WorldMap;
        Steps(form, drawn, count: 5);
        if (world.Book.Visible)
        {
            world.BookStartClick();
        }

        Steps(form, drawn, count: 5);
        Every(form, drawn);
    });

    [Fact]
    public void AMarkedTextHasNoPlainLetterAndKeepsItsValues()
    {
        using DrawnTexts drawn = new();
        string marked = PortMessage.Translate(PortText.PleaseWait);
        Assert.DoesNotContain(marked, filter: char.IsAsciiLetter);
        Assert.Equal(PortText.PleaseWait, DrawnTexts.Unmarked(marked));
        drawn.Add(marked);
        Assert.Empty(drawn.Plain);
        drawn.Add($"{marked} and wait");
        Assert.Equal([$"{marked} and wait"], drawn.Plain.Keys);
        Assert.Equal("%0:s", DrawnTexts.Marked("%0:s"));
    }

    [Theory]
    [InlineData("After the Fall.HSM...", true)]
    [InlineData(@"Age of Wonders\Scenario\Custom\", true)]
    [InlineData("10/19/2026 6:48:06 AM", true)]
    [InlineData(":1920x1080", true)]
    [InlineData("II", true)]
    [InlineData("Receiving File", false)]
    [InlineData("0k of 12k", false)]
    [InlineData("19 Oct 2026 6:48", false)]
    public void OnlyTheNamedKindsStayAsTheyAre(string text, bool isNamed) => Assert.Equal(isNamed, actual: IsNamed(text, names: []));

    private static bool IsNamed(string text, IReadOnlyList<string> names)
    {
        foreach ((Regex kind, _) in s_named)
        {
            text = kind.Replace(text, replacement: "");
        }

        // The name of a map, a player or a hero comes from the map or from a player.
        foreach (string name in names.Where(static name => name.Length != 0))
        {
            text = Regex.Replace(text, pattern: $@"(?<!\w){Regex.Escape(name)}(?!\w)", replacement: "", options: RegexOptions.IgnoreCase);
        }

        return !text.Any(char.IsAsciiLetter);
    }

    [GeneratedRegex(@"\d{1,2}/\d{1,2}/\d{4} \d{1,2}(:\d\d){2} [AP]M")]
    private static partial Regex FileDates();

    [GeneratedRegex(@"^[^\n]*\([A-Z]:\\?\)$")]
    private static partial Regex Drives();

    [GeneratedRegex(@"[^\n:]*\.(hsm|asg|oasg|hss|it|s3m)\b|^[^\n]*\\$", RegexOptions.IgnoreCase)]
    private static partial Regex Paths();

    [GeneratedRegex(@"\d+x\d+")]
    private static partial Regex Resolutions();

    [GeneratedRegex(@"\b[IVX]+$")]
    private static partial Regex Numerals();

    private void Run(Action<MainForm, DrawnTexts> body)
    {
        DrawnTexts? drawn = null;
        List<string> names = [.. Directory.EnumerateFiles(InstalledSave.Root, searchPattern: "*.*", searchOption: SearchOption.AllDirectories)
            .Where(static path => Path.GetExtension(path).Equals(".hsm", comparisonType: StringComparison.OrdinalIgnoreCase)).Select(static path => Path.GetFileNameWithoutExtension(path))];
        try
        {
            WindowLayoutCheck.Boot(640, 480, prepare: (_, settings) =>
            {
                drawn = new();
                settings.Write(LocalizationRuntime.LanguageTagKey, value: "de");
            }, body: (form, _) =>
            {
                drawn!.Watch(form.UI);
                body(form, drawn);
                if (form.UI.Engine.StrategicMapOrNull is { } map)
                {
                    names.Add(map.MapName);
                    names.AddRange(map.Players.GameIds.Select(player => map.Players[player].Name));
                    names.AddRange(map.Players.GameIds.SelectMany(player => map.Players[player].Armies).SelectMany(static army => army.Units).OfType<Hero>().Select(static hero => hero.HeroName));
                }
            });
            output.WriteLine($"{drawn!.Count} texts drawn, {drawn.Plain.Count} without a lookup");
            string[] faults = [.. drawn.Plain.Where(pair => !IsNamed(pair.Key, names: names)).Select(static pair => $"\"{pair.Key}\" in {pair.Value}")];
            Assert.True(faults.Length == 0, userMessage: $"These texts reach the screen without a lookup. Add each to PortText, translate it with PortMessage and add its entries to src/Game/Text. A text that stays as it is belongs to s_named with its reason.\n{string.Join("\n", values: faults)}");
        }
        finally
        {
            drawn?.Dispose();
        }
    }

    private static void Play(MainForm form, DrawnTexts drawn, int days)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        int last = map.Day + days;
        for (int i = 0; i < 20_000 && map.Day < last && map.GameStatus != StrategicMapGameStatus.Terminated; i++)
        {
            Steps(form, drawn, count: 4);
            if (map.SeatedPlayer is { } seated && map.CurrentPlayer == seated && !map.EndTurn())
            {
                CloseWindows(form, drawn);
            }
        }

        Steps(form, drawn, count: 20);
        CloseWindows(form, drawn);
        foreach (PlayerId player in map.Players.GameIds)
        {
            DelphiStringList lines = [];
            map.Players[player].EventLogbook.ListEvents(lines);
            for (int i = 0; i < lines.Count; i++)
            {
                drawn.Add(lines[i]);
            }
        }
    }

    private static void CloseWindows(MainForm form, DrawnTexts drawn)
    {
        for (int i = 0; i < 20; i++)
        {
            WindowControl[] open = [.. form.UI.General.Manager.Children.OfType<WindowControl>().Where(static window => window.Visible && window.Modal)];
            if (open.Length == 0)
            {
                return;
            }

            foreach (WindowControl window in open)
            {
                window.Visible = false;
            }

            Steps(form, drawn, count: 4);
        }
    }

    private static void Steps(MainForm form, DrawnTexts drawn, int count)
    {
        for (int i = 0; i < count; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        Hints(form, drawn);
    }

    // The hint of a control shows after a wait with the mouse over it.
    private static void Hints(MainForm form, DrawnTexts drawn)
    {
        foreach (Control control in form.UI.General.Manager.Children.Where(static window => window.Visible).SelectMany(WindowLayoutCheck.Walk).OfType<Control>())
        {
            for (int i = 0; i < control.ToolTipText.Count; i++)
            {
                drawn.Add(control.ToolTipText[i]);
            }
        }
    }

    // The windows of things of the map.
    private static void Pages(MainForm form, DrawnTexts drawn)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        foreach (City city in SmallPlaceScreenTests.Structures<City>(map).Take(6))
        {
            form.UI.CityScreen.ShowCity(city);
            Pages(form, drawn, window: form.UI.CityScreen.Window);
        }

        foreach (ProductionPlace place in SmallPlaceScreenTests.Structures<ProductionPlace>(map).DistinctBy(static place => place.GetType()))
        {
            form.UI.ProductionScreen.ShowPlace(place);
            Pages(form, drawn, window: form.UI.ProductionScreen.Window);
        }

        foreach (Troop troop in map.Players.GameIds.SelectMany(player => map.Players[player].Armies).SelectMany(static army => army.Units).DistinctBy(static troop => troop.GetName()).Take(40))
        {
            form.UI.General.SelectedUnit = troop;
            form.UI.UnitWindow.ShowUnit();
            Pages(form, drawn, window: form.UI.UnitWindow.MainWindow);
        }
    }

    private static void Pages(MainForm form, DrawnTexts drawn, BaseWindow window)
    {
        Steps(form, drawn, count: 1);
        foreach (TabPanel tabs in WindowLayoutCheck.Walk(window).OfType<TabPanel>().ToArray())
        {
            for (int i = 0; i < tabs.Items.Count; i++)
            {
                tabs.Selected = i;
                Steps(form, drawn, count: 1);
            }
        }

        window.Visible = false;
    }

    // Each window with each control shown, also the pages that are hidden at the start.
    private static void Every(MainForm form, DrawnTexts drawn)
    {
        BaseWindow[] windows = [.. form.UI.General.Manager.Children.OfType<BaseWindow>()];
        foreach (BaseWindow window in windows)
        {
            window.SetVisibleWithoutUpdate(false);
        }

        foreach (BaseWindow window in windows)
        {
            UIComponent[] shown = [.. WindowLayoutCheck.Walk(window).Where(static control => !control.Visible)];
            foreach (UIComponent control in shown)
            {
                control.SetVisibleWithoutUpdate(true);
            }

            window.Redraw = true;
            try
            {
                Steps(form, drawn, count: 2);
            }
            catch (Exception exception) when (exception is NullReferenceException or InvalidOperationException or IndexOutOfRangeException)
            {
                // A window of a unit or a battle cannot draw without one, and the glow of the window for relations starts
                // when that window opens. Pages shows those that matter.
            }

            foreach (UIComponent control in shown)
            {
                control.SetVisibleWithoutUpdate(false);
            }

            window.SetVisibleWithoutUpdate(false);
        }
    }
}
