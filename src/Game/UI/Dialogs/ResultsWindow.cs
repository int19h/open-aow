// Translated from AoWResultsWin.pas.
using System.Globalization;
using Aow.Game.Audio;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;

using Aow.Game.Events;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.UI.Dialogs;

// player indices, checkbox controls
public sealed partial class ResultsWindow(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public CheckBox Player1CheckBox { get; private set; } = null!;
    public CheckBox Player2CheckBox { get; private set; } = null!;
    public CheckBox Player3CheckBox { get; private set; } = null!;
    public CheckBox Player4CheckBox { get; private set; } = null!;
    public CheckBox Player5CheckBox { get; private set; } = null!;
    public CheckBox Player6CheckBox { get; private set; } = null!;
    public CheckBox Player7CheckBox { get; private set; } = null!;
    public CheckBox Player8CheckBox { get; private set; } = null!;
    public CheckBox Player9CheckBox { get; private set; } = null!;
    public CheckBox Player10CheckBox { get; private set; } = null!;
    public CheckBox Player11CheckBox { get; private set; } = null!;
    public CheckBox Player12CheckBox { get; private set; } = null!;
    public Label TurnLabel { get; private set; } = null!;
    public Memo ResultValuesMemo { get; private set; } = null!;
    public Label SideLabel { get; private set; } = null!;
    public Image AxisImage { get; private set; } = null!;
    public Button ExitButton { get; private set; } = null!;
    public Button ContinueButton { get; private set; } = null!;
    public Panel ResultsPanel { get; private set; } = null!;
    public CheckBox StrengthCheckBox { get; private set; } = null!;
    public CheckBox GoldCheckBox { get; private set; } = null!;
    public CheckBox ArmiesCheckBox { get; private set; } = null!;
    public CheckBox HeroesCheckBox { get; private set; } = null!;
    public CheckBox StructuresCheckBox { get; private set; } = null!;
    public Label KeyMaximumLabel { get; private set; } = null!;
    public CheckBox ManaCheckBox { get; private set; } = null!;

    private int _maxTurns;
    private int _maxGold;
    private int _maxMana;
    private int _maxArmies;

    private int _maxHeroes;
    private int _maxStructures;
    private int _maxStrength;

    // ResultsWinCreate sets both.
    public List<PlayerId> Players { get; private set; } = null!;
    public List<CheckBox> Controls { get; private set; } = null!;

    // AoWResultsWin.pas:93
    public void UpdateSelection()
    {
        _maxTurns = 1;
        _maxGold = 1;
        _maxMana = 1;
        _maxArmies = 1;
        _maxHeroes = 1;
        _maxStructures = 1;
        _maxStrength = 1;
        for (int i = 0, last = Players.Count - 1; i <= last; i++)
        {
            PlayerId player = Players[i];
            PlayerStatistics stats = UI.Engine.StrategicMap.Players[player].Statistics;
            int count = stats.TurnInfo.Count;
            if (_maxTurns < count)
            {
                _maxTurns = stats.TurnInfo.Count;
            }

            for (int j = 0, lastJ = stats.TurnInfo.Count - 1; j <= lastJ; j++)
            {
                TurnInfoItem armyTurnInfo = stats.TurnInfo[j];
                if (_maxArmies < armyTurnInfo.ArmyStrength)
                {
                    _maxArmies = stats.TurnInfo[j].ArmyStrength;
                }

                TurnInfoItem goldTurnInfo = stats.TurnInfo[j];
                if (_maxGold < goldTurnInfo.Gold)
                {
                    _maxGold = stats.TurnInfo[j].Gold;
                }

                TurnInfoItem manaTurnInfo = stats.TurnInfo[j];
                if (_maxMana < manaTurnInfo.Mana)
                {
                    _maxMana = stats.TurnInfo[j].Mana;
                }

                TurnInfoItem heroTurnInfo = stats.TurnInfo[j];
                if (_maxHeroes < heroTurnInfo.Heroes)
                {
                    _maxHeroes = stats.TurnInfo[j].Heroes;
                }

                TurnInfoItem structureTurnInfo = stats.TurnInfo[j];
                if (_maxStructures < structureTurnInfo.Structures)
                {
                    _maxStructures = stats.TurnInfo[j].Structures;
                }

                int superiority = stats.TurnInfo[j].Superiority;
                if (_maxStrength < superiority)
                {
                    _maxStrength = stats.TurnInfo[j].Superiority;
                }
            }
        }

        string turn = UI.Engine.TranslateResourceString(s_turnText);
        TurnLabel.Text = $"{turn} {_maxTurns.ToString(CultureInfo.InvariantCulture)}";
    }

    // AoWResultsWin.pas:250
    public void DrawGraphs(in LockedSurface surface)
    {
        Rect bounds = default;
        // The part of the picture of the axes that lies between them.
        bounds.Left = ResultsPanel.AbsoluteLeft + AxisImage.WinLeft + 5;
        bounds.Top = ResultsPanel.AbsoluteTop + AxisImage.WinTop + 4;
        bounds.Right = ResultsPanel.AbsoluteLeft + AxisImage.WinLeft + 338;
        bounds.Bottom = ResultsPanel.AbsoluteTop + AxisImage.WinTop + 117;
        for (int i = 0, last = Players.Count - 1; i <= last; i++)
        {
            if (GoldCheckBox.Checked)
            {
                DrawGold(Players[i], graphRectangle: bounds, surface);
            }

            if (ManaCheckBox.Checked)
            {
                DrawMana(Players[i], graphRectangle: bounds, surface);
            }

            if (HeroesCheckBox.Checked)
            {
                DrawHeroes(Players[i], graphRectangle: bounds, surface);
            }

            if (StructuresCheckBox.Checked)
            {
                DrawStructures(Players[i], graphRectangle: bounds, surface);
            }

            if (ArmiesCheckBox.Checked)
            {
                DrawArmies(Players[i], graphRectangle: bounds, surface);
            }

            if (StrengthCheckBox.Checked)
            {
                DrawStrength(Players[i], graphRectangle: bounds, surface);
            }
        }
    }

    // AoWResultsWin.pas:123
    public void DrawGraph(LibraryImage? image, List<int> values, int turns, int maximum, in Rect graphRectangle, in LockedSurface surface)
    {
        if (values.Count != 0)
        {
            int width = graphRectangle.Right - graphRectangle.Left;
            int height = graphRectangle.Bottom - graphRectangle.Top;
            float xStep = turns >= 2 ? (float)((double)width / (turns - 1)) : width;

            float yStep = (float)((double)height / maximum);
            int lastY = values[0];
            int startY;
            int endX;
            int nextY;
            int startX;
            int endY;
            for (int turnIndex = 1, last = values.Count - 1; turnIndex <= last; turnIndex++)
            {
                nextY = values[turnIndex];
                startX = Round((double)(turnIndex - 1) * xStep);
                startY = Round((double)lastY * yStep);
                // { Original advances from the rounded previous x coordinate. }
                endX = Round((double)startX + xStep);
                endY = Round((double)nextY * yStep);
                // The scene library has a line image for every race.
                DrawImageLine(image!, startX + graphRectangle.Left, graphRectangle.Bottom - startY, graphRectangle.Left + endX, graphRectangle.Bottom - endY, spacing: 1, lockedSurface: surface);
                lastY = nextY;
            }

            if (values.Count == 1)
            {
                startX = 0;
                nextY = Round((double)lastY * yStep);
                startY = nextY;
                endX = width - 1;
                // { Original repeats the rounding and discards its result. }
                _ = Round((double)lastY * yStep);
                endY = nextY;
                // The scene library has a line image for every race.
                DrawImageLine(image!, startX + graphRectangle.Left, graphRectangle.Bottom - startY, graphRectangle.Left + endX, graphRectangle.Bottom - endY, spacing: 1, lockedSurface: surface);
            }
        }
    }

    // AoWResultsWin.pas:160
    public void DrawGold(PlayerId player, in Rect graphRectangle, in LockedSurface surface)
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        TurnInfo info = strategicMap.Players[player].Statistics.TurnInfo;
        List<int> values = [.. info.Select(static turn => turn.Gold)];

        Player? shownPlayer = strategicMap.Players[player];
        DrawGraph(UI.Graphics.EndScene[RaceNumber.ToOriginal(shownPlayer.PlayerRace) + RaceGraphBase], values, turns: _maxTurns, maximum: _maxGold, graphRectangle, surface);
        KeyMaximumLabel.Text = _maxGold.ToString(CultureInfo.InvariantCulture);
    }

    // AoWResultsWin.pas:175
    public void DrawMana(PlayerId player, in Rect graphRectangle, in LockedSurface surface)
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        TurnInfo info = strategicMap.Players[player].Statistics.TurnInfo;
        List<int> values = [.. info.Select(static turn => turn.Mana)];

        Player? shownPlayer = strategicMap.Players[player];
        DrawGraph(UI.Graphics.EndScene[RaceNumber.ToOriginal(shownPlayer.PlayerRace) + RaceGraphBase], values, turns: _maxTurns, maximum: _maxMana, graphRectangle, surface);
        KeyMaximumLabel.Text = _maxMana.ToString(CultureInfo.InvariantCulture);
    }

    // AoWResultsWin.pas:190
    public void DrawHeroes(PlayerId player, in Rect graphRectangle, in LockedSurface surface)
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        TurnInfo info = strategicMap.Players[player].Statistics.TurnInfo;
        List<int> values = [.. info.Select(static turn => turn.Heroes)];

        Player? shownPlayer = strategicMap.Players[player];
        DrawGraph(UI.Graphics.EndScene[RaceNumber.ToOriginal(shownPlayer.PlayerRace) + RaceGraphBase], values, turns: _maxTurns, maximum: _maxHeroes, graphRectangle, surface);
        KeyMaximumLabel.Text = _maxHeroes.ToString(CultureInfo.InvariantCulture);
    }

    // AoWResultsWin.pas:205
    public void DrawArmies(PlayerId player, in Rect graphRectangle, in LockedSurface surface)
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        TurnInfo info = strategicMap.Players[player].Statistics.TurnInfo;
        List<int> values = [.. info.Select(static turn => turn.ArmyStrength)];

        Player? shownPlayer = strategicMap.Players[player];
        DrawGraph(UI.Graphics.EndScene[RaceNumber.ToOriginal(shownPlayer.PlayerRace) + RaceGraphBase], values, turns: _maxTurns, maximum: _maxArmies, graphRectangle, surface);
        KeyMaximumLabel.Text = _maxArmies.ToString(CultureInfo.InvariantCulture);
    }

    // AoWResultsWin.pas:220
    public void DrawStructures(PlayerId player, in Rect graphRectangle, in LockedSurface surface)
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        TurnInfo info = strategicMap.Players[player].Statistics.TurnInfo;
        List<int> values = [.. info.Select(static turn => turn.Structures)];

        Player? shownPlayer = strategicMap.Players[player];
        DrawGraph(UI.Graphics.EndScene[RaceNumber.ToOriginal(shownPlayer.PlayerRace) + RaceGraphBase], values, turns: _maxTurns, maximum: _maxStructures, graphRectangle, surface);
        KeyMaximumLabel.Text = _maxStructures.ToString(CultureInfo.InvariantCulture);
    }

    // AoWResultsWin.pas:235
    public void DrawStrength(PlayerId player, in Rect graphRectangle, in LockedSurface surface)
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        TurnInfo info = strategicMap.Players[player].Statistics.TurnInfo;
        List<int> values = [.. info.Select(static turn => turn.Superiority)];

        Player? shownPlayer = strategicMap.Players[player];
        DrawGraph(UI.Graphics.EndScene[RaceNumber.ToOriginal(shownPlayer.PlayerRace) + RaceGraphBase], values, turns: _maxTurns, maximum: _maxStrength, graphRectangle, surface);
        KeyMaximumLabel.Text = _maxStrength.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The EndScene cell with the graph color of race 0. The other races are the next cells.</summary>
    private const int RaceGraphBase = 13;

    // AoWResultsWin.pas:270
    public void ResultsWinCreate()
    {
        Players = [];
        Controls =
        [
            Player1CheckBox,
            Player2CheckBox,
            Player3CheckBox,
            Player4CheckBox,
            Player5CheckBox,
            Player6CheckBox,
            Player7CheckBox,
            Player8CheckBox,
            Player9CheckBox,
            Player10CheckBox,
            Player11CheckBox,
            Player12CheckBox,
        ];
    }

    // AoWResultsWin.pas:294
    public void ContinueBtnClick()
    {
        if (!GateSwitches.EmulateOriginalBugs)
        {
            EndGameOver(isClick: true);
            return;
        }

        FinishPyre(UI.PyreScreen);
        UI.General.PlayButtonSound(ButtonSound.Click);
        UI.ResultsWindow.ResultsPanel.Visible = false;
        AudioPlayback.FadeMusicVolume(UI.SoundDialog.MusicVolumeSlider.Position, speed: 2);
        LeaveResults(isHandled: true);
    }

    // The end of the chain defeat or victory screen, results screen, way out. The continue button runs it, and so
    // does a screen of the chain that failed. Every step runs, so a step that fails does not keep the player from
    // the way out. The first failure leaves (docs/specs/deviations.md section 240).
    internal void EndGameOver(bool isClick)
    {
        PyreScreen pyre = UI.PyreScreen;
        GameOverEventLog? log = pyre.GameOverEvent;
        bool isHandled = false;
        TeardownSequence end = new();
        end.Step("effects volume", step: () => AudioPlayback.SetSfxVolume(UI.SoundDialog.EffectsVolumeSlider.Position));
        end.Step("fire", step: pyre.ClearFire);
        end.Step("song", step: () =>
        {
            SongStatus? song = pyre.SavedSongStatus;
            pyre.SavedSongStatus = null;
            if (song is not null)
            {
                _ = SongStatus.RestoreSongStatus(song);
            }
        });
        end.Step("handled", step: () =>
        {
            log?.Handled();
            isHandled = true;
        });
        end.Step("overlay", step: () => UI.General.Manager.OverlayPriority = 0);
        end.Step("done", step: () =>
        {
            ExecuteDoneEvent? done = pyre.TakeDoneHandler();
            pyre.GameOverEvent = null;
            // The pyre screen takes the callback and the log together.
            done?.Invoke(log!);
        });
        if (isClick)
        {
            end.Step("click", step: () => UI.General.PlayButtonSound(ButtonSound.Click));
        }

        end.Step("results panel", step: () => ResultsPanel.Visible = false);
        end.Step("music volume", step: () => AudioPlayback.FadeMusicVolume(UI.SoundDialog.MusicVolumeSlider.Position, speed: 2));
        end.Step("way out", step: () => LeaveResults(isHandled));
        end.Finish();
    }

    // A game that is over leaves for the title or the campaign map. A game that goes on shows its map.
    // A fallen player that the game did not take out keeps the turn for ever, so that game ends too.
    private void LeaveResults(bool isHandled)
    {
        bool isOver = UI.Engine.StrategicMap.GameStatus == StrategicMapGameStatus.Terminated;
        if (isOver && UI.Engine.Campaign is not null)
        {
            WorldMap.ShowCampaignMap(UI.WorldMap);
        }
        else if (isOver || !isHandled)
        {
            UI.General.ReturnToTitle();
        }
        else
        {
            UI.TitleWindow.MainWindow.Visible = false;
            VideoDialog.SetVideoMode(UI.VideoDialog, fullScreen: VideoDialog.ScreenMode.Game);
            UI.VideoDialog.ApplyMode();
        }
    }

    // AoWResultsWin.pas:313
    public void ExitBtnClick()
    {
        ResultsPanel.Visible = false;
        UI.General.ReturnToTitle();
    }

    // AoWResultsWin.pas:319
    public void ResultsPnlUpdate() => UI.PyreScreen.DeadPnlUpdate();

    // AoWResultsWin.pas:324
    public void AxisDraw(LockedSurface surface) => DrawGraphs(surface);

    // AoWResultsWin.pas:329
    public void AgendaChange() => ResultsPanel.IsDrawn = false;

    // AoWResultsWin.pas:334
    public void ResultsPnlShow() => UpdateSelection();

    // AoWResultsWin.pas:339
    public void P1CBPreDraw(CheckBox sender, LockedSurface surface, int slot)
    {
        CheckBox component = sender;
        if (slot < Players.Count)
        {
            Rect faceRectangle = new(component.WinLeft + ResultsPanel.AbsoluteLeft + 1, component.WinTop + ResultsPanel.AbsoluteTop + 1, component.WinLeft + component.WinWidth + ResultsPanel.AbsoluteLeft - 1, component.WinTop + component.WinHeight + ResultsPanel.AbsoluteTop - 1);
            PlayerId player = Players[slot];
            if (UI.Engine.StrategicMap.Players[player].GetFace() is not null)
            {
                // The face that the test found is the face of the leader.
                UI.Engine.StrategicMap.Players[player].Leader!.ShowFace(faceRectangle, lockedSurface: surface);
            }

            Player? playerPlayerRace = UI.Engine.StrategicMap.Players[player];
            ImageDraw.Required(UI.Graphics.RelationWindow, index: RaceNumber.ToOriginal(playerPlayerRace.PlayerRace) + UIGraphics.RaceFrameBase).ShowClipped(component.WinLeft + ResultsPanel.AbsoluteLeft, component.WinTop + ResultsPanel.AbsoluteTop, lockedSurface: surface);
        }
    }

    // AoWResultsWin.pas:355
    public void P1CBChange(CheckBox sender, int slot)
    {
        CheckBox control = sender;
        if (control.Checked)
        {
            if (Players.Count > slot)
            {
                PlayerId player = Players[slot];
                string nameEx = UI.Engine.StrategicMap.Players[player].GetNameWithRace();
                SideLabel.Text = nameEx;
            }

            ResultValuesMemo.Items.Clear();
            _ = ResultValuesMemo.Items.Add("0%");
            _ = ResultValuesMemo.Items.Add("0%");
            _ = ResultValuesMemo.Items.Add("0%");
            _ = ResultValuesMemo.Items.Add("0%");
        }
    }

    private static readonly string s_turnText = "Turn";

    private static void FinishPyre(PyreScreen dialog)
    {
        AudioPlayback.SetSfxVolume(dialog.UI.SoundDialog.EffectsVolumeSlider.Position);
        dialog.ClearFire();
        if (dialog.SavedSongStatus is not null)
        {
            _ = SongStatus.RestoreSongStatus(dialog.SavedSongStatus);
            dialog.SavedSongStatus = null;
        }
        // The pyre screen is open only with its log.
        dialog.GameOverEvent!.Handled();
        dialog.UI.General.Manager.OverlayPriority = 0;
        ExecuteDoneEvent? done = dialog.TakeDoneHandler();
        GameOverEventLog gameOverLog = dialog.GameOverEvent;
        dialog.GameOverEvent = null;
        done?.Invoke(gameOverLog);
    }

    private static void DrawImageLine(LibraryImage image, int startX, int startY, int endX, int endY, int spacing, in LockedSurface lockedSurface)
    {
        int stepsToNextImage = 0;
        int currentX;
        int currentY;
        if (startX > endX)
        {
            currentX = endX;
            endX = startX;
            startX = currentX;
            currentY = endY;
            endY = startY;
            startY = currentY;
        }
        else
        {
            currentX = startX;
            currentY = startY;
        }
        int deltaX;
        int deltaY;
        int decisionStep;
        int twiceDeltaY;
        int lineError;
        if (startY <= endY)
        {
            deltaX = endX - startX;
            deltaY = endY - startY;
            if (deltaY >= deltaX)
            {
                decisionStep = (deltaX - deltaY) * 2;
                int twiceDeltaX = deltaX * 2;
                lineError = twiceDeltaX - deltaY;
                for (; currentY != endY; currentY++)
                {
                    if (stepsToNextImage == 0)
                    {
                        image.Show(currentX, currentY, in lockedSurface);
                        stepsToNextImage = spacing;
                    }
                    else
                    {
                        stepsToNextImage--;
                    }
                    if (lineError >= 0)
                    {
                        lineError += decisionStep;
                        currentX++;
                    }
                    else
                    {
                        lineError += twiceDeltaX;
                    }
                }
                if (stepsToNextImage == 0)
                {
                    image.Show(currentX, currentY, in lockedSurface);
                }
                return;
            }
            decisionStep = (deltaY - deltaX) * 2;
            twiceDeltaY = deltaY * 2;
            lineError = twiceDeltaY - deltaX;
            for (; currentX != endX; currentX++)
            {
                if (stepsToNextImage == 0)
                {
                    image.Show(currentX, currentY, in lockedSurface);
                    stepsToNextImage = spacing;
                }
                else
                {
                    stepsToNextImage--;
                }
                if (lineError >= 0)
                {
                    lineError += decisionStep;
                    currentY++;
                }
                else
                {
                    lineError += twiceDeltaY;
                }
            }
            if (stepsToNextImage == 0)
            {
                image.Show(currentX, currentY, in lockedSurface);
            }
            return;
        }
        deltaX = endX - startX;
        deltaY = startY - endY;
        if (deltaY >= deltaX)
        {
            decisionStep = (deltaX - deltaY) * 2;
            int twiceDeltaX = deltaX * 2;
            lineError = twiceDeltaX - deltaY;
            while (currentY != endY)
            {
                if (stepsToNextImage == 0)
                {
                    image.Show(currentX, currentY, in lockedSurface);
                    stepsToNextImage = spacing;
                }
                else
                {
                    stepsToNextImage--;
                }
                if (lineError >= 0)
                {
                    lineError += decisionStep;
                    currentX++;
                }
                else
                {
                    lineError += twiceDeltaX;
                }
                currentY--;
            }
            if (stepsToNextImage == 0)
            {
                image.Show(currentX, currentY, in lockedSurface);
            }
            return;
        }
        decisionStep = (deltaY - deltaX) * 2;
        twiceDeltaY = deltaY * 2;
        lineError = twiceDeltaY - deltaX;
        for (; currentX != endX; currentX++)
        {
            if (stepsToNextImage == 0)
            {
                image.Show(currentX, currentY, in lockedSurface);
                stepsToNextImage = spacing;
            }
            else
            {
                stepsToNextImage--;
            }
            if (lineError >= 0)
            {
                lineError += decisionStep;
                currentY--;
            }
            else
            {
                lineError += twiceDeltaY;
            }
        }
        if (stepsToNextImage == 0)
        {
            image.Show(currentX, currentY, in lockedSurface);
        }
    }
}
