// Translated from AoWUnitSelDlg.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;

using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Graphics;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// unit selector. retained event log
public sealed partial class UnitSelectionDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Panel UnitPanel { get; set; } = null!;
    public Panel SourcePanel { get; private set; } = null!;
    public Label SourceNameLabel { get; private set; } = null!;
    public CheckBox Unit1CheckBox { get; set; } = null!;
    public CheckBox Unit2CheckBox { get; private set; } = null!;
    public CheckBox Unit3CheckBox { get; private set; } = null!;
    public CheckBox Unit4CheckBox { get; private set; } = null!;
    public CheckBox Unit5CheckBox { get; private set; } = null!;
    public CheckBox Unit6CheckBox { get; private set; } = null!;
    public CheckBox Unit7CheckBox { get; private set; } = null!;
    public CheckBox Unit8CheckBox { get; private set; } = null!;
    public Image SourceFace { get; private set; } = null!;
    public Label SelectionInfoLabel { get; private set; } = null!;
    public Label SelectionLabel { get; private set; } = null!;

    // The selector that the open window shows. Execute sets it and the hide clears it.
    [AllowNull]
    public UnitSelector Event { get; set; }

    public UnitSelector? EventOrNull => Event;

    // The activation of the open window. It carries the selector and ends it.
    private UnitSelectionActivation? _activation;

    // AoWUnitSelDlg.pas:66
    public void DrawUnit(int index, int x, int y, ref LockedSurface lockedSurface)
    {
        UnitShowInfo info;
        if (index < Event.Units.GetCount())
        {
            Rect saveRectangle = lockedSurface.ClipRectangle;
            Rect rectangle = new(x + 5, y + 4, x + 46, y + 56);
            if (!lockedSurface.TryNarrowClip(rectangle))
            {
                return;
            }

            Units.Alignment alignment = Event.Units.GetUnit(index).GetAlignment();
            LibraryImage? image;
            if ((int)alignment < UI.Graphics.UnitBackgrounds.Count)
            {
                // { D3 masks the enum index after the original full-byte guard. }
                image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: (int)alignment);
                image.ShowClipped(x + 25 - (image.Width / 2), y + 30 - (image.Height / 2), lockedSurface);
            }

            info = default;
            info.Direction = 3;
            info.Overlays = UnitOverlayModes.HitPoints | UnitOverlayModes.Rank;
            _ = Event.Units.GetUnit(index).Show(x - 8, y - 5, lockedSurface, info);
            if (((Event.Selectable >>> index) & 1) == 0)
            {
                image = ImageDraw.Required(UI.Graphics.UnitBackgrounds, index: 7);
                image.ShowClipped(x + 25 - (image.Width / 2), y + 30 - (image.Height / 2), lockedSurface);
            }

            lockedSurface.ClipRectangle = saveRectangle;
        }
    }

    // AoWUnitSelDlg.pas:177
    public void ResetSelection()
    {
        ClearEvent();

        Unit1CheckBox.Checked = false;
        Unit2CheckBox.Checked = false;
        Unit3CheckBox.Checked = false;
        Unit4CheckBox.Checked = false;
        Unit5CheckBox.Checked = false;
        Unit6CheckBox.Checked = false;
        Unit7CheckBox.Checked = false;
        Unit8CheckBox.Checked = false;
        SelectionInfoLabel.Text = "";
    }

    // An open that throws leaves no window and no activation behind.
    public void Execute(UnitSelectionActivation request)
    {
        try
        {
            Open(request);
        }
        catch
        {
            TeardownSequence.RunRelease(name: "ability activation", release: ClearEvent);
            TeardownSequence.RunRelease(name: "half open window", release: () => Window.Visible = false);
            throw;
        }
    }

    // AoWUnitSelDlg.pas:186
    private void Open(UnitSelectionActivation request)
    {
        ResetSelection();
        _activation = request;
        // The ability gives the request its selector before the dialog opens.
        Event = request.UnitSelector;
        Troop? sourceUnit = UI.Engine.StrategicMap.UnitControl.FindUnitInPlay(Event.SourceUnitId);
        if (sourceUnit is not null)
        {
            SourcePanel.Visible = true;
            string name = sourceUnit.GetName();
            SourceNameLabel.Text = name;
        }
        else
        {
            SourcePanel.Visible = false;
        }

        SelectionLabel.Text = Event.Caption;
        Window.HasSubject = () => EventOrNull is null || UI.Engine.StrategicMap.UnitControl.FindUnitInPlay(Event.SourceUnitId) is not null;
        Window.Visible = true;
    }

    // AoWUnitSelDlg.pas:95
    public void ClearEvent()
    {
        _activation?.Dispose();
        _activation = null;
        Event = null;
    }

    // AoWUnitSelDlg.pas:101
    public void CloseClick()
    {
        UI.General.PlayButtonSound(0);
        Window.Visible = false;
    }

    // AoWUnitSelDlg.pas:107
    public void SelectBtnClick()
    {
        UI.General.PlayButtonSound(0);
        if (!Window.ValidateSubject())
        {
            return;
        }

        if (UI.Engine.StrategicMap.WarnUnlessAllowed(Event.CanSelect()))
        {
            _ = Event.Select();
            Window.Visible = false;
        }
    }

    // AoWUnitSelDlg.pas:120
    public void U1Change(CheckBox sender, int slot)
    {
        if (!Window.ValidateSubject())
        {
            return;
        }

        if (sender.Checked)
        {
            if (!Event.IsCanceled)
            {
                Event.SetSelection((1 << slot).TruncateToByte());
            }
            else
            {
                Event.SetSelection((Event.Selection | (1 << slot)).TruncateToByte());
            }
        }
        else
        {
            Event.SetSelection(Event.Selection & ~(1 << slot));
        }

        Unit1CheckBox.Checked = (Event.Selection & 1) != 0;
        Unit2CheckBox.Checked = (Event.Selection & 0b0010) != 0;
        Unit3CheckBox.Checked = (Event.Selection & 0b0100) != 0;
        Unit4CheckBox.Checked = (Event.Selection & 0b1000) != 0;
        Unit5CheckBox.Checked = (Event.Selection & 0b0001_0000) != 0;
        Unit6CheckBox.Checked = (Event.Selection & 0b0010_0000) != 0;
        Unit7CheckBox.Checked = (Event.Selection & 0b0100_0000) != 0;
        Unit8CheckBox.Checked = (Event.Selection & 0b1000_0000) != 0;
        if ((Event.Selectable & (1 << slot)) != 0)
        {
            if (sender.Checked)
            {
                UI.General.PlayButtonSound(1);
            }
            else
            {
                UI.General.PlayButtonSound(2);
            }
        }

        if (Event.Selection != 0)
        {
            SelectionInfoLabel.TextColor = Event.CanSelect().IsAllowed ? Color.Black : new Color(149, 0, 0);
        }
        else
        {
            SelectionInfoLabel.Text = "";
        }
    }

    // AoWUnitSelDlg.pas:146
    public void U1PreDraw(CheckBox sender, LockedSurface lockedSurface, int slot) => DrawUnit(slot, UnitPanel.AbsoluteLeft + sender.WinLeft, UnitPanel.AbsoluteTop + sender.WinTop, ref lockedSurface);

    // AoWUnitSelDlg.pas:151
    public void SourceFacePreDraw(LockedSurface lockedSurface)
    {
        Rect faceRectangle = default;
        if (EventOrNull is not null)
        {
            Troop? sourceUnit = UI.Engine.StrategicMap.UnitControl.FindUnitInPlay(Event.SourceUnitId);
            if (sourceUnit is not null)
            {
                faceRectangle.Left = SourceFace.WinLeft + SourcePanel.AbsoluteLeft;
                faceRectangle.Right = SourceFace.WinWidth + faceRectangle.Left;
                faceRectangle.Top = SourceFace.WinTop + SourcePanel.AbsoluteTop;
                faceRectangle.Bottom = SourceFace.WinHeight + faceRectangle.Top;

                sourceUnit.GetFace()?.ShowStretched(faceRectangle, lockedSurface);
            }
        }
    }

    // AoWUnitSelDlg.pas:171
    public void DlgHide() => ClearEvent();
}
