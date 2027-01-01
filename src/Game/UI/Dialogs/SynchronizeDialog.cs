// Translated from AoWSyncDlg.pas.
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class SynchronizeDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Image LeftShield { get; private set; } = null!;
    public Label PlayerNameLabel { get; private set; } = null!;
    public Label PlayerRaceLabel { get; private set; } = null!;
    public Label TurnLabel { get; private set; } = null!;
    public Image RightShield { get; private set; } = null!;

    // AoWSyncDlg.pas:45
    public PlayerSetupSettings? FindPlayerSetup()
    {
        int index = UI.SetupEvents.SetupControl.Settings.IndexOfRemoteId(UI.SetupEvents.SetupControl.RemotePlayer.RemoteId);
        return index != -1 ? UI.SetupEvents.SetupControl.Settings.ItemOrNull(index) : null;
    }

    // The opening of the frame for the face, in the window.
    private const int FaceLeft = 188;
    private const int FaceTop = 40;

    // AoWSyncDlg.pas:54
    public void FaceFramePreDraw(LockedSurface surface)
    {
        PlayerSetupSettings? settings = FindPlayerSetup();
        if (settings is not null)
        {
            Rect faceRectangle = new(Window.WinLeft + FaceLeft, Window.WinTop + FaceTop, Window.WinLeft + FaceLeft + UIGraphics.FaceWidth, Window.WinTop + FaceTop + UIGraphics.FaceHeight);
            settings.Leader.ShowFace(faceRectangle, lockedSurface: surface);
        }
    }

    // AoWSyncDlg.pas:67
    public void DlgShow()
    {
        PlayerSetupSettings? settings = FindPlayerSetup();
        if (settings is not null)
        {
            if (!UI.SetupEvents.SetupControl.Settings.CustomizeLeaders)
            {
                int remotePlayerIndex = UI.SetupEvents.SetupControl.Settings.RemotePlayers.IndexOfRemoteId(UI.SetupEvents.SetupControl.RemotePlayer.RemoteId);
                if (remotePlayerIndex != -1)
                {
                    RemotePlayer player = UI.SetupEvents.SetupControl.Settings.RemotePlayers[remotePlayerIndex];
                    PlayerNameLabel.Text = player.Name;
                }
                else
                {
                    PlayerNameLabel.Text = settings.Leader.HeroName;
                }
            }
            else
            {
                PlayerNameLabel.Text = settings.Leader.HeroName;
            }

            string raceNamesPlural = UI.Engine.TranslateResourceString(GameTables.RaceNamesPluralTexts[settings.Race]);
            PlayerRaceLabel.Text = raceNamesPlural;
            int dayNumber = UI.Engine.StrategicMap.Day;
            if (dayNumber == 0)
            {
                dayNumber = 1;
            }

            string day = UI.Engine.TranslateResourceString(GameText.DayText);
            TurnLabel.Text = $"{day} {dayNumber.ToString(CultureInfo.InvariantCulture)}";
            LeftShield.CurrentImage = settings.Race + UIGraphics.ShieldListRaceBase;
            RightShield.CurrentImage = settings.Race + UIGraphics.ShieldListRaceBase;
        }
    }
}
