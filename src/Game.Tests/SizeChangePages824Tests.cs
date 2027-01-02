using System.Collections.Immutable;
using Aow.Game.Draw;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// An open page or window shows after a new size of the image the same picture as the same page that the player opens at
/// this size (issue 824). A picture that only the opening draws is missing after the change.
/// </summary>
public sealed class SizeChangePages824Tests : SizeChangeTestBase
{
    private const int FadeFrames = 20;

    // The edge of a window and an arrow of a button let the figures of the map through, and these move. They and the few
    // moving pictures of a window take less than this part of the window.
    private const int SmallestMissingPart = 30;

    // The pages that fill the title, in the order of a player who starts a campaign.
    private static readonly ImmutableArray<(string Name, Action<MainForm> Open)> s_campaignPages =
    [
        ("factions", static form => _ = SmallCampaignPagesTests.OpenFactions(form)),
        ("keepers", static form =>
        {
            form.UI.FactionSelectionWindow.DarkPnlMouseDown(MouseButton.Left, shift: default, 1, 1);
            Steps(form, count: FadeFrames);
        }),
        ("back from the keepers", static form =>
        {
            form.UI.FactionSelectionWindow.LBackClick();
            Steps(form, count: FadeFrames);
        }),
        ("cult", static form =>
        {
            form.UI.FactionSelectionWindow.LightPnlMouseDown(MouseButton.Left, shift: default, 1, 1);
            Steps(form, count: FadeFrames);
        }),
        ("story of the cult", static form => form.UI.FactionSelectionWindow.LStartClick(1)),
        ("leader of the cult", static form => form.UI.CampaignJoinDialog.ShowLeaderChoices()),
        ("own leader", static form => form.UI.CampaignJoinDialog.CustomizeLeader()),
        ("story of the keepers", static form =>
        {
            form.UI.LeaderSetupWindow.LeaderPanel.Visible = false;
            _ = SmallCampaignPagesTests.OpenIntro(form, side: 0);
        }),
        ("leader of the keepers", static form => form.UI.CampaignJoinDialog.ShowLeaderChoices()),
        ("campaign map", static form =>
        {
            form.UI.CampaignJoinDialog.CharacterGenerationPanel.Visible = false;
            _ = SmallCampaignPagesTests.OpenCampaignMap(form, side: 0);
        }),
        ("campaign names", static form => form.UI.WorldMap.InfoPanel.Visible = true),
        ("campaign settings", static form =>
        {
            form.UI.WorldMap.InfoPanel.Visible = false;
            form.UI.CampaignSettingsDialog.Window.Visible = true;
        }),
        ("campaign transfer", static form =>
        {
            form.UI.CampaignSettingsDialog.Window.Visible = false;
            _ = BookSmallLayoutTests.OpenTransferScreen(form);
        }),
        ("campaign book", static form =>
        {
            form.UI.CampaignTransferDialog.Book.Visible = false;
            form.UI.WorldMap.Book.Visible = true;
        }),
    ];

    [InstalledFact]
    public void EveryPageOfACampaignShowsItsWholePictureAfterTheChange()
    {
        (int Width, int Height)[] sizes = [.. SizePairs.Select(static pair => pair.Start).Distinct()];
        Dictionary<(string, (int, int)), ushort[]> opened = [];
        foreach ((int width, int height) in sizes)
        {
            WindowLayoutCheck.Boot(width, height, body: (form, _) =>
            {
                foreach ((string name, Action<MainForm> open) in s_campaignPages)
                {
                    open(form);
                    opened.Add((name, (width, height)), value: Shown(form));
                }
            });
        }

        List<string> faults = [];
        WindowLayoutCheck.Boot(sizes[0].Width, sizes[0].Height, body: (form, displayHost) =>
        {
            foreach ((string name, Action<MainForm> open) in s_campaignPages)
            {
                open(form);
                Steps(form, count: 2);
                foreach ((int, int) size in (IEnumerable<(int, int)>)[.. sizes, .. sizes.Reverse()])
                {
                    Turn(form, displayHost, size: size);
                    NoteDifference($"{name} {size}", expected: opened[(name, size)], actual: Shown(form), width: form.UI.General.Manager.WinWidth, faults: faults);
                }
            }
        });
        Assert.True(faults.Count == 0, userMessage: string.Join('\n', values: faults));
    }

    // The battle has its own windows, and the windows of the title and of a campaign do not open over the map. The
    // panels beside the map have their own tests.
    private static readonly ImmutableHashSet<string> s_notOverTheMap =
    [
        nameof(FastBattleWindow), nameof(TitleScene), nameof(IntroScene), nameof(CampaignSettingsDialog), nameof(CampaignTransferDialog),
        nameof(ControlWindow), nameof(InfoWindow), nameof(CombatScanner), nameof(CombatUnitInfo),
    ];

    // These show a picture that moves. What they have of controls is compared, and not the pixels.
    private static readonly ImmutableHashSet<string> s_moving = [nameof(CityScreen), nameof(ProductionScreen)];

