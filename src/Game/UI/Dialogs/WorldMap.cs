// Translated from AoWWorldMap.pas.
using System.Globalization;
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Game.Audio;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiStrings;
namespace Aow.Game.UI.Dialogs;

// star image, brightness, path animation, pawn timing, hover, context, completion event, book
// action
public sealed partial class WorldMap(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Memo LeftPageMemo { get; private set; } = null!;
    public Image RightPagePicture { get; private set; } = null!;
    public Panel WorldPanel { get; private set; } = null!;
    public Image Path1Image { get; private set; } = null!;
    public Image Path2Image { get; private set; } = null!;
    public Image Path3Image { get; private set; } = null!;
    public Image PlayerPawnImage { get; private set; } = null!;
    public Image EnemyPawnImage { get; private set; } = null!;
    public Label DescriptionLabel { get; private set; } = null!;
    public Button BackButton { get; private set; } = null!;
    public Button NextButton { get; private set; } = null!;
    public Button CancelButton { get; private set; } = null!;
    public Button BookStartButton { get; private set; } = null!;
    public Label LeftPageLabel { get; private set; } = null!;
    public Memo RightPageMemo { get; private set; } = null!;
    public Label RightPageLabel { get; private set; } = null!;
    public Image LeftPagePicture { get; private set; } = null!;
    public BookWindow Book { get; private set; } = null!;
    public Panel InfoPanel { get; private set; } = null!;
    public Button QuitButton { get; private set; } = null!;
    public Button ShowButton { get; private set; } = null!;
    public Label SelectLabel { get; private set; } = null!;
    public Image StarImage { get; private set; } = null!;
    public Frame HeroFrame { get; private set; } = null!;
    public Frame Ally1Frame { get; private set; } = null!;
    public Frame Ally2Frame { get; private set; } = null!;
    public Frame Ally3Frame { get; private set; } = null!;
    public Button SetButton { get; private set; } = null!;
    public VerticalScrollBar LeftPageScrollBar { get; private set; } = null!;
    public VerticalScrollBar RightPageScrollBar { get; private set; } = null!;

    private int _starImageValue;
    /// <summary>The star of the scenario pulses between these two intensities.</summary>
    private const int LowestStarIntensity = 50;
    private const int HighestStarIntensity = 100;

    /// <summary>A pawn moves from one scenario to the next in this many updates.</summary>
    private const int PawnMoveTicks = 20;

    /// <summary>The open book shows two pages of the campaign.</summary>
    private const int PagesPerSpread = 2;

    /// <summary>The paths 0 to 2 of a scenario are the choices of the player. The next one tells where the enemy stands.</summary>
    private const int EnemyPathIndex = 3;

    /// <summary>The WorldMap cells of a path button: two pictures that blink for each faction, and a ring between them.</summary>
    private const int PathPictureBase = 2;
    private const int PathPicturesPerFaction = 3;

    /// <summary>The WorldMap cell with the pawn of faction 0. The pawn of the other faction is the next cell.</summary>
    private const int PawnPictureBase = 7;

    /// <summary>The leader learns this many spheres for each race that the campaign has led.</summary>
    private const int NewSpheresPerRace = 2;

    private int _starStep;
    private int _starIntensity;
    private int _pathFrame;
    private int _pathDelay;
    private int _pawnTicks;
    private int _enemyDelay;
    private bool _descriptionHandled;

    public EngineObject? BookContext { get; set; }

    private NotifyEvent<object>? _bookClosed;

    internal void SetBookClosedHandler(NotifyEvent<object>? handler) => _bookClosed = handler;

    // Reports the book that is open before another one takes its window.
    internal void CloseBookForNextLog() => EventWindows.CloseForNextLog(Book, holdsLog: () => _bookClosed is not null, finish: BookClosed);

    public PageAction BookAction { get; set; }

    // The world map screen runs while the engine holds a world map campaign.
    // AoWWorldMap.pas:152
    public WorldMapCampaign Campaign => UI.Engine.Campaign!;

    public WorldMapCampaign? CampaignOrNull => UI.Engine.Campaign;

    // AoWWorldMap.pas:157
    public void UpdateCampaignState()
    {
        if (CampaignOrNull is not null)
        {
            int index;
            switch (Campaign.State)
            {
                case WorldMapCampaignState.Outro:
                    {
                        WorldMapCampaign campaign = Campaign;
                        bool condition = !IsEmpty(GetCampaignPage(WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId).OutroPages, index: 0).ImageLibrary);
                        if (!condition)
                        {
                            condition = GetCampaignPage(WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId).OutroPages, index: 0).Text.Count > 0;
                        }

                        if (condition)
                        {
                            _ = RtlHost.Files.SetCurrentDirectory($"{UI.Engine.StartupDirectory}\\Int\\Scenes");
                            WorldMapCampaignScenario campaignScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId);
                            CampaignScenarioPage campaignPage = GetCampaignPage(campaignScenario.OutroPages, index: campaign.Page);
                            LeftPageLabel.Text = campaignPage.Heading;
                            CampaignScenarioPage worldMapCampaignPage = GetCampaignPage(campaignScenario.OutroPages, index: campaign.Page + 1);
                            RightPageLabel.Text = worldMapCampaignPage.Heading;
                            LeftPageMemo.Items.Assign(campaignPage.Text);
                            RightPageMemo.Items.Assign(worldMapCampaignPage.Text);
                            _starIntensity = LowestStarIntensity;
                            _starStep = 1;
                            switch (campaignScenario.MapKind)
                            {
                                case 0:
                                    WorldPanel.ImageLibraryIndexTexture = 0;
                                    _starImageValue = 13;
                                    break;
                                case 1:
                                    WorldPanel.ImageLibraryIndexTexture = 10;
                                    _starImageValue = 14;
                                    break;
                                case 2:
                                    WorldPanel.ImageLibraryIndexTexture = 11;
                                    _starImageValue = 15;
                                    break;
                                default:
                                    break;
                            }

                            if (IsEmpty(GetCampaignPage(campaignScenario.OutroPages, index: campaign.Page).ImageLibrary))
                            {
                                // Without a library the picture shows nothing.
                                LeftPagePicture.ImageLibrary = null;
                            }
                            else
                            {
                                CampaignScenarioPage leftPicturePage = GetCampaignPage(campaignScenario.OutroPages, index: campaign.Page);
                                UI.Graphics.BookLeftPage.LoadFromFile(leftPicturePage.ImageLibrary);
                                LeftPagePicture.ImageLibrary = UI.Graphics.BookLeftPage;
                                LeftPagePicture.CurrentImage = leftPicturePage.ImageIndex;
                                LeftPagePicture.WinWidth = 0;
                                LeftPagePicture.WinHeight = 0;
                                LeftPagePicture.Visible = true;
                            }

                            if (IsEmpty(GetCampaignPage(campaignScenario.OutroPages, index: campaign.Page + 1).ImageLibrary))
                            {
                                // Without a library the picture shows nothing.
                                RightPagePicture.ImageLibrary = null;
                            }
                            else
                            {
                                CampaignScenarioPage rightPicturePage = GetCampaignPage(campaignScenario.OutroPages, index: campaign.Page + 1);
                                UI.Graphics.BookRightPage.LoadFromFile(rightPicturePage.ImageLibrary);
                                RightPagePicture.ImageLibrary = UI.Graphics.BookRightPage;
                                RightPagePicture.CurrentImage = rightPicturePage.ImageIndex;
                                RightPagePicture.WinWidth = 0;
                                RightPagePicture.WinHeight = 0;
                                RightPagePicture.Visible = true;
                            }

                            BackButton.Visible = campaign.Page > 0;
                            if (Campaign.Page == WorldMapCampaignScenario.IntroOutroPageCount - PagesPerSpread)
                            {
                                NextButton.Visible = false;
                            }
                            else
                            {
                                bool test = !IsEmpty(GetCampaignPage(campaignScenario.OutroPages, index: campaign.Page + PagesPerSpread).ImageLibrary);
                                if (!test)
                                {
                                    test = GetCampaignPage(campaignScenario.OutroPages, index: campaign.Page + PagesPerSpread).Text.Count > 0;
                                }

                                NextButton.Visible = test;
                            }

                            BookStartButton.Visible = !NextButton.Visible;
                            CancelButton.Visible = false;
                            BookWindow bookWindow = Book;
                            bookWindow.IsHidden = true;
                            bookWindow.Visible = true;

                            SetButton.Visible = false;
                            ShowButton.Visible = false;
                            QuitButton.Visible = false;
                            _ = (Book.BackSurface?.Clear(Book.MaskColor));

                            if (UI.TitleWindow.MainWindow.Visible)
                            {
                                UI.General.Manager.OverlayPriority = WindowManager.FullScreenOverlayPriority;
                            }
                        }
                        else
                        {
                            campaign.State += 1;
                            UpdateCampaignState();
                        }

                        break;
                    }
                case WorldMapCampaignState.ChoosePath:
                    {
                        SetButton.Visible = true;
                        ShowButton.Visible = true;
                        QuitButton.Visible = true;
                        Book.Visible = false;
                        PlayerPawnImage.Visible = true;
                        EnemyPawnImage.Visible = true;
                        WorldMapCampaign campaign = Campaign;
                        WorldMapCampaignScenario campaignScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId);
                        PlayerPawnImage.WinLeft = campaignScenario.MapX - 25;
                        PlayerPawnImage.WinTop = campaignScenario.MapY - 65;
                        int? path = campaignScenario.GetPath(EnemyPathIndex);
                        if (IndexOfScenario(Campaign, pathId: path) is { } enemyIndex)
                        {
                            WorldMapCampaignScenario enemyScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index: enemyIndex);
                            EnemyPawnImage.WinLeft = enemyScenario.MapX - 25;
                            EnemyPawnImage.WinTop = enemyScenario.MapY - 65;
                        }

                        {
                            if (PlayerPawnImage.WinTop > EnemyPawnImage.WinTop)
                            {
                                PlayerPawnImage.Priority = 10;
                                EnemyPawnImage.Priority = 5;
                            }
                            else
                            {
                                PlayerPawnImage.Priority = 5;
                                EnemyPawnImage.Priority = 10;
                            }
                        }

                        if (campaignScenario.GetPath(0) is { } firstPathId)
                        {
                            Path1Image.Visible = true;
                            Path1Image.CurrentImage = (campaign.Faction * PathPicturesPerFaction) + _pathFrame + PathPictureBase;
                            index = Campaign.Scenarios.IndexOfId(firstPathId);
                            WorldMapCampaignScenario pathScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index);
                            Path1Image.WinLeft = pathScenario.MapX;
                            Path1Image.WinTop = pathScenario.MapY;
                        }
                        else
                        {
                            Path1Image.Visible = false;
                        }

                        if (campaignScenario.GetPath(1) is { } secondPathId)
                        {
                            Path2Image.Visible = true;
                            Path2Image.CurrentImage = (campaign.Faction * PathPicturesPerFaction) + _pathFrame + PathPictureBase;
                            index = Campaign.Scenarios.IndexOfId(secondPathId);
                            WorldMapCampaignScenario pathScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index);
                            Path2Image.WinLeft = pathScenario.MapX;
                            Path2Image.WinTop = pathScenario.MapY;
                        }
                        else
                        {
                            Path2Image.Visible = false;
                        }

                        if (campaignScenario.GetPath(2) is { } thirdPathId)
                        {
                            Path3Image.Visible = true;
                            Path3Image.CurrentImage = (campaign.Faction * PathPicturesPerFaction) + _pathFrame + PathPictureBase;
                            index = Campaign.Scenarios.IndexOfId(thirdPathId);
                            WorldMapCampaignScenario pathScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index);
                            Path3Image.WinLeft = pathScenario.MapX;
                            Path3Image.WinTop = pathScenario.MapY;
                        }
                        else
                        {
                            Path3Image.Visible = false;
                        }

                        if (!Path1Image.Visible && !Path2Image.Visible && !Path3Image.Visible)
                        {
                            UI.TitleWindow.TitlePanel.Visible = false;
                            UI.TitleWindow.TitlePanel.Redraw = false;
                            UI.TitleWindow.MainWindow.Visible = false;
                            UI.TaskBar.TaskWindow.Visible = false;
                            WorldPanel.Visible = false;
                            Book.Visible = false;
                            UI.Engine.CloseCampaign();
                            UI.TitleScene.ResetScene();
                            UI.TitleScene.ShowScene(true);
                        }

                        break;
                    }
                case WorldMapCampaignState.Intro:
                    {
                        WorldMapCampaign campaign = Campaign;
                        bool passed = !IsEmpty(GetCampaignPage(WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.NextScenarioId).IntroPages, index: 0).ImageLibrary);
                        if (!passed)
                        {
                            passed = GetCampaignPage(WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.NextScenarioId).IntroPages, index: 0).Text.Count > 0;
                        }

                        if (passed)
                        {
                            SetButton.Visible = false;
                            ShowButton.Visible = false;
                            QuitButton.Visible = false;
                            ShowIntroPages(Campaign.NextScenarioId);
                        }
                        else
                        {
                            _pawnTicks = PawnMoveTicks;
                            Book.Visible = false;
                            SetButton.Visible = false;
                            ShowButton.Visible = false;
                            QuitButton.Visible = false;
                            campaign.State += 1;
                            UpdateCampaignState();
                        }

                        break;
                    }
                case WorldMapCampaignState.Transfer:
                    if (UI.CampaignTransferDialog.Execute())
                    {
                        SetButton.Visible = false;
                        ShowButton.Visible = false;
                        QuitButton.Visible = false;
                    }
                    else
                    {
                        Campaign.ResetNextScenario();
                        Campaign.State = WorldMapCampaignState.ChoosePath;
                        UpdateCampaignState();
                    }

                    break;
                case WorldMapCampaignState.NewSpheres:
                    {
                        WorldMapCampaign campaign = Campaign;
                        WorldMapCampaignScenario campaignScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.NextScenarioId);
                        string previewFile = FileBoundary.ReadName($"{UI.Engine.StartupDirectory}Scenario\\Campaign\\{campaignScenario.FileName}");
                        (StrategicMap? preview, FileLogRecord? recorded) = UI.Engine.CreatePreviewHsm<StrategicMap>(previewFile, profile: GameProfile.WorldMap);
                        if (preview is not null)
                        {
                            index = preview.Players.IndexOfPlayerType(PlayerType.Human);
                            bool test = index != -1 && Campaign.RaceHistory.Count > 0;
                            if (test)
                            {
                                Player? player = preview.Players[index];
                                test = Campaign.RaceHistory.IndexOf((byte)RaceNumber.ToOriginal(player.PlayerRace)) == -1;
                            }

                            // The join dialog gave the campaign its leader before the first map.
                            if (test && Campaign.TransferSettings.Leader!.SphereCount < (Campaign.RaceHistory.Count * NewSpheresPerRace) + 3)
                            {
                                ShowSpheres();
                            }
                            else
                            {
                                campaign.State += 1;
                            }

                            preview.Dispose();
                        }
                        else
                        {
                            UI.FileDialogWindow.PresentLoadFailure(previewFile, recorded: recorded);
                            Campaign.ResetNextScenario();
                            Campaign.State = WorldMapCampaignState.ChoosePath;
                            UpdateCampaignState();
                        }

                        break;
                    }
                case WorldMapCampaignState.LoadScenario:
                    {
                        WorldMapCampaign campaign = Campaign;
                        if (!IsEmpty(WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.NextScenarioId).FileName))
                        {
                            int? nextScenario = campaign.NextScenarioId;
                            if (!RtlHost.Files.SetCurrentDirectory($"{UI.Engine.StartupDirectory}Scenario\\Campaign\\"))
                            {
                                string closed = WorldMapCampaign.GetCampaignScenario(Campaign, index: nextScenario).FileName;
                                FileLogRecord closedFailure = FileBoundary.RecordLoadFailure(closed, profile: GameProfile.WorldMap, operation: "open", error: new DirectoryNotFoundException("The campaign folder did not open."));
                                UI.FileDialogWindow.PresentLoadFailure(closed, recorded: closedFailure);
                                Campaign.ResetNextScenario();
                                Campaign.State = WorldMapCampaignState.ChoosePath;
                                UpdateCampaignState();
                                break;
                            }

                            WorldMapCampaignScenario campaignScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index: nextScenario);
                            string scenarioFile = FileBoundary.ReadName(campaignScenario.FileName);
                            (bool Loaded, FileLogRecord? Record) loaded = General.LoadGame(UI.General, name: scenarioFile);
                            if (loaded.Loaded)
                            {
                                campaign.State += 1;
                                Campaign.StartScenario(nextScenario, progress: null);
                                UI.TitleWindow.TitlePanel.Visible = true;
                                WorldPanel.Visible = false;
                                Campaign.SetupScenario();
                                General.StartGame(UI.General);
                            }
                            else
                            {
                                UI.FileDialogWindow.PresentLoadFailure(scenarioFile, recorded: loaded.Record);
                                Campaign.ResetNextScenario();
                                Campaign.State = WorldMapCampaignState.ChoosePath;
                                UpdateCampaignState();
                            }

                            UI.WorldMap.DescriptionLabel.Text = "";
                        }
                        else
                        {
                            UI.WorldMap.DescriptionLabel.Text = "";
                            Campaign.State = WorldMapCampaignState.Outro;
                            UpdateCampaignState();
                        }

                        break;
                    }
                case WorldMapCampaignState.History:
                    ShowIntroPages(Campaign.CurrentScenarioId);
                    break;
                case WorldMapCampaignState.PlayerPawnMoves:
                case WorldMapCampaignState.EnemyPawnMoves:
                case WorldMapCampaignState.Playing:
                default:
                    break;
            }
        }
    }

    // AoWWorldMap.pas:347
    public void ShowIntroPages(int? index)
    {
        _ = RtlHost.Files.SetCurrentDirectory($"{UI.Engine.StartupDirectory}Int\\Scenes");
        WorldMapCampaignScenario campaignScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index);
        WorldMapCampaign campaign = Campaign;
        CampaignScenarioPage campaignPage = GetCampaignPage(campaignScenario.IntroPages, index: campaign.Page);
        LeftPageLabel.Text = campaignPage.Heading;
        CampaignScenarioPage worldMapCampaignPage = GetCampaignPage(campaignScenario.IntroPages, index: campaign.Page + 1);
        RightPageLabel.Text = worldMapCampaignPage.Heading;
        LeftPageMemo.Items.Assign(campaignPage.Text);
        RightPageMemo.Items.Assign(worldMapCampaignPage.Text);
        LeftPageScrollBar.Position = 0;
        RightPageScrollBar.Position = 0;
        if (IsEmpty(campaignPage.ImageLibrary))
        {
            // Without a library the picture shows nothing.
            LeftPagePicture.ImageLibrary = null;
        }
        else
        {
            UI.Graphics.BookLeftPage.LoadFromFile(campaignPage.ImageLibrary);
            LeftPagePicture.ImageLibrary = UI.Graphics.BookLeftPage;
            LeftPagePicture.CurrentImage = campaignPage.ImageIndex;
            LeftPagePicture.WinWidth = 0;
            LeftPagePicture.WinHeight = 0;
            LeftPagePicture.Visible = true;
        }

        if (IsEmpty(worldMapCampaignPage.ImageLibrary))
        {
            // Without a library the picture shows nothing.
            RightPagePicture.ImageLibrary = null;
        }
        else
        {
            UI.Graphics.BookRightPage.LoadFromFile(worldMapCampaignPage.ImageLibrary);
            RightPagePicture.ImageLibrary = UI.Graphics.BookRightPage;
            RightPagePicture.CurrentImage = worldMapCampaignPage.ImageIndex;
            RightPagePicture.WinWidth = 0;
            RightPagePicture.WinHeight = 0;
            RightPagePicture.Visible = true;
        }

        BackButton.Visible = campaign.Page > 0;
        if (campaign.Page == WorldMapCampaignScenario.IntroOutroPageCount - PagesPerSpread)
        {
            NextButton.Visible = false;
        }
        else
        {
            CampaignScenarioPage nextPage = GetCampaignPage(campaignScenario.IntroPages, index: campaign.Page + PagesPerSpread);
            bool condition = !IsEmpty(nextPage.ImageLibrary);
            if (!condition)
            {
                condition = nextPage.Text.Count > 0;
            }

            NextButton.Visible = condition;
        }

        bool test = !NextButton.Visible || Campaign.State == WorldMapCampaignState.History;
        BookStartButton.Visible = test;
        CancelButton.Visible = WorldPanel.Visible;
        BookWindow bookWindow = Book;
        bookWindow.IsHidden = true;
        bookWindow.Visible = true;

        _ = (Book.BackSurface?.Clear(Book.MaskColor));

        if (UI.TitleWindow.MainWindow.Visible)
        {
            UI.General.Manager.OverlayPriority = WindowManager.FullScreenOverlayPriority;
        }
    }

    // AoWWorldMap.pas:404
    public void ShowSpheres()
    {
        WorldPanel.Visible = false;
        // The join dialog gave the campaign its leader before the first map.
        int picks = Campaign.TransferSettings.Leader!.SpherePicksMax;
        LeaderSetupControl control = new(null, done: SpheresDone) { Holder = UI.Engine };
        WorldMapCampaign campaign = Campaign;
        control.Leader.Assign(campaign.TransferSettings.Leader, UI.Engine);
        control.Leader.SetSpherePicksMax(checked(picks + NewSpheresPerRace));
        control.OriginalLeader.Assign(control.Leader, UI.Engine);
        control.Mode = LeaderSetupModes.Spheres;
        UI.LeaderSetupWindow.Execute(control);
        UI.LeaderSetupWindow.ClearButton.Visible = false;
        UI.LeaderSetupWindow.DefaultButton.Visible = false;
        UI.LeaderSetupWindow.PreviousButton.Visible = false;
        UI.LeaderSetupWindow.SetFixedSpheres(picks);
        string format = AbilityRules.Format(UI.Engine.TranslateResourceString(s_assignNewSpheresFormat), arguments: [NewSpheresPerRace.ToString(CultureInfo.InvariantCulture)]);
        UI.LeaderSetupWindow.Phase3Header.Text = format;
        UI.LeaderSetupWindow.LeaderPanel.ImageLibraryTexture = UI.Graphics.WorldMap;
        UI.LeaderSetupWindow.LeaderPanel.ImageLibraryIndexTexture = 0;
    }

    // AoWWorldMap.pas:386
    public void SpheresDone(LeaderSetupControl sender)
    {
        LeaderSetupControl leaderSetupControl = sender;
        if (leaderSetupControl.Status == LeaderSetupControl.LeaderSetupStatus.Done)
        {
            Leader leader = leaderSetupControl.OriginalLeader.Copy<Leader>(UI.Engine);
            // The join dialog gave the campaign its leader before the first map.
            for (int i = Campaign.TransferSettings.Leader!.SphereCount, last = leader.SphereCount - 1; i <= last; i++)
            {
                MagicSphere sphere = leader.GetSpheres(i);
                Campaign.TransferSettings.SelectedSpheres.Add(((int)sphere).TruncateToByte());
            }

            WorldPanel.Visible = true;
            WorldMapCampaign campaign = Campaign;
            campaign.State += 1;
            UpdateCampaignState();
        }
    }

    // AoWWorldMap.pas:428
    public void BookClosed()
    {
        NotifyEvent<object>? done = _bookClosed;
        EngineObject? context = BookContext;
        _bookClosed = null;
        BookContext = null;
        // The handler and the log are set together.
        done?.Invoke(context!);

        UI.General.Manager.OverlayPriority = 0;
    }

    // AoWWorldMap.pas:146
    public void ResetCampaign()
    {
        Campaign.State = WorldMapCampaignState.Outro;
        Campaign.Page = 0;
        InfoPanel.Visible = false;
        string showInfo = UI.Engine.TranslateResourceString(s_showInfoText);
        ShowButton.Text = showInfo;
    }

    // AoWWorldMap.pas:151
    public void ShowCampaignHistory()
    {
        Campaign.State = WorldMapCampaignState.History;
        Campaign.Page = 0;
        WorldMapCampaign campaign = Campaign;
        WorldMapCampaignScenario scenario = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId);
        while (true)
        {
            bool condition = scenario.IntroPages.Count > Campaign.Page + PagesPerSpread;
            if (condition)
            {
                bool test = !IsEmpty(GetCampaignPage(scenario.IntroPages, index: campaign.Page + PagesPerSpread).ImageLibrary);
                if (!test)
                {
                    test = GetCampaignPage(scenario.IntroPages, index: campaign.Page + PagesPerSpread).Text.Count > 0;
                }

                condition = test;
            }

            if (!condition)
            {
                break;
            }

            campaign.Page += PagesPerSpread;
        }

        ShowIntroPages(Campaign.CurrentScenarioId);
    }

    // AoWWorldMap.pas:442
    public void BackClick()
    {
        BackButton.CaptureInput = false;
        NextButton.CaptureInput = false;
        Button button = BookStartButton;
        button.CaptureInput = false;
        button.Visible = false;

        Book.IsDrawn = false;
        _ = (Book.BackSurface?.Clear(Book.MaskColor));

        _ = AudioPlayback.PlaySample("Sfx\\Int\\Pagef1.wav");
        BookAction = PageAction.BackClicked;
    }

    // AoWWorldMap.pas:863
    public void WorldMapCreate() => RegisterWorldMapCampaign(UI.Engine);

    // AoWWorldMap.pas:461
    public void NextStartClick()
    {
        BackButton.CaptureInput = false;
        NextButton.CaptureInput = false;
        BookStartButton.CaptureInput = false;
        _ = AudioPlayback.PlaySample("Sfx\\Int\\Pagef1.wav");
        BookAction = PageAction.NextClicked;
    }

    // AoWWorldMap.pas:471
    public void WorldPnlUpdate()
    {
        if (WorldPanel.Visible && !Book.Visible)
        {
            Path1Image.IsDrawn = false;
            Path2Image.IsDrawn = false;
            Path3Image.IsDrawn = false;
            PlayerPawnImage.IsDrawn = false;
            EnemyPawnImage.IsDrawn = false;
            _pathDelay -= 1;
            if (_pathDelay < 1)
            {
                _pathDelay = 5;
                int frame = 1 - _pathFrame;
                _pathFrame = frame;
                WorldMapCampaign campaign = Campaign;
                Path1Image.CurrentImage = (campaign.Faction * PathPicturesPerFaction) + frame + PathPictureBase;
                Path2Image.CurrentImage = (campaign.Faction * PathPicturesPerFaction) + _pathFrame + PathPictureBase;
                Path3Image.CurrentImage = (campaign.Faction * PathPicturesPerFaction) + _pathFrame + PathPictureBase;
            }

            if (Campaign.State == WorldMapCampaignState.PlayerPawnMoves)
            {
                if (_pawnTicks > 0)
                {
                    WorldMapCampaign campaign = Campaign;
                    WorldMapCampaignScenario nextScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.NextScenarioId);
                    WorldMapCampaignScenario currentScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId);
                    PlayerPawnImage.WinLeft = ((nextScenario.MapX - currentScenario.MapX) * (PawnMoveTicks - _pawnTicks) / (PawnMoveTicks - 1)) + currentScenario.MapX - 25;
                    PlayerPawnImage.WinTop = ((nextScenario.MapY - currentScenario.MapY) * (PawnMoveTicks - _pawnTicks) / (PawnMoveTicks - 1)) + currentScenario.MapY - 65;
                    if (PlayerPawnImage.WinTop > EnemyPawnImage.WinTop)
                    {
                        PlayerPawnImage.Priority = 10;
                        EnemyPawnImage.Priority = 5;
                    }
                    else
                    {
                        PlayerPawnImage.Priority = 5;
                        EnemyPawnImage.Priority = 10;
                    }
                }
                else
                {
                    _pawnTicks = PawnMoveTicks;
                    _enemyDelay = 30;
                    WorldMapCampaign campaign = Campaign;
                    campaign.State += 1;
                    WorldMapCampaignScenario campaignScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.NextScenarioId);
                    if (DescriptionLabel.Text != campaignScenario.Description)
                    {
                        DescriptionLabel.Text = campaignScenario.Description;
                        DescriptionLabel.WinTop = 460 - DescriptionLabel.WinHeight;

                        _descriptionHandled = true;
                    }
                }

                _pawnTicks -= 1;
            }

            if (Campaign.State == WorldMapCampaignState.EnemyPawnMoves)
            {
                if (_pawnTicks > 0)
                {
                    _descriptionHandled = true;
                    WorldMapCampaign campaign = Campaign;
                    int? path = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId).GetPath(EnemyPathIndex);
                    int? nextPath = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.NextScenarioId).GetPath(EnemyPathIndex);
                    if (IndexOfScenario(Campaign, pathId: path) is { } startIndex && IndexOfScenario(Campaign, pathId: nextPath) is { } endIndex)
                    {
                        WorldMapCampaignScenario endScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index: endIndex);
                        WorldMapCampaignScenario startScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index: startIndex);
                        EnemyPawnImage.WinLeft = ((endScenario.MapX - startScenario.MapX) * (PawnMoveTicks - _pawnTicks) / (PawnMoveTicks - 1)) + startScenario.MapX - 25;
                        EnemyPawnImage.WinTop = ((endScenario.MapY - startScenario.MapY) * (PawnMoveTicks - _pawnTicks) / (PawnMoveTicks - 1)) + startScenario.MapY - 65;
                        if (PlayerPawnImage.WinTop > EnemyPawnImage.WinTop)
                        {
                            PlayerPawnImage.Priority = 10;
                            EnemyPawnImage.Priority = 5;
                        }
                        else
                        {
                            PlayerPawnImage.Priority = 5;
                            EnemyPawnImage.Priority = 10;
                        }
                    }
                }
                else
                {
                    if (_enemyDelay > 0)
                    {
                        _enemyDelay -= 1;
                    }
                    else
                    {
                        WorldMapCampaign campaign = Campaign;
                        campaign.State += 1;
                        UpdateCampaignState();
                    }
                }

                _pawnTicks -= 1;
            }
        }
    }

    // AoWWorldMap.pas:566
    public void Path1MouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (!Book.Visible)
        {
            if (Campaign.State == WorldMapCampaignState.ChoosePath)
            {
                DescriptionLabel.Text = "";
                SelectCampaignPath(Campaign, index: 0);
                UpdateCampaignState();
            }
        }
    }

    // AoWWorldMap.pas:578
    public void Path2MouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (!Book.Visible)
        {
            if (Campaign.State == WorldMapCampaignState.ChoosePath)
            {
                DescriptionLabel.Text = "";
                SelectCampaignPath(Campaign, index: 1);
                UpdateCampaignState();
            }
        }
    }

    // AoWWorldMap.pas:590
    public void Path3MouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (!Book.Visible)
        {
            if (Campaign.State == WorldMapCampaignState.ChoosePath)
            {
                DescriptionLabel.Text = "";
                SelectCampaignPath(Campaign, index: 2);
                UpdateCampaignState();
            }
        }
    }

    // AoWWorldMap.pas:602
    public void CancelClick()
    {
        Campaign.ResetNextScenario();
        Campaign.State = WorldMapCampaignState.ChoosePath;
        _ = AudioPlayback.PlaySample("Sfx\\Int\\BookClse.wav");
        UpdateCampaignState();
    }

    // AoWWorldMap.pas:611. Bound to the player pawn.
    public void PPawnMouseDown(Image sender, MouseButton button, ShiftStates shift, int x, int y)
    {
        if (x > 20)
        {
            if (Campaign.State == WorldMapCampaignState.ChoosePath)
            {
                Campaign.State = WorldMapCampaignState.Outro;
                Campaign.Page = 0;
                UpdateCampaignState();
            }
        }

        // { Original hit test uses X. }
        sender.Handled = false;
    }

    // AoWWorldMap.pas:611. Bound to the enemy pawn.
    public void EPawnMouseDown(Image sender, MouseButton button, ShiftStates shift, int x, int y) => sender.Handled = false;

    // AoWWorldMap.pas:624. Bound to the player pawn.
    public void PPawnMouseMove(Image sender, ShiftStates shift, int x, int y)
    {
        string description = "";
        // { Original hit test uses X. }
        if (x > 20)
        {
            if (Campaign.State == WorldMapCampaignState.ChoosePath)
            {
                description = UI.Engine.TranslateResourceString(s_viewSummaryText);
            }
        }

        ShowPawnDescription(sender, description);
    }

    // AoWWorldMap.pas:624. Bound to the enemy pawn.
    public void EPawnMouseMove(Image sender, ShiftStates shift, int x, int y)
    {
        string description = "";
        // { Original hit test uses X. }
        if (x > 20)
        {
            if (Campaign.State == WorldMapCampaignState.ChoosePath)
            {
                description = Campaign.Faction == 0
                    ? UI.Engine.TranslateResourceString(LobbyText.CultOfStormsText)
                    : UI.Engine.TranslateResourceString(LobbyText.KeepersText);
            }
        }

        ShowPawnDescription(sender, description);
    }

    // AoWWorldMap.pas:624. The label update both pawn moves share.
    private void ShowPawnDescription(Image pawn, string description)
    {
        if (DescriptionLabel.Text != description && !IsEmpty(description))
        {
            DescriptionLabel.Text = description;
            DescriptionLabel.WinTop = 460 - DescriptionLabel.WinHeight;
        }

        _descriptionHandled = true;
        pawn.Handled = false;
    }

    // AoWWorldMap.pas:643
    public void Path1MouseMove(ShiftStates shift, int x, int y)
    {
        if (Campaign.State == WorldMapCampaignState.ChoosePath)
        {
            WorldMapCampaign campaign = Campaign;
            int? path = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId).GetPath(0);
            if (IndexOfScenario(Campaign, pathId: path) is { } index)
            {
                WorldMapCampaignScenario campaignScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index);
                if (DescriptionLabel.Text != campaignScenario.PathDescription)
                {
                    DescriptionLabel.Text = campaignScenario.PathDescription;
                    DescriptionLabel.WinTop = 460 - DescriptionLabel.WinHeight;
                }
            }
        }

        _descriptionHandled = true;
    }

    // AoWWorldMap.pas:661
    public void Path2MouseMove(ShiftStates shift, int x, int y)
    {
        if (Campaign.State == WorldMapCampaignState.ChoosePath)
        {
            WorldMapCampaign campaign = Campaign;
            int? path = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId).GetPath(1);
            if (IndexOfScenario(Campaign, pathId: path) is { } index)
            {
                WorldMapCampaignScenario campaignScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index);
                if (DescriptionLabel.Text != campaignScenario.PathDescription)
                {
                    DescriptionLabel.Text = campaignScenario.PathDescription;
                    DescriptionLabel.WinTop = 460 - DescriptionLabel.WinHeight;
                }
            }
        }

        _descriptionHandled = true;
    }

    // AoWWorldMap.pas:679
    public void Path3MouseMove(ShiftStates shift, int x, int y)
    {
        if (Campaign.State == WorldMapCampaignState.ChoosePath)
        {
            WorldMapCampaign campaign = Campaign;
            int? path = WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId).GetPath(2);
            if (IndexOfScenario(Campaign, pathId: path) is { } index)
            {
                WorldMapCampaignScenario campaignScenario = WorldMapCampaign.GetCampaignScenario(Campaign, index);
                if (DescriptionLabel.Text != campaignScenario.PathDescription)
                {
                    DescriptionLabel.Text = campaignScenario.PathDescription;
                    DescriptionLabel.WinTop = 460 - DescriptionLabel.WinHeight;
                }
            }
        }

        _descriptionHandled = true;
    }

    // AoWWorldMap.pas:697
    public void WorldPnlMouseMove(ShiftStates shift, int x, int y)
    {
        if (!_descriptionHandled)
        {
            if (Campaign.State == WorldMapCampaignState.ChoosePath)
            {
                if (!IsEmpty(DescriptionLabel.Text))
                {
                    DescriptionLabel.Text = "";
                }
            }
        }

        _descriptionHandled = false;
    }

    // AoWWorldMap.pas:706
    public void BookStartClick()
    {
        Book.Visible = false;
        _ = AudioPlayback.PlaySample("Sfx\\Int\\BookClse.wav");
        if (!WorldPanel.Visible)
        {
            UI.General.Manager.OverlayPriority = 0;
        }

        if (WorldPanel.Visible)
        {
            _pawnTicks = PawnMoveTicks;
            WorldMapCampaign campaign = Campaign;
            campaign.State += 1;
            UpdateCampaignState();
        }
    }

    // AoWWorldMap.pas:720
    public void BookAnimationDone()
    {
        BackButton.CaptureInput = true;
        NextButton.CaptureInput = true;
        BookStartButton.CaptureInput = true;
        Book.IsHidden = true;
    }

    // AoWWorldMap.pas:729
    public void BookWinShow() => BookAction = PageAction.None;

    // AoWWorldMap.pas:733
    public void BookWinUpdate()
    {
        switch (BookAction)
        {
            case PageAction.TurnBack:
                Book.StartAnimation(PageTurnMode.Right);
                WorldMapCampaign campaign = Campaign;
                campaign.Page -= PagesPerSpread;
                UpdateCampaignState();
                BookAction = PageAction.None;
                break;
            case PageAction.TurnForward:
                Book.StartAnimation(PageTurnMode.Left);
                WorldMapCampaign campaignForPageForward = Campaign;
                campaignForPageForward.Page += PagesPerSpread;
                UpdateCampaignState();
                BookAction = PageAction.None;
                break;
            case PageAction.BackClicked:
                BookAction = PageAction.TurnBack;
                break;
            case PageAction.NextClicked:
                BookAction = PageAction.TurnForward;
                break;
            case PageAction.None:
            default:
                break;
        }

        if (BookStartButton.Visible != _bookStartVisible)
        {
            Rect startButtonRectangle = new(Book.WinLeft + BookStartButton.WinLeft, Book.WinTop + BookStartButton.WinTop, Book.WinLeft + BookStartButton.WinLeft + BookStartButton.WinWidth, Book.WinTop + BookStartButton.WinTop + BookStartButton.WinHeight);
            _ = UI.General.Manager.AddDrawRectangle(startButtonRectangle, sender: Book);
            _bookStartVisible = BookStartButton.Visible;
        }
    }

    // AoWWorldMap.pas:764
    public void ShowBtnClick()
    {
        if (InfoPanel.Visible)
        {
            UpdateCampaignState();
            SelectLabel.Visible = true;
            InfoPanel.Visible = false;
            string showInfo = UI.Engine.TranslateResourceString(s_showInfoText);
            ShowButton.Text = showInfo;
        }
        else
        {
            SelectLabel.Visible = false;
            PlayerPawnImage.Visible = false;
            EnemyPawnImage.Visible = false;
            Path1Image.Visible = false;
            Path2Image.Visible = false;
            Path3Image.Visible = false;
            InfoPanel.Visible = true;
            string hideInfo = UI.Engine.TranslateResourceString(s_hideInfoText);
            ShowButton.Text = hideInfo;
        }
    }

    // AoWWorldMap.pas:786
    public void QuitBtnClick()
    {
        string quitCampaign = UI.Engine.TranslateResourceString(s_quitCampaignText);
        string confirm = UI.Engine.TranslateResourceString(LobbyText.ConfirmText);
        UI.ConfirmationDialog.Confirm(confirm, text: quitCampaign, onConfirmed: QuitCampaign);
    }

    // AOWDialogWin.pas:73, action 5.
    private void QuitCampaign()
    {
        UI.WorldMap.WorldPanel.Visible = false;
        UI.General.ReturnToTitle();
    }

    // AoWWorldMap.pas:791
    public void StarImgUpdate()
    {
        _starIntensity += _starStep;
        if (_starIntensity + _starStep > HighestStarIntensity)
        {
            _starStep = -1;
        }

        if (_starIntensity + _starStep < LowestStarIntensity)
        {
            _starStep = 1;
        }

        StarImage.IsDrawn = false;
    }

    // AoWWorldMap.pas:800
    public void StarImgDraw(LockedSurface surface) => ImageDraw.Required(UI.Graphics.WorldMap, index: _starImageValue).ShowBlended(WorldPanel.AbsoluteLeft + StarImage.WinLeft, WorldPanel.AbsoluteTop + StarImage.WinTop, lockedSurface: surface, table: GraphicsState.IntensityBlendTable.LookupTables[_starIntensity]);

    // AoWWorldMap.pas:806
    public void Ally1PnlPreDraw(LockedSurface surface)
    {
        Rect faceRectangle = new(InfoPanel.AbsoluteLeft + Ally1Frame.WinLeft, InfoPanel.AbsoluteTop + Ally1Frame.WinTop, InfoPanel.AbsoluteLeft + Ally1Frame.WinLeft + Ally1Frame.WinWidth, InfoPanel.AbsoluteTop + Ally1Frame.WinTop + Ally1Frame.WinHeight);
        if (Campaign.RaceHistory.Count > 0)
        {
            int raceHistory = Campaign.RaceHistory[0];
            // Every race of the game set has a face.
            UI.Engine.GamePack.RaceResources.GetRaceResource(raceHistory).GetFace()!.ShowStretched(faceRectangle, lockedSurface: surface);
        }
    }

    // AoWWorldMap.pas:818
    public void Ally2PnlPreDraw(LockedSurface surface)
    {
        Rect faceRectangle = new(InfoPanel.AbsoluteLeft + Ally2Frame.WinLeft, InfoPanel.AbsoluteTop + Ally2Frame.WinTop, InfoPanel.AbsoluteLeft + Ally2Frame.WinLeft + Ally2Frame.WinWidth, InfoPanel.AbsoluteTop + Ally2Frame.WinTop + Ally2Frame.WinHeight);
        if (Campaign.RaceHistory.Count > 1)
        {
            int raceHistory = Campaign.RaceHistory[1];
            // Every race of the game set has a face.
            UI.Engine.GamePack.RaceResources.GetRaceResource(raceHistory).GetFace()!.ShowStretched(faceRectangle, lockedSurface: surface);
        }
    }

    // AoWWorldMap.pas:830
    public void Ally3PnlPreDraw(LockedSurface surface)
    {
        Rect faceRectangle = new(InfoPanel.AbsoluteLeft + Ally3Frame.WinLeft, InfoPanel.AbsoluteTop + Ally3Frame.WinTop, InfoPanel.AbsoluteLeft + Ally3Frame.WinLeft + Ally3Frame.WinWidth, InfoPanel.AbsoluteTop + Ally3Frame.WinTop + Ally3Frame.WinHeight);
        if (Campaign.RaceHistory.Count > 2)
        {
            int raceHistory = Campaign.RaceHistory[2];
            // Every race of the game set has a face.
            UI.Engine.GamePack.RaceResources.GetRaceResource(raceHistory).GetFace()!.ShowStretched(faceRectangle, lockedSurface: surface);
        }
    }

    // AoWWorldMap.pas:842
    public void HeroPnlPreDraw(LockedSurface surface)
    {
        Rect faceRectangle = new(InfoPanel.AbsoluteLeft + HeroFrame.WinLeft, InfoPanel.AbsoluteTop + HeroFrame.WinTop, InfoPanel.AbsoluteLeft + HeroFrame.WinLeft + HeroFrame.WinWidth, InfoPanel.AbsoluteTop + HeroFrame.WinTop + HeroFrame.WinHeight);
        Campaign.TransferSettings.Leader?.ShowFace(faceRectangle, lockedSurface: surface);
    }

    // AoWWorldMap.pas:854
    public void SetBtnClick() => UI.CampaignSettingsDialog.Window.Visible = true;

    // AoWWorldMap.pas:859
    public void BookWinHide() => BookClosed();

    private static readonly string s_assignNewSpheresFormat = "Assign %s new spheres!";

    private static void RegisterWorldMapCampaign(GameEngine engine) => engine.RegisterEngineClasses([EngineClass.Of<CampaignScenarioPage>(), EngineClass.Of<WorldMapCampaignScenario>(), EngineClass.Of<WorldMapCampaign>()]);

    private static CampaignScenarioPage GetCampaignPage(WMCampaignScenarioPageList pages, int index) => pages[index];

    private bool _bookStartVisible;

    // A path id that is not a scenario is absent. The search result -1 is not stored.
    private static int? IndexOfScenario(WorldMapCampaign campaign, int? pathId)
        => pathId is { } id && campaign.Scenarios.IndexOfId(id) is >= 0 and int index ? index : null;

    private static void SelectCampaignPath(WorldMapCampaign campaign, int index)
    {
        if (index is >= 0 and < EnemyPathIndex)
        {
            campaign.State = WorldMapCampaignState.Intro;
            campaign.Page = 0;
            int? path = WorldMapCampaign.GetCampaignScenario(campaign, index: campaign.CurrentScenarioId).GetPath(index);
            if (IndexOfScenario(campaign, pathId: path) is { } found)
            {
                campaign.SelectNextScenario(found);
            }
            else
            {
                campaign.ResetNextScenario();
            }
            if (WorldMapCampaign.GetCampaignScenario(campaign, index: campaign.NextScenarioId).GetPath(EnemyPathIndex) is null)
            {
                int? enemyPathId = WorldMapCampaign.GetCampaignScenario(campaign, index: campaign.CurrentScenarioId).GetPath(EnemyPathIndex);
                WorldMapCampaign.GetCampaignScenario(campaign, index: campaign.NextScenarioId).SetPath(EnemyPathIndex, path: enemyPathId);
            }
        }
    }

    /// <summary>What the book does at its next update. A click waits one update before the page turns.</summary>
    public enum PageAction
    {
        None,
        BackClicked,
        NextClicked,
        TurnBack,
        TurnForward,
    }

    private static readonly string s_hideInfoText = "Hide Info";

    private static readonly string s_showInfoText = "Show Info";

    private static readonly string s_viewSummaryText = "View Summary";

    private static readonly string s_quitCampaignText = "Quit the Campaign?";

    private void PlayCampaignSong()
    {
        WorldMapCampaign campaign = Campaign;
        string song = IsEmpty(WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId).ImageLibrary)
            ? "Songs\\Title.IT"
            : $"Songs\\{WorldMapCampaign.GetCampaignScenario(Campaign, index: campaign.CurrentScenarioId).ImageLibrary}";
        _ = AudioPlayback.PlaySong(song, fadeOut: 1, fadeIn: 0, loop: true);
    }

    // A campaign map that fails returns to the title. Each caller has left its own screen by then, so no other
    // screen is there to go back to. The original leaves the overlay (docs/specs/deviations.md section 240).
    internal static void ShowCampaignMap(WorldMap dialog)
    {
        try
        {
            OpenCampaignMap(dialog);
        }
        catch when (!GateSwitches.EmulateOriginalBugs)
        {
            TeardownSequence.RunRelease(name: "campaign panel", release: () => dialog.WorldPanel.Visible = false);
            TeardownSequence.RunRelease(name: "campaign way out", release: dialog.UI.General.ReturnToTitle);
            throw;
        }
    }

    private static void OpenCampaignMap(WorldMap dialog)
    {
        dialog.ResetCampaign();
        dialog.UI.Engine.CloseHsm(null);
        dialog.UI.TitleWindow.MainWindow.Visible = true;
        dialog.UI.TitleWindow.TitlePanel.Visible = false;
        dialog.WorldPanel.Visible = true;
        dialog._pathFrame = 0;
        dialog._pathDelay = 5;
        dialog.DescriptionLabel.Text = "";
        dialog.UI.General.Manager.OverlayPriority = WindowManager.FullScreenOverlayPriority;
        _ = AudioHost.SongPlayer.Stop(false);
        _ = RtlHost.Files.SetCurrentDirectory(dialog.UI.Engine.StartupDirectory);
        dialog.PlayCampaignSong();
        WorldMapCampaign campaign = dialog.Campaign;
        dialog.PlayerPawnImage.CurrentImage = campaign.Faction + PawnPictureBase;
        dialog.EnemyPawnImage.CurrentImage = PawnPictureBase + 1 - campaign.Faction;
        dialog.UpdateCampaignState();
    }
}
