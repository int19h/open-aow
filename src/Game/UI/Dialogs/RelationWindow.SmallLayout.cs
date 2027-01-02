using System.Globalization;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Graphics;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// The relations on an image lower than 480 rows (issue 778). The row of icons between the leaders and the races goes
// away. What it shows is a small badge on the portrait of each leader. A gold frame marks the selected leader, because
// the row has no room for a portrait that moves down. An image that has no room for the icons above the races either
// shows them in the same way (issue 788).
public partial class RelationWindow
{
    // The rows that the window has without the icons of the leaders and with a lower row of icons above the races.
    private const int SmallHeight = 370;

    private const int LeaderRowTop = 10;

    // A selected portrait moves by this many rows towards the icons.
    private const int SelectionRowCount = 10;

    private const int BadgeSize = 26;
    private const int SelectionFrameWidth = 2;

    private static readonly Color s_selectionColor = new(255, 215, 90);

    // The row of icons above the races starts at this row. Its discs need 38 of the 48 rows.
    private const int IconRowTop = 74;
    private const int IconRowCount = 48;

    // The row with these icons gives this many rows. An image that has even less room does not show the row.
    private const int MostRowsFromIcons = 12;

    // The row of the background picture with the first row of the icons, and the row with the portraits of the races.
    private const int BackgroundIconRow = 134;
    private const int BackgroundRaceRow = 184;

    private bool _isSmall;

    // The rows that an image lower than SmallHeight does not have. The row of icons above the races gives them.
    private int _missingRowCount;

    private int RaceRowTop => _isSmall ? 123 - _missingRowCount : 185;

    private bool HasRaceIcons => _missingRowCount <= MostRowsFromIcons;

    private int SelectedRaceTop => HasRaceIcons ? RaceRowTop - SelectionRowCount : RaceRowTop;

    private int SelectedLeaderTop => _isSmall ? LeaderRowTop : LeaderRowTop + SelectionRowCount;

    public override void Loaded()
    {
        base.Loaded();
        MainWindow.SmallLayout = ArrangeSmall;
        MainWindow.TouchAreas = new TouchAreas([BribeGoldSlider, BribeManaSlider]);
        MainWindow.LayoutSwitched += (_, _) => PlacePortraits();
        MainWindow.BackgroundDrawn += (_, e) => DrawSmallBackground(MainWindow.WinLeft, MainWindow.WinTop, right: MainWindow.WinLeft + MainWindow.WinWidth, bottom: MainWindow.WinTop + MainWindow.WinHeight, surface: e.Surface);
        for (int slot = 0; slot < RowSlotCount; slot++)
        {
            int leaderSlot = slot;
            CheckBox portrait = (CheckBox)NamedControl($"P{(slot + 1).ToString(CultureInfo.InvariantCulture)}CB");
            portrait.Drawn += (_, e) => DrawSmallPortrait(portrait, slot: leaderSlot, surface: e.Surface);

            // The lines of an icon above a race go up into the slot of a leader, which can be empty.
            Image raceIcon = (Image)NamedControl($"R{(slot + 1).ToString(CultureInfo.InvariantCulture)}I");
            raceIcon.Drawn += (_, e) => DrawSmallBackground(raceIcon.AbsoluteLeft, raceIcon.AbsoluteTop, right: raceIcon.AbsoluteLeft + raceIcon.WinWidth, bottom: MainWindow.WinTop + IconRowTop, surface: e.Surface);
            CheckBox race = (CheckBox)NamedControl($"R{(slot + 1).ToString(CultureInfo.InvariantCulture)}CB");
            race.Drawn += (_, e) => DrawSmallRace(race, slot: leaderSlot, surface: e.Surface);
        }

        // The glow of the player who has the turn lies above the portrait and colors the badge.
        PlayerGlow.Drawn += (_, e) =>
        {
            if (UI.Engine.StrategicMapOrNull?.SeatedPlayer is { } seatedPlayer && Players.IndexOf(seatedPlayer) is >= 0 and var slot)
            {
                DrawSmallPortrait(SlotCheckBoxes[slot], slot, surface: e.Surface);
            }
        };
    }

