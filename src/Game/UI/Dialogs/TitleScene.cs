// Translated from AoWTitleScene.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Graphics;
using Aow.Rtl;
using Aow.Rtl.Localize;

namespace Aow.Game.UI.Dialogs;

// frame counters, mouse button, mouse position, selected/pressed/hover button, scene rectangle,
// redraw/credits, credits, credit page/frame, intro flag/frame, font
public sealed partial class TitleScene(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public ImageLibrary TitleSceneImages { get; private set; } = null!;
    public UserWindow Window { get; private set; } = null!;
    public Memo LegalNoticeMemo { get; private set; } = null!;
    public Label DemoNoticeLabel { get; private set; } = null!;
    public Label NameLabel { get; private set; } = null!;
    public Label VersionLabel { get; private set; } = null!;

    // The scene runs at 30 frames a second. All times below are counted in frames.

    /// <summary>The credits run each time the scene has waited this long. The title fades out just before.</summary>
    private const int CreditsStartFrame = 750;
    private const int IntroStartFrame = 300;

    /// <summary>The title fades in and the background scrolls from this frame on.</summary>
    private const int TitleFadeInStart = 25;
    private const int TitleFadeInPerFrame = 2;
    private const int TitleFadeInEnd = TitleFadeInStart + (Percent.Whole / TitleFadeInPerFrame);

    /// <summary>The title and a page of the credits fade out over 20 frames, 5 percent a frame.</summary>
    private const int FadeOutFrames = 20;
    private const int FadeOutPerFrame = Percent.Whole / FadeOutFrames;

    /// <summary>The credits fade in, and the intro fades in and out, by this many percent a frame.</summary>
    private const int QuickFadePerFrame = 10;
    private const int QuickFadeFrames = Percent.Whole / QuickFadePerFrame;

    /// <summary>The lines of a credit page appear one after the other. The page holds after the last one.</summary>
    private const int CreditLineDelay = 30;
    private const int CreditFirstLineDelay = 20;
    private const int CreditHoldFrames = 50;

    /// <summary>A page of the intro shows its text first, and its pictures after the text has faded out.
    /// The last page has the copyright line in place of the pictures, and the line fades out at the end of the page.</summary>
    private const int IntroPageFrames = 130;
    private const int IntroTextFadeOutStart = 30;
    private const int IntroPicturesStart = 45;
    private const int CopyrightFadeOutStart = IntroPageFrames - QuickFadeFrames;
    private const int IntroPageCount = 3;

    /// <summary>The title sheet has a plain, a lit and a pressed picture for each button, from this cell on.</summary>
    private const int ButtonPictureBase = 10;
    private const int PicturesPerButton = 3;

    // The spheres stand this far apart, measured from left edge to left edge.
    private const int ButtonSpacing = 120;

    // The first line of a page of the credits is its title, with a small gap below it.
    private const int CreditLineHeight = 25;
    private const int CreditTitleGap = 5;

    // A page of the intro with two pictures has them this far left and right of the middle.
    private const int IntroColumnOffset = 75;

    // On the page with North America and Europe the names go up by this much and the pictures go down by it. The
    // column of Europe stands a little further out than the other one.
    private const int PublisherRowOffset = 20;
    private const int EuropeShift = 15;

    /// <summary>The buttons in the order of <see cref="TitleCaptions.TitleButtons"/>.</summary>
    public enum TitleButton
    {
        Scenario,
        Campaign,
        Tutorial,
        LoadGame,
        Exit,
    }

    private int _frame;
    private int _totalFrame;

    private int _mouseX;
    private int _mouseY;
    private TitleButton _selectedButton;
    private TitleButton? _pressedButton = TitleButton.Scenario;
    private TitleButton? _hoverButton = TitleButton.Scenario;
    private Rect _sceneRectangle;
    private bool _redrawBackground;
    private bool _showCredits;
    // TitleSceneCreate sets it.
    private List<DelphiStringList> _credits = null!;
    private int _creditPage;
    private int _creditFrame;
    private bool _showIntro;

    private int _introFrame;
    // Startup sets the two fonts before the scene draws.
    private ImageLibraryFont _font = null!;
    private ImageLibraryFont _creditsFont = null!;

    // AoWTitleScene.pas:103
    public void DrawCredits(ref readonly LockedSurface surface)
    {
        ShowInfo info = default;
        _creditFrame += 1;
        info.ShowMode = ShowMode.Blended;
        info.BlendMode = BlendMode.Alpha;
        DelphiStringCollection lines = _credits[_creditPage];
        int x = surface.Width / 2;
        int count = lines.Count;
        int y = (surface.Height / 2) - ((((count * CreditLineHeight) + _creditsFont.Height) / 2) + 35);
        int duration = (lines.Count * CreditLineDelay) + CreditFirstLineDelay + CreditHoldFrames;
        if (lines.Count > 0)
        {
            int alpha = _creditFrame;
            alpha = alpha > duration ? Percent.Whole - ((alpha - duration) * FadeOutPerFrame) : alpha * QuickFadePerFrame;

            info.Blend = alpha;
            if (alpha > 0)
            {
                if (alpha < Percent.Whole)
                {
                    string line = lines[0];
                    _creditsFont.SetText(x, y, text: line, lockedSurface: surface, mode: SetTextModes.Center, showInfo: info);
                }
                else
                {
                    string line = lines[0];
                    _creditsFont.SetTextCentered(x, y, text: line, lockedSurface: surface);
                }
            }

            for (int lineIndex = 1, last = lines.Count - 1; lineIndex <= last; lineIndex++)
            {
                alpha = _creditFrame > duration ? Percent.Whole - ((_creditFrame - duration) * FadeOutPerFrame) : (_creditFrame - ((lineIndex * CreditLineDelay) + CreditFirstLineDelay)) * QuickFadePerFrame;

                if (alpha > 0)
                {
                    info.Blend = alpha;
                    if (alpha < Percent.Whole)
                    {
                        string line = lines[lineIndex];
                        _creditsFont.SetText(x, y + (lineIndex * CreditLineHeight) + CreditTitleGap, text: line, lockedSurface: surface, mode: SetTextModes.Center, showInfo: info);
                    }
                    else
                    {
                        string line = lines[lineIndex];
                        _creditsFont.SetTextCentered(x, y + (lineIndex * CreditLineHeight) + CreditTitleGap, text: line, lockedSurface: surface);
                    }
                }
            }
        }

        if (_creditFrame > duration + FadeOutFrames)
        {
            _creditPage += 1;
            if (_creditPage < _credits.Count)
            {
                _creditFrame = 0;
            }
            else
            {
                _totalFrame = 0;
                _showCredits = false;
            }
        }
    }

    // AoWTitleScene.pas:148
    public void DrawIntro(ref readonly LockedSurface surface)
    {
        ShowInfo info = default;
        _introFrame += 1;
        int x = surface.Width / 2;
        int y = IntroCenter(surface.Height);
        int page = _introFrame / IntroPageFrames;
        int frame = _introFrame % IntroPageFrames;
        int opacity = frame switch
        {
            >= 0 and <= QuickFadeFrames => frame * QuickFadePerFrame,
            > QuickFadeFrames and <= IntroTextFadeOutStart => Percent.Whole,
            > IntroTextFadeOutStart and <= IntroTextFadeOutStart + QuickFadeFrames => Percent.Whole - ((frame - IntroTextFadeOutStart) * QuickFadePerFrame),
            _ => 0,
        };
        if (opacity != 0)
        {
            string text = "";
            switch (page)
            {
                case 0:
                    text = UI.Engine.TranslateResourceString(s_coDevelopedByText);
                    break;
                case 1:
                    text = UI.Engine.TranslateResourceString(s_coPublishedByText);
                    break;
                case 2:
                    text = "";
                    break;
                default:
                    break;
            }

            if (opacity < Percent.Whole)
            {
                info.ShowMode = ShowMode.Blended;
                info.BlendMode = BlendMode.Alpha;
                info.Blend = opacity;
                _creditsFont.SetText(x, y - (_creditsFont.Height / 2), text, lockedSurface: surface, mode: SetTextModes.Center, showInfo: info);
            }
            else
            {
                _creditsFont.SetTextCentered(x, y - (_creditsFont.Height / 2), text, lockedSurface: surface);
            }
        }

        if (frame is > IntroPicturesStart and < IntroPageFrames)
        {
            switch (page)
            {
                case 0:
                    if (ImageDraw.OptionalSlot(TitleSceneImages, index: 4) is { } leftTitleImage)
                    {
                        leftTitleImage.Show(x - IntroColumnOffset - (leftTitleImage.Width / 2), y - (leftTitleImage.Height / 2), lockedSurface: surface);
                    }

                    if (ImageDraw.OptionalSlot(TitleSceneImages, index: 5) is { } rightTitleImage)
                    {
                        rightTitleImage.Show(x + IntroColumnOffset - (rightTitleImage.Width / 2), y - (rightTitleImage.Height / 2), lockedSurface: surface);
                    }

                    break;
                case 1:
                    LibraryImage creditsImage = ImageDraw.Required(TitleSceneImages, index: 6);
                    string northAmerica = UI.Engine.TranslateResourceString(s_northAmericaText);
                    _creditsFont.SetTextCentered(x - IntroColumnOffset, y - (creditsImage.Height / 2) - PublisherRowOffset, text: northAmerica, lockedSurface: surface);
                    string europe = UI.Engine.TranslateResourceString(s_europeText);
                    _creditsFont.SetTextCentered(x + IntroColumnOffset + EuropeShift, y - (creditsImage.Height / 2) - PublisherRowOffset, text: europe, lockedSurface: surface);
                    creditsImage.Show(x - IntroColumnOffset - (creditsImage.Width / 2), y - (creditsImage.Height / 2) + PublisherRowOffset, lockedSurface: surface);

                    if (ImageDraw.OptionalSlot(TitleSceneImages, index: 2) is { } creditsRightImage)
                    {
                        creditsRightImage.Show(x + IntroColumnOffset + EuropeShift - (creditsRightImage.Width / 2), y - (creditsRightImage.Height / 2) + PublisherRowOffset, lockedSurface: surface);
                    }

                    break;
                case 2:
                    opacity = frame switch
                    {
                        >= IntroPicturesStart and <= IntroPicturesStart + QuickFadeFrames => (frame - IntroPicturesStart) * QuickFadePerFrame,
                        > CopyrightFadeOutStart and <= IntroPageFrames => Percent.Whole - ((frame - CopyrightFadeOutStart) * QuickFadePerFrame),
                        _ => Percent.Whole + 1,
                    };
                    if (opacity <= Percent.Whole)
                    {
                        info.ShowMode = ShowMode.Blended;
                        info.BlendMode = BlendMode.Alpha;
                        info.Blend = opacity;
                        _creditsFont.SetText(x, y - (_creditsFont.Height / 2), text: "Copyright (C) 1999,2000 Triumph Studios", lockedSurface: surface, mode: SetTextModes.Center, showInfo: info);
                    }
                    else
                    {
                        _creditsFont.SetTextCentered(x, y - (_creditsFont.Height / 2), text: "Copyright (C) 1999,2000 Triumph Studios", lockedSurface: surface);
                    }

                    break;
                default:
                    break;
            }
        }

        if (page == IntroPageCount)
        {
            _showIntro = false;
        }
    }

    // AoWTitleScene.pas:212
    public void DrawScene(ref readonly LockedSurface surface)
    {
        Rect fillRectangle;
        _sceneRectangle.Left = 0;
        _sceneRectangle.Right = surface.Width;
        _sceneRectangle.Top = (surface.Height / 2) - (WindowManager.FullImageHeight / 2);
        _sceneRectangle.Bottom = _sceneRectangle.Top + WindowManager.FullImageHeight;
        if (_redrawBackground)
        {
            fillRectangle = _sceneRectangle;
            fillRectangle.Top += ImageDraw.Required(TitleSceneImages, index: 0).Height;
            _ = PixelFormats.ColorFillSurfaceDescription(fillRectangle, color: Color.Black, lockedSurface: surface);
        }

        int y = _sceneRectangle.Top;
        int frame = _frame - TitleFadeInStart;
        if (frame < 0)
        {
            frame = 0;
        }

        LibraryImage background = ImageDraw.Required(TitleSceneImages, index: 0);
        int imageWidth = background.Width;
        int origin = imageWidth > 0 ? -((frame + 490) % imageWidth) : 0;
        if (imageWidth > 0)
        {
            for (int column = origin; column < surface.Width; column += imageWidth)
            {
                background.Show(column, y, lockedSurface: surface);
            }
        }
        int x;
        if (!_showCredits && _frame > TitleFadeInStart)
        {
            frame = _frame < TitleFadeInEnd ? (_frame - TitleFadeInStart) * TitleFadeInPerFrame : _totalFrame <= CreditsStartFrame - FadeOutFrames ? Percent.Whole : (CreditsStartFrame - _totalFrame) * FadeOutPerFrame;

            LibraryImage titleImage = ImageDraw.Required(TitleSceneImages, index: 1);
            x = (_sceneRectangle.Right - _sceneRectangle.Left - titleImage.Width) / 2;
            if (frame < Percent.Whole)
            {
                BlendTable lookupTable = GraphicsState.AlphaBlendTable.GetLookupTables(frame);
                titleImage.ShowBlended(x, LogoTop(), lockedSurface: surface, table: lookupTable);
            }
            else
            {
                ImageDraw.Required(TitleSceneImages, index: 3).Show(x, LogoTop(), lockedSurface: surface);
            }
        }

        int spacing = ButtonSpacing;
        LibraryImage buttonFace = ImageDraw.Required(TitleSceneImages, index: ButtonPictureBase);
        x = ((buttonFace.Width + _sceneRectangle.Left + _sceneRectangle.Right) / 2) - (WindowManager.FullImageWidth / 2);
        LiftButtons(surface.Height, lastNameCenter: x + (spacing * (int)TitleButton.Exit) + (buttonFace.Width / 2));
        int buttonTop = ButtonTop;
        for (TitleButton button = TitleButton.Scenario; button <= TitleButton.Exit; button++)
        {
            int buttonIndex = (int)button;
            int image = button == _pressedButton && button == HitTest() ? 2 : _pressedButton is null && button == _hoverButton ? 1 : 0;
            ImageDraw.Required(TitleSceneImages, index: (buttonIndex * PicturesPerButton) + ButtonPictureBase + image).Show(x + (spacing * buttonIndex), buttonTop, lockedSurface: surface);
            if (button == HitTest())
            {
                _font.Color = Color.White;
                string translatedText = UI.Engine.TranslateResourceString(TitleCaptions.TitleButtons[buttonIndex]);
                _font.SetTextCentered(x + (spacing * buttonIndex) + (buttonFace.Width / 2), buttonTop + ButtonNameTop, text: translatedText, lockedSurface: surface);
            }

            if (UI.Engine.AnimationDetail == (int)DetailLevel.High)
            {
                ImageDraw.Required(TitleSceneImages, index: 25).Show(x + (spacing * buttonIndex), buttonTop, lockedSurface: surface);
            }
        }

        if (_showCredits)
        {
            DrawCredits(in surface);
        }

        if (_showIntro)
        {
            DrawIntro(in surface);
        }
    }

    // AoWTitleScene.pas:261
    public void HideScene() => Window.Visible = false;

    // AoWTitleScene.pas:266
    public void ResetScene()
    {
        _hoverButton = null;
        _frame = 0;
        _totalFrame = 0;
        _showCredits = false;
        // { Original repeats the total-frame reset. }
        _totalFrame = 0;
        _showIntro = false;
    }

    // AoWTitleScene.pas:276
    public void AdvanceFrame()
    {
        _frame += 1;
        _totalFrame += 1;
        if (!_showCredits && _totalFrame == CreditsStartFrame)
        {
            _creditPage = 0;
            _creditFrame = 0;
            _showCredits = true;
        }

        if (!_showIntro && _totalFrame == IntroStartFrame)
        {
            _introFrame = 0;
            _showIntro = true;
        }
    }

    // AoWTitleScene.pas:293
    public TitleButton? HitTest()
    {
        if (ButtonTop < _mouseY && _mouseY < ButtonTop + ButtonAreaHeight)
        {
            int spacing = ButtonSpacing;
            LibraryImage buttonFace = ImageDraw.Required(TitleSceneImages, index: ButtonPictureBase);
            int x = ((buttonFace.Width + _sceneRectangle.Left + _sceneRectangle.Right) / 2) - (WindowManager.FullImageWidth / 2);
            for (TitleButton button = TitleButton.Exit; button >= TitleButton.Scenario; button--)
            {
                if ((spacing * (int)button) + x < _mouseX && buttonFace.Width + x + (spacing * (int)button) > _mouseX)
                {
                    return button;
                }
            }
        }

        return null;
    }

    // AoWTitleScene.pas:315
    public void WindowDrawSurfaceEx(Surface? surface)
    {
        try
        {
            // The window passes the display's surface.
            if (surface!.Lock() is { IsReady: true, Surface: var lockedSurface })
            {
                DrawScene(in lockedSurface);
                if (UI.Engine.RegisteredVersion() && !_showCredits)
                {
                    LegalNoticeMemo.Draw(lockedSurface);
                    DemoNoticeLabel.Draw(lockedSurface);
                    NameLabel.Draw(lockedSurface);
                }

                VersionLabel.Draw(lockedSurface);
                _ = surface.Unlock();
            }
        }
        catch (Exception error)
        {
            const string text = "Failure during TitleScene DrawSurface";
            HostLog.CaughtFailure(RtlHost.Logger, error: error, text: text);
            throw new InvalidOperationException(text);
        }
    }

    // AoWTitleScene.pas:338
    public void TitleSceneCreate()
    {
        ResetScene();
        string registeredTo = UI.Engine.RegisteredTo();
        NameLabel.Text = registeredTo;
        string versionString = UI.Engine.GetVersionString();
        string versionText = AbilityRules.Format(UI.Engine.TranslateResourceString(s_versionFormat), arguments: [versionString]);
        VersionLabel.Text = versionText;
        _credits = [];
        DelphiStringList lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_designerAndDirectorText));
        _ = lines.Add("Lennart Sas");
        _ = lines.Add("");
        _ = lines.Add(UI.Engine.TranslateResourceString(s_additionalDesignText));
        _ = lines.Add("Arno van Wingerden");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_leadProgrammerText));
        _ = lines.Add("Arno van Wingerden");
        _ = lines.Add("");
        _ = lines.Add(UI.Engine.TranslateResourceString(s_programmerText));
        _ = lines.Add("Josh Farley");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_artistsText));
        _ = lines.Add("Lennart Sas");
        _ = lines.Add("Thomas Cardin");
        _ = lines.Add("Roy Postma");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_leadScenarioDesignerText));
        _ = lines.Add("Menno Sas");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_scenarioDesignersText));
        _ = lines.Add("Doug Gibson");
        _ = lines.Add("Arnout Sas");
        _ = lines.Add("Hugo van Wingerden");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_writerText));
        _ = lines.Add("Raymond Bingham");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_musicText));
        _ = lines.Add("Michiel van den Bos");
        _ = lines.Add("");
        _ = lines.Add(UI.Engine.TranslateResourceString(s_soundEffectText));
        _ = lines.Add("Nando Eweg");
        _credits.Add(lines);
        _ = lines.Add("");
        _ = lines.Add(UI.Engine.TranslateResourceString(s_introVoiceText));
        _ = lines.Add(PortMessage.Format(PortText.CreditsEnglishVoice, arguments: ["John McGinn"]));
        _ = lines.Add(PortMessage.Format(PortText.CreditsGermanVoice, arguments: ["Norbert Gastell"]));
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_galaxySoundSystemText));
        _ = lines.Add("Carlo Vogelsang");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_internetMailSuiteText));
        _ = lines.Add("Argo Software Design");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_qaCoreText));
        _ = lines.Add("Cliff Benjamin");
        _ = lines.Add("Ian Calderon");
        _ = lines.Add("Ted Stephenson");
        _ = lines.Add("Hugo van Wingerden");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString("Take 2 Europe"));
        _ = lines.Add("");
        _ = lines.Add(PortMessage.Translate(PortText.CreditsProducer));
        _ = lines.Add("Ken Jordan");
        _ = lines.Add("");
        _ = lines.Add(PortMessage.Translate(PortText.CreditsManuals));
        _ = lines.Add("Frazer Nash");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add("Tarantula Studios testing suite");
        _ = lines.Add("");
        _ = lines.Add(PortMessage.Translate(PortText.CreditsTestManager));
        _ = lines.Add("Mark Lloyd");
        _ = lines.Add("");
        _ = lines.Add(PortMessage.Translate(PortText.CreditsLeadTester));
        _ = lines.Add("Paul Byers");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(PortMessage.Translate(PortText.CreditsTesters));
        _ = lines.Add("");
        _ = lines.Add("Jim Thompson");
        _ = lines.Add("Kit Brown");
        _ = lines.Add("Julian Turner");
        _ = lines.Add("Jim Cree");
        _ = lines.Add("Lee Johnson");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_bizzText));
        _ = lines.Add("Jay Wilbur");
        _ = lines.Add("Mark Rein");
        _credits.Add(lines);
        lines = [];
        _ = lines.Add(UI.Engine.TranslateResourceString(s_specialThanksText));
        _ = lines.Add("Eelco van der Snoek");
        _ = lines.Add("Doug Gibson");
        _ = lines.Add("Dietmer Tan");
        _ = lines.Add("Arjan Brussee");
        _ = lines.Add("Daniel Cook");
        _credits.Add(lines);
    }

    // AoWTitleScene.pas:456
    public void WindowUpdate()
    {
        Window.SurfaceValid = false;
        if (!UI.FileDialogWindow.Window.Visible && !UI.ProgressDialog.Window.Visible)
        {
            AdvanceFrame();
        }
    }

    // AoWTitleScene.pas:462
    public void WindowMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        _mouseX = x;
        _mouseY = y;
        _pressedButton = HitTest();
    }

    // AoWTitleScene.pas:470
    public void WindowMouseMove(ShiftStates shift, int x, int y)
    {
        _mouseX = x;
        _mouseY = y;
        if (_hoverButton is not null)
        {
            _redrawBackground = true;
        }

        _hoverButton = HitTest();
    }

    private static readonly string s_additionalDesignText = "Additional Design";

    private static readonly string s_artistsText = "Artists";

    private static readonly string s_bizzText = "Bizz";

    private static readonly string s_coDevelopedByText = "Co-developed by:";

    // The shipped build stores zeros here. An empty string draws no glyphs and raises no warning.
    private static readonly string s_coPublishedByText = "";

    private static readonly string s_designerAndDirectorText = "Designer & Director";

    // The shipped build stores zeros here. An empty string draws no glyphs and raises no warning.
    private static readonly string s_europeText = "";

    private static readonly string s_galaxySoundSystemText = "Galaxy Sound System";

    private static readonly string s_internetMailSuiteText = "Internet Mail Suite";

    private static readonly string s_introVoiceText = "Intro Voice";

    private static readonly string s_leadProgrammerText = "Lead Programmer";

    private static readonly string s_leadScenarioDesignerText = "Lead Scenario Designer";

    private static readonly string s_musicText = "Music";

    // The shipped build stores zeros here. An empty string draws no glyphs and raises no warning.
    private static readonly string s_northAmericaText = "";

    private static readonly string s_programmerText = "Programmer";

    private static readonly string s_qaCoreText = "QA Core";

    private static readonly string s_scenarioDesignersText = "Scenario Designers";

    private static readonly string s_soundEffectText = "Sound FX";

    private static readonly string s_specialThanksText = "Special Thanks";

    private static readonly string s_versionFormat = "Version: %s";

    private static readonly string s_writerText = "Writer";

    private static void ShowFactionSelection(FactionSelectionWindow dialog)
    {
        dialog.UI.TitleWindow.MainWindow.Visible = true;
        dialog.UI.FactionSelectionWindow.FactionPanel.Visible = true;
        dialog.TopLabel.Visible = true;
        string chooseFaction = dialog.UI.Engine.TranslateResourceString(LobbyText.ChooseFactionText);
        dialog.TopLabel.Text = chooseFaction;
        dialog.LightNameLabel.Visible = false;
        dialog.LightTextMemo.Visible = false;
        dialog.LightBackButton.Visible = false;
        dialog.LightStartButton.Visible = false;
        dialog.LightSphereImage.Visible = false;
        dialog.DarkNameLabel.Visible = false;
        dialog.DarkTextMemo.Visible = false;
        dialog.DarkBackButton.Visible = false;
        dialog.DarkStartButton.Visible = false;
        dialog.DarkSphereImage.Visible = false;
        dialog.Fade = -1;
        dialog.FactionPanel.ImageLibraryIndexTexture = 0;
        dialog.SelectionFlags[0] = 0;
    }
}
