using System.Globalization;
using Aow.Game.Layout;
using Aow.Game.Seats;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Graphics;

namespace Aow.Game.UI.Dialogs;

/// <summary>
/// The panel to watch a seat that another program plays (deviations.md section 363): what the game waits for, the
/// reason of the reply, each order with its state, and the buttons. The original has no such panel, so no layout
/// module belongs to it. It exists only while the option is on.
/// </summary>
public sealed class SeatPanel : UIModule
{
    private const int PanelWidth = 240;
    private const int PanelHeight = 236;
    private const int ButtonWidth = 105;
    private const int ButtonLeft = 10;
    private const int ButtonRowHeight = 30;
    private const int TitleHeight = 20;
    private const int ScrollBarWidth = 17;

    private readonly LayoutSession _session;
    private readonly Memo _memo;
    private SeatPlay? _play;

    public SeatPanel(UIContext ui, LayoutSession session) : base(ui)
    {
        _session = session;
        Window = CreateWindow();
        _memo = CreateMemo();
        CreateTitle();
        CreateButton(SeatText.StepButton, column: 0, row: 1, click: static play => play.Step());
        CreateButton(SeatText.PauseButton, column: 1, row: 1, click: static play => play.Pause());
        CreateButton(SeatText.ResumeButton, column: 0, row: 0, click: static play => play.Resume());
        CreateButton(SeatText.TakeOverButton, column: 1, row: 0, click: static play => play.TakeOver());
    }

    public Window Window { get; }

    /// <summary>The lines of the panel, one for each fact.</summary>
    public IReadOnlyList<string> Lines { get; private set; } = [];

    /// <summary>Shows the play of a map, or hides the panel without one.</summary>
    public void Watch(SeatPlay? play)
    {
        _play?.Changed -= PlayChanged;
        _play = play;
        _play?.Changed += PlayChanged;
        Window.Visible = play is not null;
        ShowPlay();
    }

    /// <summary>Opens the panel again after another window of the game hid it.</summary>
    public void KeepOpen()
    {
        if (_play is not null && !Window.Visible && !UI.General.WindowsHidden)
        {
            Window.Visible = true;
        }
    }

    public override void Dispose()
    {
        _play?.Changed -= PlayChanged;
        _play = null;
        base.Dispose();
    }

    /// <summary>The text of a play for the player.</summary>
    public static IReadOnlyList<string> Describe(SeatPlay play)
    {
        List<string> lines = [play.StageText];
        if (play.RefusedReply is { } refusal)
        {
            lines.Add(refusal);
        }

        if (play.LastReply is not { } reply)
        {
            return [.. lines, SeatText.NoOrders];
        }

        lines.Add(reply.IsDefault ? reply.Why : Text(SeatText.ReasonLine, reply.Why));
        for (int i = 0; i < reply.Orders.Count; i++)
        {
            SeatReceipt receipt = reply.Orders[i].Receipt();
            string state = SeatText.StateName(receipt.State);
            lines.Add(receipt.Reason is { } reason ? Text(SeatText.OrderLineWithReason, i + 1, receipt.Order, state, reason) : Text(SeatText.OrderLine, i + 1, receipt.Order, state));
        }

        return lines;
    }

    private static string Text(string format, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, format, args: arguments);

    private void PlayChanged(object? sender, EventArgs e) => ShowPlay();

    private void ShowPlay()
    {
        Lines = _play is null ? [] : [.. Describe(_play).Select(SeatText.Readable)];
        _memo.Items.Clear();
        foreach (string line in Lines)
        {
            _ = _memo.Items.Add(line);
        }

        _memo.Sized = false;
    }

    private Window CreateWindow()
    {
        Window window = new(this);
        _session.BeginRead(window);
        window.Name = "SeatWin";
        window.Visible = false;
        window.Priority = 10;
        Place(window, left: 4, top: 4, PanelWidth, PanelHeight);
        window.Masked = false;
        window.BorderWidth = 4;
        window.BorderHeight = 4;
        window.DoubleBuffered = true;
        window.MaskColor = Color.Black;
        window.ImageLibraryIndexFrame = 0;
        window.ImageLibraryIndexTexture = 2;
        window.DragHeight = TitleHeight;
        window.Draggable = true;
        window.Resizable = false;
        window.UseManagerBorders = true;
        window.Modal = false;
        window.Dockable = false;
        _session.EndRead(window);
        window.Loaded();
        window.WindowManager = UI.General.Manager;
        window.ImageLibraryFrame = UI.Graphics.GenericFrames;
        window.ImageLibraryTexture = UI.Graphics.GenericTextures;
        return window;
    }