    private void ArrangeSmall()
    {
        MainWindow.WinHeight = Math.Min(SmallHeight, val2: UI.General.Manager.WinHeight);
        int missingRowCount = SmallHeight - MainWindow.WinHeight;
        for (int slot = 0; slot < RowSlotCount; slot++)
        {
            SlotImages[slot].Visible = false;
            Image raceIcon = SlotImages[slot + RowSlotCount];
            raceIcon.Alignment.TopOffset = 66 - (missingRowCount / 2);
            raceIcon.Visible = missingRowCount <= MostRowsFromIcons;
        }

        ActionPanel.Alignment.TopOffset = 188 - missingRowCount;
    }

    // The places of the portraits depend on what the player selects, so they are not part of ArrangeSmall.
    private void PlacePortraits()
    {
        _isSmall = UI.General.Manager.IsSmallImage;
        _missingRowCount = _isSmall ? SmallHeight - MainWindow.WinHeight : 0;
        for (int slot = 0; slot < RowSlotCount; slot++)
        {
            SlotCheckBoxes[slot].Alignment.TopOffset = slot == SelectedIndex ? SelectedLeaderTop : LeaderRowTop;
            SlotCheckBoxes[slot + RowSlotCount].Alignment.TopOffset = slot + RaceSlotBase == SelectedIndex ? SelectedRaceTop : RaceRowTop;
        }

        // The window also takes its place while no game is loaded, and then nobody has the turn.
        bool isSeatedPlayerSelected = SelectedPlayer is { } player && player == UI.Engine.StrategicMapOrNull?.SeatedPlayer;
        PlayerGlow.Alignment.TopOffset = isSeatedPlayerSelected ? SelectedLeaderTop : LeaderRowTop;
        ShowSmallToolTips();
        RelationPanel.Aligned = false;
        RelationPanel.Setup();
    }

    // The tool tip of an icon goes to the portrait with the badge.
    private void ShowSmallToolTips()
    {
        for (int slot = 0; slot < Players.Count && slot < RowSlotCount; slot++)
        {
            ShowStatus(slot, isBadge: _isSmall);
        }

        for (int slot = 0; slot < Races.Count && slot < RowSlotCount; slot++)
        {
            ShowStatus(slot + RowSlotCount, isBadge: !HasRaceIcons);
        }

        void ShowStatus(int slot, bool isBadge)
        {
            DelphiStringList lines = SlotCheckBoxes[slot].ToolTipText;
            while (lines.Count > 1)
            {
                lines.Delete(1);
            }

            if (isBadge && SlotImages[slot].ToolTipText is { Count: > 0 } status)
            {
                _ = lines.Add(status[0]);
            }
        }
    }

    // Draws a part of the background without the rows that a small image leaves out.
    private void DrawSmallBackground(int left, int top, int right, int bottom, LockedSurface surface)
    {
        if (!_isSmall)
        {
            return;
        }

        LibraryImage background = ImageDraw.Required(MainWindow.ImageLibraryTexture, index: MainWindow.ImageLibraryIndexTexture);
        int raceRow = IconRowTop + IconRowCount - _missingRowCount;
        DrawRows(0, firstRow: 0, lastRow: IconRowTop);
        DrawRows(BackgroundIconRow + (_missingRowCount / 2), firstRow: IconRowTop, lastRow: raceRow);
        DrawRows(BackgroundRaceRow, firstRow: raceRow, lastRow: MainWindow.WinHeight);

        void DrawRows(int backgroundRow, int firstRow, int lastRow)
        {
            LockedSurface part = surface;
            if (part.TryNarrowClip(new Rect(left, Math.Max(top, val2: MainWindow.WinTop + firstRow), right, Math.Min(bottom, val2: MainWindow.WinTop + lastRow))))
            {
                background.Show(MainWindow.WinLeft, MainWindow.WinTop + firstRow - backgroundRow, lockedSurface: part);
            }
        }
    }

    private void DrawSmallPortrait(CheckBox portrait, int slot, LockedSurface surface)
    {
        if (!_isSmall)
        {
            return;
        }

        int left = portrait.AbsoluteLeft;
        int top = portrait.AbsoluteTop;
        if (LeaderStatusIcon(slot) is { } icon)
        {
            DrawBadge(icon, left + ((portrait.WinWidth - BadgeSize) / 2), top + portrait.WinHeight - BadgeSize - SelectionFrameWidth, surface);
        }

        if (slot == SelectedIndex)
        {
            DrawSelection(portrait, surface);
        }
    }