    /// <summary>Every window of a game, and with them the ones that only an event opens: a hero or a party joins, a wizard's tower.</summary>
    [InstalledFact]
    public void EveryWindowShowsItsWholePictureAfterTheChange() => BootWorld(1_366, 1_024, body: (form, displayHost) =>
    {
        (int, int)[] sizes = [(744, 1_133), (852, 393), (1_366, 1_024)];
        Dictionary<string, Action> openers = FirstOpening799Tests.Openers(form);
        List<string> faults = [];
        List<string> names = [];
        foreach (Window window in form.UI.General.Manager.Children.OfType<Window>().Where(static window => !window.Visible).ToArray())
        {
            string name = window.Owner!.GetType().Name;
            if (s_notOverTheMap.Contains(name))
            {
                continue;
            }

            names.Add(name);
            Action open = openers.GetValueOrDefault(name, defaultValue: () => window.Visible = true);
            foreach ((int, int) size in sizes)
            {
                open();
                Steps(form, count: 2);
                Turn(form, displayHost, size: size);
                string place = $"{name} {size}";
                if (!window.Visible)
                {
                    faults.Add($"{place}: closed");
                    continue;
                }

                (SizedRectangle keptArea, ushort[] kept) = ShownIn(form, window);
                string[] layout = WindowLayoutCheck.Layout(window);
                window.Visible = false;
                Steps(form, count: 1);
                open();
                Steps(form, count: 2);
                (SizedRectangle openedArea, ushort[] opened) = ShownIn(form, window);
                if (keptArea != openedArea)
                {
                    faults.Add($"{place}: at {keptArea} instead of {openedArea}");
                }
                else if (s_moving.Contains(name))
                {
                    faults.AddRange(WindowLayoutCheck.Layout(window).Except(layout).Select(line => $"{place}: {line}"));
                }
                else if (Enumerable.Range(0, count: kept.Length).Count(index => IsOther(opened[index], kept[index])) > kept.Length / SmallestMissingPart)
                {
                    NoteDifference(place, expected: opened, actual: kept, width: keptArea.Width, faults: faults);
                }

                window.Visible = false;
                Steps(form, count: 1);
            }
        }

        Assert.All((string[])[nameof(HeroJoinDialog), nameof(PartyJoinDialog), nameof(WizardsTowerDialog), nameof(HeroUpgradeDialog), nameof(RealmWindow), nameof(FileDialogWindow)], name => Assert.Contains(name, collection: names));
        Assert.True(faults.Count == 0, userMessage: string.Join('\n', values: faults));
    });

    private static (SizedRectangle Area, ushort[] Pixels) ShownIn(MainForm form, Window window)
    {
        ushort[] shown = Shown(form);
        WindowManager manager = form.UI.General.Manager;
        Rect image = new(0, 0, manager.WinWidth, manager.WinHeight);
        Rect area = WholeRedrawCheck.AreaOf(window).Intersect(image)!.Value;
        ushort[] pixels = [.. Enumerable.Range(area.Top, count: area.Bottom - area.Top).SelectMany(y => shown.AsSpan((y * manager.WinWidth) + area.Left, length: area.Right - area.Left).ToArray())];
        return (new(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top), pixels);
    }

    private static ushort[] Shown(MainForm form)
    {
        form.MouseMove(shift: default, 1, 1);
        Steps(form, count: 2);
        WindowManager manager = form.UI.General.Manager;
        ushort[] pixels = WholeRedrawCheck.Pixels(form);
        WorldMap map = form.UI.WorldMap;
        // The text of the story moves with the time, and the places, the figures and the star of the campaign map do so too.
        UIComponent[] moving = [form.UI.CampaignJoinDialog.ScrollTextView, map.Path1Image, map.Path2Image, map.Path3Image, map.PlayerPawnImage, map.EnemyPawnImage, map.StarImage];
        foreach (Rect area in (IEnumerable<Rect>)[.. WholeRedrawCheck.AnimatedImages(form), .. moving.Where(IsShown).Select(WholeRedrawCheck.AreaOf)])
        {
            for (int y = Math.Max(0, val2: area.Top); y < Math.Min(manager.WinHeight, val2: area.Bottom); y++)
            {
                int left = Math.Clamp(area.Left, min: 0, max: manager.WinWidth);
                // The star is one column wider than its control.
                pixels.AsSpan((y * manager.WinWidth) + left, length: Math.Clamp(area.Right + 1, min: left, max: manager.WinWidth) - left).Clear();
            }
        }

        return pixels;

        static bool IsShown(UIComponent? control) => control is WindowManager or null || (control.Visible && IsShown(control.OwnerComponent));
    }

    private static void NoteDifference(string place, ushort[] expected, ushort[] actual, int width, List<string> faults)
    {
        Assert.Equal(expected.Length, actual.Length);
        (int X, int Y)[] wrong = [.. Enumerable.Range(0, count: actual.Length).Where(index => IsOther(expected[index], actual[index])).Select(index => (X: index % width, Y: index / width))];
        if (wrong.Length > 0)
        {
            faults.Add($"{place}: {wrong.Length} pixels differ, at {wrong.Min(static pixel => pixel.X)},{wrong.Min(static pixel => pixel.Y)} to {wrong.Max(static pixel => pixel.X)},{wrong.Max(static pixel => pixel.Y)}");
        }
    }

    // The ribbons of a book are made from their picture, and the last bit of a color depends on when they were made.
    private static bool IsOther(ushort expected, ushort actual)
        => Math.Abs((expected >> 11) - (actual >> 11)) > 1 || Math.Abs(((expected >> 5) & 0b0011_1111) - ((actual >> 5) & 0b0011_1111)) > 2 || Math.Abs((expected & 0b0001_1111) - (actual & 0b0001_1111)) > 1;

    private static void Steps(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }
}