    private void CreateTitle()
    {
        Label title = new(this);
        _session.BeginRead(title);
        title.Name = "SeatTitle";
        Place(title, left: ButtonLeft, top: 4, 0, 0);
        title.CaptureInput = false;
        title.Masked = true;
        title.Text = SeatText.PanelTitle;
        title.TextColor = Color.Black;
        _session.EndRead(title);
        title.Window = Window;
        title.Loaded();
        title.Font = UI.Fonts.Age10;
    }

    private Memo CreateMemo()
    {
        int height = PanelHeight - TitleHeight - (2 * ButtonRowHeight) - 10;
        int width = PanelWidth - (2 * ButtonLeft);
        VerticalScrollBar scrollBar = new(this);
        _session.BeginRead(scrollBar);
        scrollBar.Name = "SeatMemoSB";
        scrollBar.Visible = false;
        Place(scrollBar, left: PanelWidth - ButtonLeft - ScrollBarWidth, top: TitleHeight + 4, ScrollBarWidth, height);
        scrollBar.CaptureInput = true;
        scrollBar.Min = 0;
        scrollBar.Max = 2;
        scrollBar.SmallChange = 1;
        scrollBar.LargeChange = 4;
        scrollBar.NumberVisible = 2;
        scrollBar.VanishWhenFull = true;
        scrollBar.ImageLibraryIndexIncrementUp = 96;
        scrollBar.ImageLibraryIndexIncrementDown = 97;
        scrollBar.ImageLibraryIndexDecrementUp = 94;
        scrollBar.ImageLibraryIndexDecrementDown = 95;
        scrollBar.ImageLibraryIndexBack = 101;
        scrollBar.ThumbImageIndex = 98;
        _session.EndRead(scrollBar);
        scrollBar.Window = Window;
        scrollBar.Loaded();
        scrollBar.ImageLibraryImageIncrement = UI.Graphics.GenericScrollBars;
        scrollBar.ImageLibraryImageDecrement = UI.Graphics.GenericScrollBars;
        scrollBar.ImageLibraryTileBack = UI.Graphics.GenericScrollBars;
        scrollBar.ThumbStrip = UI.Graphics.GenericScrollBars;

        Memo memo = new(this);
        _session.BeginRead(memo);
        memo.Name = "SeatMemo";
        Place(memo, left: ButtonLeft, top: TitleHeight + 4, width, height);
        memo.CaptureInput = false;
        memo.Masked = true;
        memo.TextColor = Color.Black;
        memo.CursorChar = 0;
        memo.Editable = false;
        memo.ItemHeight = 15;
        memo.TextAlign = TextAlignment.Left;
        _session.EndRead(memo);
        memo.Window = Window;
        memo.VerticalScrollBar = scrollBar;
        memo.Loaded();
        memo.Font = UI.Fonts.Age8;
        return memo;
    }

    // Row 0 is the lowest one.
    private void CreateButton(string text, int column, int row, Action<SeatPlay> click)
    {
        Button button = new(this);
        _session.BeginRead(button);
        button.Name = $"Seat{column}{row}Btn";
        Place(button, left: ButtonLeft + (column * (ButtonWidth + 10)), top: PanelHeight - ((row + 1) * ButtonRowHeight) - 2, ButtonWidth, 0);
        button.CaptureInput = true;
        button.Masked = false;
        button.BorderHeight = 8;
        button.BorderHeightSelected = 9;
        button.ImageLibraryIndexDown = 22;
        button.ImageLibraryIndexLit = 25;
        button.ImageLibraryIndexUp = 19;
        button.Text = text;
        button.TextColor = Color.Black;
        button.TextSelectedColor = Color.White;
        button.Clicked += (_, _) =>
        {
            UI.General.PlayButtonSound(ButtonSound.Click);
            if (_play is not null)
            {
                click(_play);
            }
        };
        _session.EndRead(button);
        button.Window = Window;
        button.Loaded();
        button.Font = UI.Fonts.Age10;
        button.ImageLibraryButton = UI.Graphics.GenericButtons;
    }

    private static void Place(UIComponent component, int left, int top, int width, int height)
    {
        component.WinLeft = left;
        component.WinTop = top;
        if (width > 0)
        {
            component.WinWidth = width;
        }

        if (height > 0)
        {
            component.WinHeight = height;
        }
    }
}
