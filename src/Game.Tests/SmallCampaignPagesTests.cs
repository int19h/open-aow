using System.Reflection;
using Aow.Game.Events;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 778. The pages of a campaign and of the end of a game on an image lower than 480 rows.</summary>
public sealed class SmallCampaignPagesTests
{
    // The fade between the pictures of the faction choice, and the way of the pawns over the map.
    private const int FadeFrameCount = 20;
    private const int PawnFrameCount = 60;

    // One place of the campaign map: the size of its picture.
    private const int PlaceWidth = 29;
    private const int PlaceHeight = 28;

    [InstalledFact]
    public void TheFactionChoiceShowsTheTextAndTheButtons()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            FactionSelectionWindow dialog = OpenFactions(form);
            Window window = form.UI.TitleWindow.MainWindow;
            WindowLayoutCheck.Check(form, window: window, pictureName: "faction");

            // A label has its size and its place after it was shown once.
            ShowBothFactions(form, dialog: dialog);
            string[] full = SortedLayout(dialog.FactionPanel);
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                Assert.Equal((height, (width - 640) / 2), (dialog.FactionPanel.WinHeight, dialog.PictureLeft));
                WindowLayoutCheck.Check(form, window: window, pictureName: "faction");
                ShowBothFactions(form, dialog: dialog);
            }

            // An image as wide as the picture has no room beside it, so the texts stay in their columns.
            WindowLayoutCheck.Resize(form, 640, 372);
            Assert.Equal((640, 0), (dialog.FactionPanel.WinWidth, dialog.PictureLeft));
            ShowBothFactions(form, dialog: dialog);

            WindowLayoutCheck.Resize(form, 640, 480);
            ShowBothFactions(form, dialog: dialog);
            WindowLayoutCheck.AssertSameLayout(full, actual: SortedLayout(dialog.FactionPanel));
            Assert.False(dialog.FactionPanel.Masked);
            Assert.Null(dialog.FactionPanel.TextureArea);
            WindowLayoutCheck.Draw(form, pictureName: "faction-again");
        });

    [InstalledFact]
    public void TheIntroScrollsOverTheFloorAndTheQuestionIsInTheMiddle()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            CampaignJoinDialog dialog = OpenIntro(form, side: 0);
            Panel page = dialog.CharacterGenerationPanel;
            Window window = form.UI.TitleWindow.MainWindow;
            string[] full = SortedLayout(page);
            Steps(form, count: 300);
            WindowLayoutCheck.Check(form, window: window, pictureName: "intro");
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                Assert.Equal((height, height - 100, 100), (page.WinHeight, dialog.ScrollTextView.AbsoluteTop, dialog.ScrollTextView.WinHeight));
                Assert.Equal(height - 480, page.TextureArea!.Value.Top);
                WindowLayoutCheck.Check(form, window: window, pictureName: "intro");
            }

            WindowLayoutCheck.Resize(form, 640, 480);
            Assert.Null(page.TextureArea);
            WindowLayoutCheck.AssertSameLayout(full, actual: SortedLayout(page));

            Click(form, 320, 100);
            Assert.True(dialog.LeaderTypePanel.Visible);
            Assert.Equal(90, dialog.LeaderTypePanel.WinTop);
            WindowLayoutCheck.Check(form, window: window, pictureName: "intro-leader");
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                Assert.Equal((300, (height / 2) - 150), (dialog.LeaderTypePanel.WinHeight, dialog.LeaderTypePanel.WinTop));
                WindowLayoutCheck.Check(form, window: window, pictureName: "intro-leader");
            }

            Tap(form, control: Find(page, name: "DefaultBtn"));
            Assert.True(form.UI.WorldMap.WorldPanel.Visible);
        });

    [InstalledManifestTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void EveryPlaceOfTheCampaignMapIsOnTheImageAndATapChoosesIt(int side)
        => WindowLayoutCheck.Boot(640, 480, body: (form, displayHost) =>
        {
            WorldMap map = OpenCampaignMap(form, side: side);
            WorldMapCampaign campaign = map.Campaign;
            WorldMapCampaignScenario[] places = [.. Enumerable.Range(0, count: campaign.Scenarios.Count).Select(index => WorldMapCampaign.GetCampaignScenario(campaign, index: index))];
            Assert.Equal(42, places.Length);
            List<string> faults = [];
            int choiceCount = 0;
            foreach ((int width, int height) in (IEnumerable<(int Width, int Height)>)[(640, 480), .. WindowLayoutCheck.SmallImages])
            {
                WindowLayoutCheck.Resize(form, width, height);
                int cut = height == 480 ? 0 : 56;

                // Each place once as the only destination. The pawns stand at a place that is far away.
                int here = Array.FindIndex(places, place => place.GetPath(0) is not null);
                List<int> paths = [.. places[here].Paths];
                for (int i = 0; i < places.Length; i++)
                {
                    WorldMapCampaignScenario place = places[i];
                    places[here].Paths.Clear();
                    places[here].Paths.AddRange([place.Id, -1, -1, -1]);
                    EnterPlace(form, index: here);
                    map.PlayerPawnImage.Visible = map.EnemyPawnImage.Visible = false;
                    Image marker = map.Path1Image;
                    Assert.Equal((place.MapX, place.MapY - cut), (marker.WinLeft, marker.WinTop));
                    Assert.Equal((PlaceWidth, PlaceHeight), (marker.WinWidth, marker.WinHeight));
                    CheckPlace(form, marker: marker, index: i, faults: faults, label: $"{width}x{height} place {i}");
                }

                places[here].Paths.Clear();
                places[here].Paths.AddRange(paths);

                // Each real choice, with the pawns, by two taps of a finger.
                displayHost.CursorShown = false;
                Image[] markers = [map.Path1Image, map.Path2Image, map.Path3Image];
                for (int i = 0; i < places.Length; i++)
                {
                    for (int path = 0; path < markers.Length; path++)
                    {
                        if (places[i].GetPath(path) is not { } id)
                        {
                            continue;
                        }

                        EnterPlace(form, index: i);
                        int target = campaign.Scenarios.IndexOfId(id);
                        Tap(form, control: markers[path]);
                        string label = $"{width}x{height} from {i} to {target}";
                        if (campaign.State != WorldMapCampaignState.ChoosePath || map.DescriptionLabel.Text != places[target].PathDescription)
                        {
                            faults.Add($"{label}: the first tap gave {campaign.State} and \"{map.DescriptionLabel.Text}\"");
                        }

                        CheckPlace(form, marker: markers[path], index: target, faults: faults, label: label);
                        choiceCount++;
                    }
                }

                displayHost.CursorShown = true;
            }

            Assert.True(choiceCount > 0);
            Assert.True(faults.Count == 0, userMessage: string.Join('\n', values: faults));
        });

    [InstalledFact]
    public void TheCampaignMapShowsTheButtonsAndTheInfo()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            WorldMap map = OpenCampaignMap(form, side: 0);
            map.Campaign.RaceHistory.AddRange([0, 1, 2]);
            string[] full = SortedLayout(map.WorldPanel);
            Check(form, pictureName: "campaign-map");
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                Assert.Equal((height, 4), (map.WorldPanel.WinHeight, map.SelectLabel.WinTop));
                Check(form, pictureName: "campaign-map");
                Tap(form, control: map.ShowButton);
                Assert.True(map.InfoPanel.Visible);
                Check(form, pictureName: "campaign-info");

                // The word "Allies" ends where the light strip of the picture starts, and the portraits stand on it. On an
                // image that ends above the strip they stand higher, so that they have 30 rows (issue 788).
                int stripTop = Math.Min(378 - 56, val2: map.Ally1Frame.WinTop);
                UIComponent allies = Find(map.InfoPanel, name: "AlliesLnl");
                Assert.True(allies.AbsoluteTop + allies.WinHeight <= stripTop, userMessage: $"{allies.AbsoluteTop}+{allies.WinHeight}");
                Assert.True(height < 358 || stripTop == 378 - 56);
                Assert.InRange(map.Ally1Frame.WinHeight, low: 30, high: 44);
                Assert.Equal(map.HeroFrame.WinTop + map.HeroFrame.WinHeight, map.Ally1Frame.WinTop + map.Ally1Frame.WinHeight);
                Tap(form, control: map.ShowButton);
                Assert.False(map.InfoPanel.Visible);
                Assert.True(map.SelectLabel.Visible);
            }

            WindowLayoutCheck.Resize(form, 640, 480);
            // The places glow, picture after picture.
            WindowLayoutCheck.AssertSameLayout(full, actual: SortedLayout(map.WorldPanel), "/Path1 CurrentImage=", "/Path2 CurrentImage=", "/Path3 CurrentImage=");
            Assert.Null(map.WorldPanel.TextureArea);
            Tap(form, control: map.ShowButton);
            Check(form, pictureName: "campaign-info");
            WindowLayoutCheck.Resize(form, 734, 372);
            Tap(form, control: map.SetButton);
            Assert.True(form.UI.CampaignSettingsDialog.Window.Visible);
        });

    /// <summary>
    /// Issue 788. Show Info writes the same names on the map of both campaigns. No name lies under a button or under a
    /// portrait, and a small image puts no name over another one.
    /// </summary>
    [InstalledManifestTheory]
    [InlineData(0, GameSettings.Language.English)]
    [InlineData(1, GameSettings.Language.English)]
    [InlineData(0, GameSettings.Language.German)]
    [InlineData(0, GameSettings.Language.French)]
    [InlineData(0, GameSettings.Language.Spanish)]
    [InlineData(0, GameSettings.Language.Italian)]
    public void EveryNameOnTheCampaignMapIsClearOfTheButtons(int side, GameSettings.Language language)
        => WindowLayoutCheck.Boot(640, 480, language: language, body: (form, _) =>
        {
            WorldMap map = OpenCampaignMap(form, side: side);
            map.Campaign.RaceHistory.AddRange([0, 1, 2]);
            Tap(form, control: map.ShowButton);
            Assert.True(map.InfoPanel.Visible);
            Label[] names = [.. map.InfoPanel.Children.OfType<Label>()];
            Assert.Equal(29, names.Length);
            UIComponent[] others = [map.QuitButton, map.ShowButton, map.SetButton, map.HeroFrame, map.Ally1Frame, map.Ally2Frame, map.Ally3Frame, Find(map.InfoPanel, name: "Frame")];
            HashSet<string> fullFaults = [.. Faults()];
            List<string> faults = [];
            foreach ((int width, int height) in (IEnumerable<(int Width, int Height)>)[.. WindowLayoutCheck.SmallImages, (640, 330), (640, 340), (640, 347), (640, 348)])
            {
                WindowLayoutCheck.Resize(form, width, height);
                faults.AddRange(Faults().Except(fullFaults).Select(fault => $"{width}x{height} {fault}"));
            }

            Assert.True(faults.Count == 0, userMessage: string.Join('\n', values: faults));

            IEnumerable<string> Faults()
            {
                Rect image = new(0, 0, form.UI.General.Manager.WinWidth, form.UI.General.Manager.WinHeight);
                for (int i = 0; i < names.Length; i++)
                {
                    Rect area = AreaOf(names[i]);
                    if (area.Left < image.Left || area.Top < image.Top || area.Right > image.Right || area.Bottom > image.Bottom)
                    {
                        yield return $"{names[i].Name} is outside";
                    }

                    foreach (UIComponent other in others.Concat(names.Skip(i + 1)))
                    {
                        if (area.Intersect(AreaOf(other)) is { } common && common.Right > common.Left && common.Bottom > common.Top)
                        {
                            yield return $"{names[i].Name} and {other.Name}";
                        }
                    }
                }
            }

            static Rect AreaOf(UIComponent control)
                => new(control.AbsoluteLeft, control.AbsoluteTop, control.AbsoluteLeft + control.WinWidth, control.AbsoluteTop + control.WinHeight);
        });

    [InstalledManifestTheory]
    [InlineData(640, 480)]
    [InlineData(1_024, 768)]
    [InlineData(734, 372)]
    [InlineData(852, 393)]
    [InlineData(720, 360)]
    public void AFingerMarksAPlaceAndGoesThereWithTheSecondTap(int width, int height)
        => WindowLayoutCheck.Boot(width, height, body: (form, displayHost) =>
        {
            WorldMap map = OpenCampaignMap(form, side: 0);
            WorldMapCampaign campaign = map.Campaign;
            int here = Enumerable.Range(0, count: campaign.Scenarios.Count).First(index => WorldMapCampaign.GetCampaignScenario(campaign, index: index) is var place && place.GetPath(0) is not null && place.GetPath(1) is not null);
            WorldMapCampaignScenario current = WorldMapCampaign.GetCampaignScenario(campaign, index: here);
            string DescriptionOf(int path) => WorldMapCampaign.GetCampaignScenario(campaign, index: campaign.Scenarios.IndexOfId(current.GetPath(path)!.Value)).PathDescription;
            EnterPlace(form, index: here);
            bool isSmall = height < 480;
            int descriptionTop = isSmall ? 4 : 60;

            // The mouse: the description while the pointer is on the place, and one click goes.
            Point(form, control: map.Path1Image);
            Assert.Equal(DescriptionOf(0), map.DescriptionLabel.Text);
            Assert.Equal(isSmall ? descriptionTop : 460 - map.DescriptionLabel.WinHeight, actual: map.DescriptionLabel.WinTop);
            Assert.Equal(!isSmall, actual: map.SelectLabel.Visible);
            WindowLayoutCheck.Draw(form, pictureName: "campaign-mouse");
            form.MouseMove(ShiftStates.None, map.WorldPanel.AbsoluteLeft + 600, 150);
            Steps(form, count: 2);
            Assert.Equal("", map.DescriptionLabel.Text);
            Assert.True(map.SelectLabel.Visible);
            Tap(form, control: map.Path1Image);
            Assert.Equal(WorldMapCampaignState.Intro, campaign.State);
            map.CancelClick();
            Steps(form, count: 2);

            // The finger.
            displayHost.CursorShown = false;
            Tap(form, control: map.Path1Image);
            Assert.Equal((WorldMapCampaignState.ChoosePath, DescriptionOf(0)), (campaign.State, map.DescriptionLabel.Text));
            Assert.Equal((descriptionTop, false), (map.DescriptionLabel.WinTop, map.SelectLabel.Visible));
            Check(form, pictureName: "campaign-marked");

            // Its way over the map changes nothing.
            Point(form, control: map.Path2Image);
            Assert.Equal(DescriptionOf(0), map.DescriptionLabel.Text);

            // Another place takes the mark, and a tap beside the places removes it.
            Tap(form, control: map.Path2Image);
            Assert.Equal((WorldMapCampaignState.ChoosePath, DescriptionOf(1)), (campaign.State, map.DescriptionLabel.Text));
            WindowLayoutCheck.Draw(form, pictureName: "campaign-marked-other");
            Click(form, map.WorldPanel.AbsoluteLeft + 600, 150);
            Assert.Equal((WorldMapCampaignState.ChoosePath, ""), (campaign.State, map.DescriptionLabel.Text));
            Assert.True(map.SelectLabel.Visible);
            Tap(form, control: map.Path2Image);
            Assert.Equal((WorldMapCampaignState.ChoosePath, DescriptionOf(1)), (campaign.State, map.DescriptionLabel.Text));

            // A mouse takes over while the place is marked: one click goes.
            displayHost.CursorShown = true;
            Tap(form, control: map.Path1Image);
            Assert.Equal((WorldMapCampaignState.Intro, campaign.Scenarios.IndexOfId(current.GetPath(0)!.Value)), (campaign.State, campaign.NextScenarioId));
            map.CancelClick();
            Steps(form, count: 2);

            displayHost.CursorShown = false;
            Tap(form, control: map.Path2Image);
            Tap(form, control: map.Path2Image);
            Assert.Equal((WorldMapCampaignState.Intro, campaign.Scenarios.IndexOfId(current.GetPath(1)!.Value)), (campaign.State, campaign.NextScenarioId));

            // Both pawns move, and the description of the other faction stands in the same place.
            map.Book.Visible = false;
            typeof(WorldMap).GetField("_pawnTicks", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(map, value: 20);
            campaign.State = WorldMapCampaignState.PlayerPawnMoves;
            string description = WorldMapCampaign.GetCampaignScenario(campaign, index: campaign.NextScenarioId).Description;
            Assert.NotEqual("", description);
            for (int i = 0; i < PawnFrameCount && map.DescriptionLabel.Text != description; i++)
            {
                Steps(form, count: 1);
            }

            Steps(form, count: 5);
            Assert.Equal((WorldMapCampaignState.EnemyPawnMoves, description), (campaign.State, map.DescriptionLabel.Text));
            Assert.Equal((descriptionTop, false), (map.DescriptionLabel.WinTop, map.SelectLabel.Visible));
            WindowLayoutCheck.Draw(form, pictureName: "campaign-moves");
        });

    [InstalledFact]
    public void HoldingAMarkedDestinationKeepsTheCampaignMapOpen()
        => WindowLayoutCheck.Boot(1_212, 480, body: static (form, host) =>
        {
            WorldMap map = OpenCampaignMap(form, side: 0);
            host.CursorShown = false;
            TouchInput input = new(form);
            input.Tap(map.Path1Image);
            Assert.NotEmpty(map.DescriptionLabel.Text);
            string description = map.DescriptionLabel.Text;
            CheckGestures(map.Path1Image.AbsoluteLeft + (PlaceWidth / 2), map.Path1Image.AbsoluteTop + (PlaceHeight / 2));
            CheckGestures(map.WorldPanel.AbsoluteLeft + 600, 150);
            CheckGestures(map.PlayerPawnImage.AbsoluteLeft + 34, map.PlayerPawnImage.AbsoluteTop + 10);
            CheckGestures(map.EnemyPawnImage.AbsoluteLeft + 34, map.EnemyPawnImage.AbsoluteTop + 10);

            // The mark itself survived, so one more tap goes there.
            input.Tap(map.Path1Image);
            Assert.Equal(WorldMapCampaignState.Intro, map.Campaign.State);

            void CheckGestures(int x, int y)
            {
                input.Hold(x, y);
                Assert.Equal((WorldMapCampaignState.ChoosePath, description), (map.Campaign.State, map.DescriptionLabel.Text));
                input.Swipe(x, y);
                Assert.Equal((WorldMapCampaignState.ChoosePath, description), (map.Campaign.State, map.DescriptionLabel.Text));
            }
        });

    [InstalledFact]
    public void ASecondTapOrAMousePressConfirmsTheDestination()
        => WindowLayoutCheck.Boot(1_212, 480, body: static (form, host) =>
        {
            WorldMap map = OpenCampaignMap(form, side: 0);
            host.CursorShown = false;
            TouchInput input = new(form);
            Image place = map.Path1Image;
            input.Tap(place);
            input.Tap(place);
            Assert.Equal(WorldMapCampaignState.Intro, map.Campaign.State);
            map.CancelClick();
            Steps(form, count: 2);

            input.Tap(place);
            Assert.Equal(WorldMapCampaignState.ChoosePath, map.Campaign.State);
            host.CursorShown = true;
            int x = place.AbsoluteLeft + (PlaceWidth / 2);
            int y = place.AbsoluteTop + (PlaceHeight / 2);
            form.MouseDown(MouseButton.Right, shift: ShiftStates.Right, x, y);
            Assert.Equal(WorldMapCampaignState.Intro, map.Campaign.State);
            form.MouseUp(MouseButton.Right, shift: ShiftStates.None, x, y);
        });

    [InstalledFact]
    public void APlaceUnderThePawnOfTheOtherFactionGetsTheTap()
        => WindowLayoutCheck.Boot(734, 372, body: static (form, displayHost) =>
        {
            WorldMap map = OpenCampaignMap(form, side: 0);
            displayHost.CursorShown = false;
            Image place = map.Path1Image;
            Image pawn = map.EnemyPawnImage;
            string placeText = WorldMapCampaign.GetCampaignScenario(map.Campaign, index: map.Campaign.Scenarios.IndexOfId(WorldMapCampaign.GetCampaignScenario(map.Campaign, index: map.Campaign.CurrentScenarioId).GetPath(0)!.Value)).PathDescription;

            // The right part of the pawn, which shows its name, stands on the middle of the place.
            (pawn.WinLeft, pawn.WinTop) = (place.WinLeft - 20, place.WinTop - 20);
            pawn.Priority = place.Priority + 1;
            map.PlayerPawnImage.Visible = false;
            Click(form, pawn.AbsoluteLeft + 34, pawn.AbsoluteTop + 10);
            string pawnText = map.DescriptionLabel.Text;
            Assert.NotEqual("", pawnText);
            Assert.NotEqual(placeText, pawnText);

            Assert.True(pawn.ContainsPoint(place.AbsoluteLeft + (PlaceWidth / 2), place.AbsoluteTop + (PlaceHeight / 2)));
            Tap(form, control: place);
            Assert.Equal((WorldMapCampaignState.ChoosePath, placeText), (map.Campaign.State, map.DescriptionLabel.Text));
            Tap(form, control: place);
            Assert.Equal(WorldMapCampaignState.Intro, map.Campaign.State);
        });

    [InstalledManifestTheory]
    [InlineData(GameOverStatus.Lost)]
    [InlineData(GameOverStatus.Won)]
    public void TheEndOfAGameShowsItsTextAndThenTheResults(GameOverStatus status)
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: (form, _) =>
        {
            StrategicMap map = Map(form);
            Player player = map.Players[map.SeatedPlayer];
            typeof(Player).GetProperty(nameof(Player.GameOverStatus))!.SetValue(player, value: status);
            PyreScreen screen = form.UI.PyreScreen;
            screen.ShowGameOver(new GameOverEventLog(null, holder: form.UI.Engine) { Player = map.SeatedPlayer!.Value }, done: null);
            Steps(form, count: 2);
            string name = status == GameOverStatus.Lost ? "defeat" : "victory";
            Dictionary<int, (int Picture, int Face)> rises = status == GameOverStatus.Lost
                ? new() { [480] = (0, 0), [372] = (108, 0), [393] = (87, 0), [360] = (120, 0), [320] = (160, 0) }
                : new() { [480] = (0, 0), [372] = (56, 18), [393] = (35, 18), [360] = (64, 18), [320] = (104, 18) };
            foreach ((int width, int height) in (IEnumerable<(int Width, int Height)>)[(640, 480), .. WindowLayoutCheck.SmallImages, (640, 480)])
            {
                WindowLayoutCheck.Resize(form, width, height);
                Assert.Equal(height, screen.DeadPanel.WinHeight);
                (int pictureRise, int faceRise) = rises[height];
                Assert.Equal(5 - faceRise, screen.LeaderFaceFrame.WinTop);
                Assert.Equal(-pictureRise, Find(screen.DeadPanel, name: "PyreTop").WinTop);
                foreach (int frame in (ReadOnlySpan<int>)[0, 50, 113, 440])
                {
                    typeof(PyreScreen).GetField("_animationFrame", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(screen, value: frame);
                    WindowLayoutCheck.Draw(form, pictureName: $"{name}-{frame}");
                }
            }

            WindowLayoutCheck.Resize(form, 734, 372);

            // A press closes the page wherever it is: in the middle of the image, on the portrait.
            Click(form, 367, 186);
            ResultsWindow results = form.UI.ResultsWindow;
            Assert.False(screen.DeadPanel.Visible);
            Assert.True(results.ResultsPanel.Visible);
            WindowLayoutCheck.Resize(form, 640, 480);
            string[] full = SortedLayout(results.ResultsPanel);
            Check(form, pictureName: $"results-{name}");
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                Assert.Equal((height, 48, 124), (results.ResultsPanel.WinHeight, results.AxisImage.WinTop, results.AxisImage.WinHeight));
                Assert.Equal(480 - 449, height - results.ContinueButton.WinTop);
                Check(form, pictureName: $"results-{name}");
            }

            WindowLayoutCheck.Resize(form, 640, 480);
            WindowLayoutCheck.AssertSameLayout(full, actual: SortedLayout(results.ResultsPanel));
            WindowLayoutCheck.Resize(form, 720, 360);
            Tap(form, control: results.ContinueButton);
            Assert.False(results.ResultsPanel.Visible);
        });

    private static void ShowBothFactions(MainForm form, FactionSelectionWindow dialog)
    {
        CheckFaction(form, picture: dialog.DarkPanel, start: dialog.LightStartButton, back: dialog.LightBackButton, name: dialog.LightNameLabel, text: dialog.LightTextMemo, pictureName: "faction-keepers");
        CheckFaction(form, picture: dialog.LightPanel, start: dialog.DarkStartButton, back: dialog.DarkBackButton, name: dialog.DarkNameLabel, text: dialog.DarkTextMemo, pictureName: "faction-cult");
    }

    private static void CheckFaction(MainForm form, Panel picture, Button start, Button back, Label name, Memo text, string pictureName)
    {
        Click(form, picture.AbsoluteLeft + (picture.WinWidth / 2), 200);
        Steps(form, count: FadeFrameCount);
        Assert.True(start.Visible);
        WindowLayoutCheck.Check(form, window: form.UI.TitleWindow.MainWindow, pictureName: pictureName);
        Assert.True(name.WinTop + name.WinHeight <= text.WinTop + text.BorderHeight);
        Assert.True(text.WinTop + text.WinHeight < start.WinTop);
        WindowManager manager = form.UI.General.Manager;
        Assert.Equal(manager.IsSmallImage ? 12 : 30, actual: manager.WinHeight - (start.AbsoluteTop + start.WinHeight));
        Tap(form, control: back);
        Steps(form, count: FadeFrameCount);
        Assert.False(start.Visible);
    }

    // A pawn can stand in front of the other one, and its swords can end above a low image. The row of the portraits
    // is a picture behind the buttons of the players. Both are the same on a full image or named in the list.
    private static void Check(MainForm form, string pictureName)
    {
        WindowLayoutCheck.Draw(form, pictureName: pictureName);
        string[] faults = [.. WindowLayoutCheck.Faults(form, window: form.UI.TitleWindow.MainWindow)
            .Where(static fault => !fault.Contains("Pawn Image at", comparisonType: StringComparison.Ordinal) && !fault.Contains("FaceGrid Image at", comparisonType: StringComparison.Ordinal))];
        Assert.True(faults.Length == 0, userMessage: string.Join('\n', values: faults));
    }

    // Presses the place with one click or with the second tap, and closes the book that opens.
    private static void CheckPlace(MainForm form, Image marker, int index, List<string> faults, string label)
    {
        WorldMap map = form.UI.WorldMap;
        WindowManager manager = form.UI.General.Manager;
        if (marker.AbsoluteTop < 0 || marker.AbsoluteTop + marker.WinHeight > manager.WinHeight)
        {
            faults.Add($"{label}: rows {marker.AbsoluteTop} to {marker.AbsoluteTop + marker.WinHeight}");
        }

        // A place that only the other faction visits has no scenario. The game never offers it, so the test asks which
        // control gets the press there.
        if (WorldMapCampaign.GetCampaignScenario(map.Campaign, index: index).FileName.Length == 0)
        {
            (int x, int y) = (marker.AbsoluteLeft + (PlaceWidth / 2), marker.AbsoluteTop + (PlaceHeight / 2));
            if (manager.WindowUnder(x, y) is not { } window || WindowLayoutCheck.PressReceiver(window, x, y) != marker)
            {
                faults.Add($"{label}: another control gets the press");
            }

            return;
        }

        Tap(form, control: marker);
        if (map.Campaign.State != WorldMapCampaignState.Intro || map.Campaign.NextScenarioId != index)
        {
            faults.Add($"{label}: the tap gave {map.Campaign.State} and place {map.Campaign.NextScenarioId}");
        }
    }

    private static void EnterPlace(MainForm form, int index)
    {
        WorldMap map = form.UI.WorldMap;
        map.Book.Visible = false;
        map.Campaign.StartScenario(index, progress: null);
        map.Campaign.State = WorldMapCampaignState.ChoosePath;
        map.UpdateCampaignState();
        Steps(form, count: 1);
    }

    internal static FactionSelectionWindow OpenFactions(MainForm form)
    {
        TitleSceneSizeTests.Step(form);
        form.UI.TitleScene.HideScene();
        _ = typeof(TitleScene).GetMethod("ShowFactionSelection", bindingAttr: BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, parameters: [form.UI.FactionSelectionWindow]);
        form.UI.TitleWindow.TitlePanel.Visible = false;
        Steps(form, count: 2);
        return form.UI.FactionSelectionWindow;
    }

    internal static CampaignJoinDialog OpenIntro(MainForm form, int side)
    {
        FactionSelectionWindow dialog = OpenFactions(form);
        dialog.LStartClick(side);
        Steps(form, count: 2);
        Assert.True(form.UI.CampaignJoinDialog.CharacterGenerationPanel.Visible);
        return form.UI.CampaignJoinDialog;
    }

    internal static WorldMap OpenCampaignMap(MainForm form, int side)
    {
        CampaignJoinDialog dialog = OpenIntro(form, side: side);
        dialog.DefaultBtnClick();
        WorldMap map = form.UI.WorldMap;
        Steps(form, count: 2);
        if (map.Book.Visible)
        {
            map.BookStartClick();
        }

        Steps(form, count: 2);
        Assert.Equal(WorldMapCampaignState.ChoosePath, map.Campaign.State);
        return map;
    }

    private static StrategicMap Map(MainForm form)
    {
        for (int i = 0; i < 60 && form.UI.Engine.StrategicMapOrNull is null; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        form.UI.NewTurnDialog.Window.Visible = false;
        TitleSceneSizeTests.Step(form);
        return form.UI.Engine.StrategicMap;
    }

    // A panel or a pawn that is shown again changes its place among the others.
    private static string[] SortedLayout(BaseWindow window)
        => [.. WindowLayoutCheck.Layout(window).Order(comparer: StringComparer.Ordinal)];

    private static UIComponent Find(UIComponent parent, string name)
        => WindowLayoutCheck.Walk(parent).First(control => control.Name == name);

    private static void Point(MainForm form, UIComponent control)
    {
        form.MouseMove(ShiftStates.None, control.AbsoluteLeft + (control.WinWidth / 2), control.AbsoluteTop + (control.WinHeight / 2));
        Steps(form, count: 2);
    }

    private static void Tap(MainForm form, UIComponent control)
        => Click(form, control.AbsoluteLeft + (control.WinWidth / 2), control.AbsoluteTop + (control.WinHeight / 2));

    private static void Click(MainForm form, int x, int y)
    {
        form.MouseMove(ShiftStates.None, x, y);
        TitleSceneSizeTests.Step(form);
        form.MouseDown(MouseButton.Left, shift: General.IsTouch ? ShiftStates.Left | ShiftStates.Finger | ShiftStates.Tap : ShiftStates.Left, x, y);
        TitleSceneSizeTests.Step(form);
        form.MouseUp(MouseButton.Left, shift: ShiftStates.None, x, y);
        Steps(form, count: 2);
    }

    private static void Steps(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }
}
