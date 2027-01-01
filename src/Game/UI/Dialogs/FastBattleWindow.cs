// Translated from FastCombatWin.pas.
using Aow.Engine.Collections;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiAssert;

namespace Aow.Game.UI.Dialogs;

// phase, phase frame, animation frame, and shield indices/opacities, combat viewer, completion
// event, retained event
public sealed partial class FastBattleWindow(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window MainWindow { get; private set; } = null!;
    public Label LeftSideLabel { get; private set; } = null!;
    public Label RightSideLabel { get; private set; } = null!;
    public Panel Party1Panel { get; private set; } = null!;
    public Image Party1Background { get; private set; } = null!;
    public Panel Party2Panel { get; private set; } = null!;
    public Image Party2Background { get; private set; } = null!;
    public Panel Party3Panel { get; private set; } = null!;
    public Image Party3Background { get; private set; } = null!;
    public Panel Party4Panel { get; private set; } = null!;
    public Image Party4Background { get; private set; } = null!;
    public Panel Party5Panel { get; private set; } = null!;
    public Image Party5Background { get; private set; } = null!;
    public Panel Party6Panel { get; private set; } = null!;
    public Image Party6Background { get; private set; } = null!;
    public Panel Party7Panel { get; private set; } = null!;
    public Image Party7Background { get; private set; } = null!;
    public HorizontalScrollBar SequencePositionSlider { get; private set; } = null!;
    public HorizontalScrollBar SequenceSpeedSlider { get; private set; } = null!;
    public Image GlowImage { get; private set; } = null!;
    public Label ModeLabel { get; private set; } = null!;
    public UserDrawBox LeftShieldView { get; private set; } = null!;
    public UserDrawBox RightShieldView { get; private set; } = null!;

    private enum Phase : byte
    {
        GlowIn = 0,
        Playback = 1,
        GlowOut = 2,
        Result = 3,
    }

    // The glow frames are cells 0 to 9 of a sheet that starts at cell 20. The fade runs while the
    // frame is 0 to 20. The dead-party glow is another sheet. These are not the same 20.
    private const int GlowFrameLast = 9;

    /// <summary>One glow picture lasts this many phase frames.</summary>
    private const int PhaseFramesPerGlowPicture = 2;

    private const int GlowPictureBase = 20;
    private const int GlowFadeLastFrame = 20;
    private const int DeadPartyGlowPictureBase = 100;

    // Stone uses one wall sheet and every other wall kind uses the wood sheet. A breach steps
    // ten cells into that sheet. CombatData.WallType stays an int. The names are WallType.
    private const int WoodWallPictureBase = 60;
    private const int StoneWallPictureBase = 80;
    private const int BreachedWallPictureOffset = 10;

    // The inactive side is dim. A full shield is drawn with no blend table.
    private const int OtherSideShieldOpacity = 60;
    private const int FullShieldOpacity = 100;

    // The dead-party glow rises to this cell and falls, and the period is the whole trip.
    private const int GlowPulsePeak = 7;
    private const int GlowPulsePeriod = 15;

    // Party backgrounds are race pictures in the fast-battle sheet. The race number is added.
    private const int PartyBackgroundPictureBase = 21;

    // Parties are slots 0 to this index. Slot 7 shares slot 1's panel.
    private const int LastPartyIndex = 7;

    // The field with the parties and the walls starts this far below the top of the picture of the battle.
    private const int FieldTop = 20;

    private Phase _phase;
    private int _phaseFrame;
    private int _animationFrame;
    private CombatLogbook? _logbook;
    private int _leftShield;
    private int _leftOpacity;
    private int _rightShield;
    private int _rightOpacity;
    // FastBattleWindowCreate sets it.
    private CombatViewer _viewer = null!;
    private ExecuteDoneEvent? _done;
    private EventLog? _event;

    // FastCombatWin.pas:231
    // The panel of a party, and null for a number without one.
    public PixelPoint? GetPartyPosition(int index)
    {
        Panel? panel = index switch
        {
            0 => Party1Panel,
            1 or LastPartyIndex => Party2Panel,
            2 => Party3Panel,
            3 => Party4Panel,
            4 => Party5Panel,
            5 => Party6Panel,
            6 => Party7Panel,
            _ => null
        };
        return panel is null ? null : new PixelPoint(panel.WinLeft, panel.WinTop);
    }

    // FastCombatWin.pas:244
    public void DrawParties(int originX, int originY, in LockedSurface surface)
    {
        if (_viewer.Status.Contains(CombatViewerStatuses.Initialized))
        {
            Battle combat = _viewer.Combat;
            int pixelX = default;
            int pixelY = default;
            for (int i = 0, last = combat.CombatData.Count - 1; i <= last; i++)
            {
                CombatObject objectValue = combat.CombatData[i];
                if (objectValue.Position != CombatObject.PositionOffParty)
                {
                    // A position without a panel goes on from the place of the object before it.
                    if (GetPartyPosition(objectValue.Position >>> 4) is { } panelPosition)
                    {
                        (pixelX, pixelY) = panelPosition;
                    }

                    pixelX = pixelX + originX - 15;
                    pixelY = pixelY + originY - 32;
                    int position = objectValue.Position & 0xF;
                    pixelX += position % 4 * 40;
                    if (position >= 4)
                    {
                        pixelY += 38;
                    }

                    CombatObject combatObject = combat.CombatData[i];
                    _viewer.ShowFieldObject(combatObject, frame: _animationFrame, direction: 3, pixelX, pixelY, surface);
                }
            }
        }
    }

    // FastCombatWin.pas:270
    public void DrawWalls(int originX, int originY, in LockedSurface surface)
    {
        bool HasWall(int firstPartyIndex, int secondPartyIndex)
        {
            CombatParty? firstParty = _viewer.Combat.CombatData.Parties.ItemOrNull((byte)firstPartyIndex);
            CombatParty? secondParty = _viewer.Combat.CombatData.Parties.ItemOrNull((byte)secondPartyIndex);
            bool firstHasWall = firstParty is not null && firstParty.Wall != 0;
            bool secondHasWall = secondParty is not null && secondParty.Wall != 0;
            return firstHasWall ^ secondHasWall;
        }

        originY -= 19 + _hiddenRowCount;
        int image = _viewer.Combat.CombatData.WallType == (int)WallType.Stone ? StoneWallPictureBase : WoodWallPictureBase;

        if (_viewer.Combat.CombatData.WallBreached)
        {
            image += BreachedWallPictureOffset;
        }

        // The places of the walls in the picture of the field. A wall stands on the border between the parts of two parties.
        if (HasWall(1, secondPartyIndex: 6))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image).Show(originX + 180, originY + 218 - 50, lockedSurface: surface);
        }

        if (HasWall(1, secondPartyIndex: 2))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image).Show(originX + 372, originY + 218 - 50, lockedSurface: surface);
        }

        if (HasWall(0, secondPartyIndex: 1))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image + 4).Show(originX + 180, originY + 218, lockedSurface: surface);
        }

        if (HasWall(0, secondPartyIndex: 6))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image + 5).Show(originX + 180, originY + 218, lockedSurface: surface);
        }

        if (HasWall(0, secondPartyIndex: 2))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image + 5).Show(originX + 372, originY + 218, lockedSurface: surface);
        }

        if (HasWall(5, secondPartyIndex: 6))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image + 3).Show(originX + 0, originY + 275, lockedSurface: surface);
        }

        if (HasWall(2, secondPartyIndex: 3))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image + 2).Show(originX + 374, originY + 275, lockedSurface: surface);
        }

        if (HasWall(0, secondPartyIndex: 5))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image + 5).Show(originX + 180, originY + 275, lockedSurface: surface);
        }

        if (HasWall(0, secondPartyIndex: 3))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image + 5).Show(originX + 372, originY + 275, lockedSurface: surface);
        }

        if (HasWall(0, secondPartyIndex: 4))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image + 4).Show(originX + 180, originY + 332, lockedSurface: surface);
        }

        if (HasWall(4, secondPartyIndex: 5))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image + 1).Show(originX + 180, originY + 342, lockedSurface: surface);
        }

        if (HasWall(4, secondPartyIndex: 3))
        {
            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: image + 1).Show(originX + 372, originY + 342, lockedSurface: surface);
        }

        CombatData combatData = _viewer.Combat.CombatData;
        if (combatData.WallType != (int)WallType.None)
        {
            CombatWall? wall = combatData.Wall;
            if (wall is not null)
            {
                if (HasWall(0, secondPartyIndex: 4))
                {
                    HitChance.ShowHitPercent(percent: HitChance.HitPointsToHitPercent(hits: wall.Hits, hitPoints: wall.HitPoints), x: originX + 250, y: originY + 332 - 45, surface: surface, engine: UI.Engine);
                }
                else
                {
                    HitChance.ShowHitPercent(percent: HitChance.HitPointsToHitPercent(hits: wall.Hits, hitPoints: wall.HitPoints), x: originX + 250, y: originY + 218 - 45, surface: surface, engine: UI.Engine);
                }
            }
        }
    }

    // FastCombatWin.pas:316
    public void DrawCombat(int originX, int originY, ref readonly LockedSurface surface)
    {
        Battle combat = _viewer.Combat;
        UpdateShields();
        if (ModeLabel.Text != combat.CombatData.Header)
        {
            ModeLabel.Text = combat.CombatData.Header;
        }

        DrawParties(originX, originY + FieldTop, surface);
        if (combat.CombatData.WallType != (int)WallType.None)
        {
            DrawWalls(originX, originY + FieldTop, surface);
        }

        if (ShowsCircle)
        {
            _viewer.ShowFightingObjects(_animationFrame, originX + 234, originY + 15, surface);
        }

        if (_phase is Phase.GlowOut or Phase.Result)
        {
            for (int partyIndex = 0; partyIndex <= LastPartyIndex; partyIndex++)
            {
                if (combat.CombatData.Parties.ItemOrNull((byte)partyIndex) is not null)
                {
                    // The test above found the party.
                    if (combat.CombatData.Parties[(byte)partyIndex]!.Army.Units.Count == 0)
                    {
                        if (_viewer.Logbook.FinalData.CombatResult is not ((byte)CombatResult.CannotInflictDamage or (byte)CombatResult.Undecided or (byte)CombatResult.CannotBreachWall))
                        {
                            int glow = _phaseFrame / PhaseFramesPerGlowPicture;
                            glow = Math.Abs(((glow + GlowPulsePeak) % GlowPulsePeriod) - GlowPulsePeak);
                            // The parties have the numbers 0 to 7, and each of them has a panel.
                            (int pixelX, int pixelY) = GetPartyPosition(partyIndex)!.Value;
                            ImageDraw.Required(UI.Engine.GamePack.CombatImages, index: glow + DeadPartyGlowPictureBase).ShowClipped(pixelX + originX - 10, pixelY + originY - 9, lockedSurface: surface);
                        }
                    }
                }
            }
        }

        DrawRoundTextOverParties(in surface);
    }

    // FastCombatWin.pas:340
    public void UpdateShields()
    {
        CombatData data = _viewer.Combat.CombatData;
        int left;
        if (data.Players.GetPlayers(data.AttackerPlayer).Player == PlayerId.Independent)
        {
            left = RaceNumber.Independents;
        }
        else
        {
            CombatPlayer player = data.Players.GetPlayers(data.AttackerPlayer);
            left = RaceNumber.ToOriginal(UI.Engine.StrategicMap.Players[player.Player].PlayerRace);
        }

        int leftOpacity = data.Players.GetPlayers(data.CurrentPlayer).SideIndex != 0 ? OtherSideShieldOpacity : FullShieldOpacity;

        if (_phase == Phase.Result)
        {
            leftOpacity = FullShieldOpacity;
        }

        int right;
        if (data.Players.GetPlayers(data.DefenderPlayer).Player == PlayerId.Independent)
        {
            right = RaceNumber.Independents;
        }
        else
        {
            CombatPlayer player = data.Players.GetPlayers(data.DefenderPlayer);
            right = RaceNumber.ToOriginal(UI.Engine.StrategicMap.Players[player.Player].PlayerRace);
        }

        int rightOpacity = data.Players.GetPlayers(data.CurrentPlayer).SideIndex != 1 ? OtherSideShieldOpacity : FullShieldOpacity;

        if (_phase == Phase.Result)
        {
            rightOpacity = FullShieldOpacity;
        }

        if (left != _leftShield || leftOpacity != _leftOpacity)
        {
            _leftShield = left;
            _leftOpacity = leftOpacity.TruncateToByte();
            LeftShieldView.IsDrawn = false;
        }

        if (right != _rightShield || rightOpacity != _rightOpacity)
        {
            _rightShield = right;
            _rightOpacity = rightOpacity.TruncateToByte();
            RightShieldView.IsDrawn = false;
        }
    }

    // FastCombatWin.pas:373
    public void FinishDialog()
    {
        _viewer.Finalize();
        UI.General.Manager.OverlayPriority = 0;
        ExecuteDoneEvent? done = _done;
        EventLog? log = _event;
        _done = null;
        _event = null;
        // The Show method sets the callback and the log together.
        done?.Invoke(log!);
    }

    // FastCombatWin.pas:549
    private void SetPhase(Phase phase)
    {
        _phase = phase;
        _phaseFrame = 0;
    }

    // FastCombatWin.pas:389
    public void FastBattleWindowCreate() => _viewer = new CombatViewer(UI.Engine);

    // FastCombatWin.pas:394
    public void FastBattleWindowDestroy() => _viewer?.Dispose();

    // FastCombatWin.pas:399
    public void CloseButClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        MainWindow.Visible = false;
    }

    // FastCombatWin.pas:405
    public void FCWinDrawSurface(Surface? surface, int left, int top)
    {
        try
        {
            if (!_viewer.Status.Contains(CombatViewerStatuses.Paused))
            {
                _animationFrame += 1;
            }

            if (_phase == Phase.Playback)
            {
                _viewer.Update();
            }

            // The caller passes the surface of the display.
            if (surface!.Lock() is { IsReady: true, Surface: var lockedSurface })
            {
                if (SequencePositionSlider.Position != _viewer.Position)
                {
                    SequencePositionSlider.Position = _viewer.Position;
                }

                Rect clipRectangle = lockedSurface.ClipRectangle;
                clipRectangle.Top = MainWindow.WinTop + (ShowsCircle ? FirstFightRow : 0);
                lockedSurface.ClipRectangle = clipRectangle;
                DrawCombat(MainWindow.WinLeft + 10, MainWindow.WinTop + 10, surface: in lockedSurface);
                _ = surface.Unlock();
            }
        }
        catch (Exception error)
        {
            const string text = "Exception during FastCombatWin.DrawSurface";
            HostLog.CaughtFailure(RtlHost.Logger, error: error, text: text);
            throw new InvalidOperationException(text);
        }
    }

    // FastCombatWin.pas:424
    public void FCWinUpdate()
    {
        try
        {
            int image;
            switch (_phase)
            {
                case Phase.GlowIn:
                    image = _phaseFrame / PhaseFramesPerGlowPicture;
                    if (image > GlowFrameLast)
                    {
                        image = GlowFrameLast;
                    }

                    {
                        if (image != GlowImage.CurrentImage)
                        {
                            GlowImage.CurrentImage = image + GlowPictureBase;
                        }
                    }

                    if (!GlowImage.Visible && ShowsCircle)
                    {
                        GlowImage.Visible = true;
                    }

                    if (_phaseFrame > GlowFadeLastFrame)
                    {
                        SetPhase(Phase.Playback);
                    }

                    break;
                case Phase.Playback:
                    if (GlowImage.CurrentImage != GlowPictureBase + GlowFrameLast)
                    {
                        GlowImage.CurrentImage = GlowPictureBase + GlowFrameLast;
                    }

                    if (!GlowImage.Visible && ShowsCircle)
                    {
                        GlowImage.Visible = true;
                    }

                    {
                        int endPosition = _viewer.EndPosition;
                        if (_viewer.Position >= endPosition)
                        {
                            SetPhase(Phase.GlowOut);
                        }
                    }

                    break;
                case Phase.GlowOut:
                    image = GlowFrameLast - (_phaseFrame / PhaseFramesPerGlowPicture);
                    if (image < 0)
                    {
                        image = 0;
                    }

                    {
                        if (image != GlowImage.CurrentImage)
                        {
                            GlowImage.CurrentImage = image + GlowPictureBase;
                        }
                    }

                    if (!GlowImage.Visible && ShowsCircle)
                    {
                        GlowImage.Visible = true;
                    }

                    if (_phaseFrame > GlowFadeLastFrame)
                    {
                        SetPhase(Phase.Result);
                        _phaseFrame = GlowFadeLastFrame + 1;
                    }

                    break;
                case Phase.Result:
                    if (GlowImage.Visible)
                    {
                        GlowImage.Visible = false;
                        MainWindow.IsDrawn = false;
                    }

                    break;
                default:
                    break;
            }

            MainWindow.SurfaceValid = false;
            _phaseFrame += 1;
        }
        catch (Exception error)
        {
            const string text = "Exception during FastCombatWin.Update";
            HostLog.CaughtFailure(RtlHost.Logger, error: error, text: text);
            throw new InvalidOperationException(text);
        }
    }

    // FastCombatWin.pas:466
    public void InitialViewClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        CombatViewer viewer = _viewer;
        if (viewer is not null && viewer.Status.Contains(CombatViewerStatuses.Initialized))
        {
            viewer.SetPosition(0);
            SetPhase(Phase.Playback);
        }
    }

    // FastCombatWin.pas:479
    public void FinalViewClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        CombatViewer viewer = _viewer;
        if (viewer is not null && viewer.Status.Contains(CombatViewerStatuses.Initialized))
        {
            viewer.SetPosition(viewer.EndPosition + 1);
            SetPhase(Phase.Result);
        }
    }

    // FastCombatWin.pas:492
    public void PauseBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (_viewer is not null && _viewer.Status.Contains(CombatViewerStatuses.Initialized))
        {
            _viewer.Pause();
        }
    }

    // FastCombatWin.pas:498
    public void PlayBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (_viewer is not null && _viewer.Status.Contains(CombatViewerStatuses.Initialized))
        {
            _viewer.Play();
        }
    }

    // FastCombatWin.pas:504
    public void SequencePositionSldChange()
    {
        CombatViewer viewer = _viewer;
        if (viewer is not null && viewer.Status.Contains(CombatViewerStatuses.Initialized))
        {
            viewer.SetPosition(SequencePositionSlider.Position);
            SetPhase(Phase.Playback);
        }
    }

    // FastCombatWin.pas:516
    public void SequenceSpeedSldChange() => _viewer?.SetSpeed((byte)(SequenceSpeedSlider.Max - SequenceSpeedSlider.Position));

    // FastCombatWin.pas:521
    public void LShieldUserDraw(UIComponent sender, LockedSurface surface)
    {
        if (_leftOpacity == FullShieldOpacity)
        {
            ImageDraw.Required(UI.Graphics.Shields, index: _leftShield).Show(MainWindow.WinLeft + sender.WinLeft, MainWindow.WinTop + sender.WinTop, lockedSurface: surface);
        }
        else
        {
            ImageDraw.Required(UI.Graphics.Shields, index: _leftShield).ShowBlended(MainWindow.WinLeft + sender.WinLeft, MainWindow.WinTop + sender.WinTop, lockedSurface: surface, table: GraphicsState.AlphaBlendTable.LookupTables[_leftOpacity]);
        }
    }

    // FastCombatWin.pas:530
    public void RShieldUserDraw(UIComponent sender, LockedSurface surface)
    {
        if (_rightOpacity == FullShieldOpacity)
        {
            ImageDraw.Required(UI.Graphics.Shields, index: _rightShield).Show(MainWindow.WinLeft + sender.WinLeft, MainWindow.WinTop + sender.WinTop, lockedSurface: surface);
        }
        else
        {
            ImageDraw.Required(UI.Graphics.Shields, index: _rightShield).ShowBlended(MainWindow.WinLeft + sender.WinLeft, MainWindow.WinTop + sender.WinTop, lockedSurface: surface, table: GraphicsState.AlphaBlendTable.LookupTables[_rightOpacity]);
        }
    }

    // FastCombatWin.pas:539
    public void FCWinHide() => FinishDialog();

    // FastCombatWin.pas:544
    public void FCWinKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key.DismissesReport)
        {
            MainWindow.Visible = false;
        }
    }

    // A fast battle that fails before the window opens gives the overlay back.
    // The original leaves it (docs/specs/deviations.md section 240).
    internal static void ShowCombatEvent(FastBattleWindow dialog, CombatEventLog eventValue, ExecuteDoneEvent? done)
    {
        EventWindows.CloseForNextLog(dialog.MainWindow, holdsLog: () => dialog._event is not null, finish: dialog.FinishDialog);
        Assert(dialog._event is null, message: "", file: "FastCombatWin.pas", line: 159);

        // The overlay is read after the window of an earlier log closed, because that overlay went with it.
        WindowManager manager = dialog.UI.General.Manager;
        int applied = manager.OverlayPriority;
        int pending = manager.PendingOverlayPriority;
        try
        {
            OpenCombatEvent(dialog, eventValue: eventValue, done: done);
        }
        catch when (!GateSwitches.EmulateOriginalBugs)
        {
            TeardownSequence.RunRelease(name: "fast battle viewer", release: dialog._viewer.Finalize);
            TeardownSequence.RunRelease(name: "fast battle reference", release: () =>
            {
                dialog._event = null;
                dialog._done = null;
                dialog._logbook = null;
            });
            TeardownSequence.RunRelease(name: "fast battle overlay", release: () => manager.RestoreOverlay(applied, pending: pending));
            throw;
        }
    }

    private static void OpenCombatEvent(FastBattleWindow dialog, CombatEventLog eventValue, ExecuteDoneEvent? done)
    {
        dialog.UI.General.Manager.OverlayPriority = WindowManager.ModalOverlayPriority;
        dialog._event = eventValue;
        dialog._done = done;
        dialog._logbook = eventValue.Logbook;
        InitializeCombatDialog(dialog, dialog._logbook);
        dialog.MainWindow.Visible = true;
    }

    internal static void InitializeCombatDialog(FastBattleWindow dialog, CombatLogbook logbook)
    {
        dialog._viewer.Initialize(logbook);
        Battle combat = dialog._viewer.Combat;
        dialog._animationFrame = 0;
        for (int partyIndex = 0; partyIndex <= LastPartyIndex; partyIndex++)
        {
            // The loop counts to 7, so the last arm is index 7.
            Image image = partyIndex switch
            {
                0 => dialog.Party1Background,
                1 => dialog.Party2Background,
                2 => dialog.Party3Background,
                3 => dialog.Party4Background,
                4 => dialog.Party5Background,
                5 => dialog.Party6Background,
                6 => dialog.Party7Background,
                _ => dialog.Party2Background, // Parties 1 and 7 share this panel and never occur together.
            };
            CombatParty? party = combat.CombatData.Parties.ItemOrNull((byte)partyIndex);
            if (party is not null)
            {
                PlayerId? partyPlayer = combat.CombatData.Players.GetPlayers(party.PlayerIndex).Player;
                int partyRace = partyPlayer != PlayerId.Independent ? RaceNumber.ToOriginal(dialog.UI.Engine.StrategicMap.Players[partyPlayer].PlayerRace) : RaceNumber.Independents;
                image.CurrentImage = partyRace + PartyBackgroundPictureBase;
                image.Visible = true;
            }
            else
            {
                if (partyIndex != LastPartyIndex)
                {
                    image.Visible = false;
                }
            }

            // { Original refreshes both side labels inside the party loop. }
            int raceIndex;
            if (combat.CombatData.Players.GetPlayers(combat.CombatData.AttackerPlayer).Player == PlayerId.Independent)
            {
                string independents = dialog.UI.Engine.TranslateResourceString(GameText.IndependentsText);
                dialog.LeftSideLabel.Text = independents;
            }
            else
            {
                CombatPlayer player = combat.CombatData.Players.GetPlayers(combat.CombatData.AttackerPlayer);
                raceIndex = RaceNumber.ToOriginal(dialog.UI.Engine.StrategicMap.Players[player.Player].PlayerRace);
                RaceResource? raceResource = dialog.UI.Engine.GamePack.RaceResources.GetRaceResource(raceIndex);
                dialog.LeftSideLabel.Text = raceResource.RaceName;
            }

            if (combat.CombatData.Players.GetPlayers(combat.CombatData.DefenderPlayer).Player == PlayerId.Independent)
            {
                string independents = dialog.UI.Engine.TranslateResourceString(GameText.IndependentsText);
                dialog.RightSideLabel.Text = independents;
            }
            else
            {
                CombatPlayer player = combat.CombatData.Players.GetPlayers(combat.CombatData.DefenderPlayer);
                raceIndex = RaceNumber.ToOriginal(dialog.UI.Engine.StrategicMap.Players[player.Player].PlayerRace);
                RaceResource? raceResource = dialog.UI.Engine.GamePack.RaceResources.GetRaceResource(raceIndex);
                dialog.RightSideLabel.Text = raceResource.RaceName;
            }
        }

        dialog._viewer.Play();
        dialog.MainWindow.IsDrawn = false;
        int endPosition = dialog._viewer.EndPosition;
        dialog.SequencePositionSlider.Max = endPosition;
        dialog.SequenceSpeedSlider.Position = dialog.SequenceSpeedSlider.Max - dialog._viewer.Delay;
        if (dialog._viewer.EndPosition != -1)
        {
            dialog.SetPhase(Phase.GlowIn);
        }
        else
        {
            dialog.SetPhase(Phase.Result);
        }
    }
}
