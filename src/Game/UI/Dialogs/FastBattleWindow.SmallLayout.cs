using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// The battle on an image lower than 480 rows (issue 778). The window leaves out the dragons with the circle at the
// top, because the circle only repeats the two units that fight. Everything below moves up as one block. What does not
// fit above a very low image stays at the upper edge (issue 788).
public sealed partial class FastBattleWindow
{
    private const int FullHeight = 460;

    // The two shields and their curls start at this row.
    private const int FirstNeededRow = 88;

    // The three pictures with the dragons end at this row. The frame of the parties starts here.
    private const int DragonRowCount = 106;

    // A shield is in a circle of gold curls, which reaches into the pictures with the dragons.
    private const int LeftCurlsX = 35;
    private const int RightCurlsX = 545;
    private const int CurlsY = 131;
    private const int CurlsRadius = 36;

    private const int RoundTextTop = 115;
    private const int RoundTextTopInParty = 5;
    private const int FightPanelTop = 25;
    private const int SidePanelTop = 101;

    // The fighting units in the circle are drawn from this row on.
    private const int FirstFightRow = 24;

    // The rows of the full window that are above the upper edge of the window, 0 on a full image.
    private int _hiddenRowCount;

    private bool ShowsCircle => _hiddenRowCount == 0;

    public override void Loaded()
    {
        base.Loaded();
        MainWindow.SmallLayout = ArrangeSmall;
        MainWindow.TouchAreas = new TouchAreas([SequencePositionSlider, SequenceSpeedSlider]);
        MainWindow.LayoutSwitched += (_, _) => _hiddenRowCount = FullHeight - MainWindow.WinHeight;
        MainWindow.BackgroundDrawn += (_, e) => DrawSmallFrame(e.Surface);
    }

    private void ArrangeSmall()
    {
        MainWindow.WinHeight = Math.Min(FullHeight - FirstNeededRow, val2: UI.General.Manager.WinHeight);
        int hiddenRowCount = FullHeight - MainWindow.WinHeight;
        foreach (UIComponent control in MainWindow.Children)
        {
            if (control.Alignment.AlignHeight == AlignHeight.Top)
            {
                control.Alignment.TopOffset = Math.Max(0, val2: control.Alignment.TopOffset - hiddenRowCount);
            }
            else if (control.Alignment.AlignHeight == AlignHeight.None)
            {
                control.WinTop = Math.Max(0, val2: control.WinTop - hiddenRowCount);
            }
        }

        GlowImage.Visible = false;
        ModeLabel.Visible = hiddenRowCount <= RoundTextTop;
        // Three empty panels: one in the circle and one around each shield. They end where the block ends them, or they
        // take the presses for what is below. They are not hidden, because a panel that is shown again goes to the front.
        CutEmptyPanel("FightPnl", fullTop: FightPanelTop);
        CutEmptyPanel("LSidePnl", fullTop: SidePanelTop);
        CutEmptyPanel("RSidePnl", fullTop: SidePanelTop);

        void CutEmptyPanel(string name, int fullTop)
        {
            UIComponent panel = NamedControl(name);
            panel.WinHeight = Math.Max(0, val2: panel.WinHeight - Math.Max(0, val2: hiddenRowCount - fullTop));
        }
    }

    // The text with the round and the result has no row above the parties on a very low image. It lies over the upper
    // rows of the middle party there, below the frame of the party.
    private void DrawRoundTextOverParties(ref readonly LockedSurface surface)
    {
        if (_hiddenRowCount <= RoundTextTop)
        {
            return;
        }

        ModeLabel.Font.Color = ModeLabel.Color;
        ModeLabel.Font.SetTextCentered(MainWindow.AbsoluteLeft + (MainWindow.WinWidth / 2), MainWindow.AbsoluteTop + RoundTextTopInParty, text: ModeLabel.Text, lockedSurface: surface);
    }

    // The window draws its frame for its own height first. This draws the frame of the full height over it, moved up.
    private void DrawSmallFrame(LockedSurface surface)
    {
        if (ShowsCircle)
        {
            return;
        }

        int left = MainWindow.WinLeft;
        int top = MainWindow.WinTop - _hiddenRowCount;
        int right = left + MainWindow.WinWidth;
        int bottom = MainWindow.WinTop + MainWindow.WinHeight;
        _ = PixelFormats.ColorFillSurfaceDescription(new Rect(left, MainWindow.WinTop, right, bottom), color: MainWindow.MaskColor, lockedSurface: surface);
        // The window is open, so it has its libraries.
        InterfaceImageLibrary library = MainWindow.ImageLibraryFrame!;
        SizedRectangle full = new(left, top, MainWindow.WinWidth, FullHeight);
        Rect clip = surface.ClipRectangle;
        if (surface.TryNarrowClip(new Rect(left, Math.Max(MainWindow.WinTop, val2: top + DragonRowCount), right, bottom)))
        {
            library.DrawFrame(MainWindow.ImageLibraryIndexFrame, area: full, lockedSurface: ref surface);
            SizedRectangle interior = new(left + MainWindow.FrameLeft, top + DragonRowCount, MainWindow.FrameRight - MainWindow.FrameLeft, MainWindow.FrameBottom + _hiddenRowCount - DragonRowCount);
            MainWindow.ImageLibraryTexture!.DrawTiled(MainWindow.ImageLibraryIndexTexture, area: interior, lockedSurface: ref surface);
        }

        for (int row = _hiddenRowCount; row < DragonRowCount; row++)
        {
            int distance = CurlsY - row;
            int halfWidth = (int)Math.Sqrt(Math.Max(0, val2: (CurlsRadius * CurlsRadius) - (distance * distance)));
            foreach (int center in (ReadOnlySpan<int>)[LeftCurlsX, RightCurlsX])
            {
                surface.ClipRectangle = clip;
                if (surface.TryNarrowClip(new Rect(left + center - halfWidth, top + row, left + center + halfWidth, top + row + 1)))
                {
                    library.DrawFrame(MainWindow.ImageLibraryIndexFrame, area: full, lockedSurface: ref surface);
                }
            }
        }
    }
}