    private void DrawSmallRace(CheckBox portrait, int slot, LockedSurface surface)
    {
        if (HasRaceIcons)
        {
            return;
        }

        // The lower part of the portrait has the change that an action makes to the relation.
        if (RaceStatusIcon(slot) is { } icon)
        {
            DrawBadge(icon, portrait.AbsoluteLeft + SelectionFrameWidth, portrait.AbsoluteTop + SelectionFrameWidth, surface);
        }

        if (slot + RaceSlotBase == SelectedIndex)
        {
            DrawSelection(portrait, surface);
        }
    }

    private static void DrawSelection(CheckBox portrait, LockedSurface surface)
    {
        int left = portrait.AbsoluteLeft;
        int top = portrait.AbsoluteTop;
        int right = left + portrait.WinWidth;
        int bottom = top + portrait.WinHeight;
        Fill(new Rect(left, top, right, top + SelectionFrameWidth));
        Fill(new Rect(left, bottom - SelectionFrameWidth, right, bottom));
        Fill(new Rect(left, top, left + SelectionFrameWidth, bottom));
        Fill(new Rect(right - SelectionFrameWidth, top, right, bottom));

        void Fill(Rect edge) => PixelFormats.ColorFillSurfaceDescription(edge, color: s_selectionColor, lockedSurface: surface);
    }

    // Draws the disc of an icon smaller, with smooth edges. The points of the gold star around the disc stay out.
    private void DrawBadge(int icon, int left, int top, LockedSurface surface)
    {
        LibraryImage image = ImageDraw.Required(UI.Graphics.RelationWindow, index: icon);
        DataSurface full = new(image.Width, image.Height, surface.PixelFormatId, palette: null);
        SurfaceLock fullLock = full.Lock();
        if (!fullLock.IsReady)
        {
            return;
        }

        LockedSurface source = fullLock.Surface;
        image.Show(0, 0, lockedSurface: source);
        // Each pixel of the badge is the mean of a grid of points in the icon.
        const int gridSize = 4;
        int greenBits = surface.PixelFormatId == PixelFormat.Rgb565 ? 6 : 5;
        int greenMask = (1 << greenBits) - 1;
        const int fiveBits = 0b1_1111;
        double radius = image.Height / 2.0;
        double centerX = image.Width / 2.0;
        double step = image.Height / (double)(BadgeSize * gridSize);
        Rect clip = surface.ClipRectangle;
        for (int y = Math.Max(0, val2: clip.Top - top); y < Math.Min(BadgeSize, val2: clip.Bottom - top); y++)
        {
            for (int x = Math.Max(0, val2: clip.Left - left); x < Math.Min(BadgeSize, val2: clip.Right - left); x++)
            {
                (int red, int green, int blue, int count) = (0, 0, 0, 0);
                for (int i = 0; i < gridSize * gridSize; i++)
                {
                    double pointX = ((x * gridSize) + (i % gridSize) + 0.5) * step;
                    double pointY = ((y * gridSize) + (i / gridSize) + 0.5) * step;
                    if (Math.Pow(pointX - radius, 2) + Math.Pow(pointY - radius, 2) <= radius * radius)
                    {
                        Add(PixelFormats.Words(Row(source, y: (int)pointY))[(int)(pointX - radius + centerX)]);
                        count++;
                    }
                }

                Span<ushort> row = PixelFormats.Words(Row(surface, y: top + y));
                ushort behind = row[left + x];
                for (int i = count; i < gridSize * gridSize; i++)
                {
                    Add(behind);
                }

                const int pointCount = gridSize * gridSize;
                row[left + x] = (ushort)(((red / pointCount) << (greenBits + 5)) | ((green / pointCount) << 5) | (blue / pointCount));

                void Add(int pixel)
                {
                    red += (pixel >> (greenBits + 5)) & fiveBits;
                    green += (pixel >> 5) & greenMask;
                    blue += pixel & fiveBits;
                }
            }
        }

        _ = full.Unlock();

        static Span<byte> Row(in LockedSurface surface, int y)
            => surface.Data.AsSpan(surface.DataIndex + (y * surface.Pitch), length: surface.Width * 2);
    }
}
