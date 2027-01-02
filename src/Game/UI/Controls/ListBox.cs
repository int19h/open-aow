// Translated from AoWListBox.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// Fields: FItems, FVScrollBar, F11C (the rows shown), FSelected, F124 (set to -1 by SetSize,
// otherwise unused), FOnPreDrawItem, FOnDrawItem, F138 (the width the frame or the scroll bar
// takes at the right), F13C (the scroll bar is visible), FILFrame, FILTextureNormal,
// FILTextureSelected, FItemHeight, FOnDoubleClick, FTextAlign, F15C (the first item shown),
// F160 (0: drawn with the frame and the textures, 1: text only), FILIndexFrame,
// FILIndexTNormal, FILIndexTSelected, FPopupMenu, FDrawItem, FDrawItemRect (the item and its
// rectangle while OnPreDrawItem and OnDrawItem run), F188 (the item under the mouse, -1 for
// none)
public partial class ListBox : Control
{
    private VerticalScrollBar? _verticalScrollBar;

    public int VisibleRows { get; set; }

    private int _selected;

    [Published]
    public event EventHandler<DrawItemEventArgs>? ItemDrawing;
    [Published]
    public event EventHandler<DrawItemEventArgs>? ItemDrawn;
    private int _scrollWidth;

    private InterfaceImageLibrary? _imageLibraryFrame;
    private InterfaceImageLibrary? _imageLibraryTextureNormal;
    private InterfaceImageLibrary? _imageLibraryTextureSelected;

    [Published]
    public event EventHandler? DoubleClicked;

    public int FirstShownItem { get; private set; }

    private int _textOnly;
    private int _imageLibraryIndexFrame;
    private int _imageLibraryIndexTextureNormal;
    private int _imageLibraryIndexTextureSelected;
    private int _drawItem;
    private Rect _drawItemRectangle;

    public int HoverItem { get; set; }

    private readonly ScrollAnchor _scrollAnchor = new();

    // AoWListBox.pas:107
    public ListBox(Component? owner) : this(owner, items: [])
    {
    }

    // A list box whose items carry typed objects passes its own string list.
    protected ListBox(Component? owner, DelphiStringList items) : base(owner)
    {
        Items = items;
        Items.OnChange = OnChangeText;
        VisibleRows = 3;
        ItemHeight = DefaultLineHeight;
    }

    // AoWListBox.pas:124
    // { Validate: a list box needs only its font; without all three image libraries it is drawn as
    //   text only }
    public override void Validate()
    {
        if (FontOrNull is not null)
        {
            if (_imageLibraryFrame is not null)
            {
                _imageLibraryFrame = _imageLibraryFrame.CheckImageLibrary(_imageLibraryIndexFrame, count: 8, sender: this);
            }

            if (_imageLibraryTextureNormal is not null)
            {
                _imageLibraryTextureNormal = _imageLibraryTextureNormal.CheckImageLibrary(_imageLibraryIndexTextureNormal, count: 1, sender: this);
            }

            if (_imageLibraryTextureSelected is not null)
            {
                _imageLibraryTextureSelected = _imageLibraryTextureSelected.CheckImageLibrary(_imageLibraryIndexTextureSelected, count: 1, sender: this);
            }

            _textOnly = _imageLibraryFrame is not null && _imageLibraryTextureNormal is not null && _imageLibraryTextureSelected is not null ? 0 : 1;

            Valid = true;
        }

        base.Validate();
    }

    // AoWListBox.pas:143
    public override void SetSize()
    {
        if (ItemHeight < 1)
        {
            ItemHeight = DefaultLineHeight;
        }

        bool showsEnd = FirstShownItem + VisibleRows >= Items.Count;
        ScrollAnchor.Kept? kept = _scrollAnchor.Find(
            this,
            present: new Rows(FirstShownItem, VisibleCount: VisibleRows, Count: Items.Count),
            isAtEnd: showsEnd && (FirstShownItem > 0 || KeepsEnd || EndsWithNewest),
            firstPlace: new ScrollPlace(FirstShownItem));
        bool isAtEnd = kept?.IsAtEnd ?? (KeepsEnd && showsEnd);
        FirstShownItem = kept?.First.Item ?? FirstShownItem;
        switch (_textOnly)
        {
            case 0:
                LibraryImage topEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.TopEdge);
                LibraryImage bottomEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.BottomEdge);
                if (topEdge.Height + bottomEdge.Height > WinHeight)
                {
                    SetWinHeightWithoutInvalidate(topEdge.Height + bottomEdge.Height);
                }

                LibraryImage leftEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.LeftEdge);
                LibraryImage rightEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.RightEdge);
                if (leftEdge.Width + rightEdge.Width > WinWidth)
                {
                    SetWinWidthWithoutInvalidate(leftEdge.Width + rightEdge.Width);
                }

                VisibleRows = (WinHeight - topEdge.Height - bottomEdge.Height) / ItemHeight;
                _scrollWidth = rightEdge.Width;
                Masked = false;
                break;
            case 1:
                VisibleRows = WinHeight / ItemHeight;
                _scrollWidth = 0;
                Masked = true;
                break;
            default:
                break;
        }

        if (Items.Count < VisibleRows)
        {
            VisibleRows = Items.Count;
        }

        if (VisibleRows < 1)
        {
            VisibleRows = 1;
        }

        if (Items.Count <= _selected)
        {
            _selected = Items.Count - 1;
        }

        if (isAtEnd || Items.Count < FirstShownItem + VisibleRows)
        {
            FirstShownItem = Items.Count - VisibleRows;
        }

        if (FirstShownItem < 0)
        {
            FirstShownItem = 0;
        }
        if (_verticalScrollBar is not null)
        {
            if (_verticalScrollBar.Window != Window)
            {
                _verticalScrollBar.SetWindow(Window);
            }

            _verticalScrollBar.Priority = Priority + 1;
            _verticalScrollBar.SetMin(0);
            int count = Items.Count;
            _verticalScrollBar.SetMax(count - 1);
            _verticalScrollBar.SetPosition(FirstShownItem);
            _verticalScrollBar.SetNumberVisible(VisibleRows);
            if (KeepsEnd || kept is not null)
            {
                // The number of rows from before the change limited the position.
                _verticalScrollBar.SetPosition(FirstShownItem);
            }

            _verticalScrollBar.WinHeight = WinHeight;
            _verticalScrollBar.SetLargeChange(VisibleRows - 1);
            _verticalScrollBar.Visible = Visible;
            if (_verticalScrollBar.VanishWhenFull && Items.Count - 1 < VisibleRows)
            {
                _verticalScrollBar.Visible = false;
            }
            else
            {
                _scrollWidth = _verticalScrollBar.WinWidth;
            }

            _verticalScrollBar.Sized = false;
            _verticalScrollBar.WinLeft = WinLeft + WinWidth - _verticalScrollBar.WinWidth;
            _verticalScrollBar.WinTop = WinTop;
        }

        if (kept is { } place)
        {
            _scrollAnchor.NoteMade(place, made: new Rows(FirstShownItem, VisibleCount: VisibleRows, Count: Items.Count));
        }

        base.SetSize();
    }

    // AoWListBox.pas:386
    // { Update keeps the first item shown in step with the scroll bar }
    public override void Update()
    {
        // New items can wait for SetSize, and until then the bar has the old position.
        if (Visible && _verticalScrollBar is not null && Items.Count > 0 && (Sized || !KeepsEnd))
        {
            if (_verticalScrollBar.Position != FirstShownItem)
            {
                FirstShownItem = _verticalScrollBar.Position;
                int count = Items.Count;
                if (FirstShownItem + VisibleRows > count)
                {
                    FirstShownItem = Items.Count - VisibleRows;
                }

                if (FirstShownItem < 0)
                {
                    FirstShownItem = 0;
                }

                IsDrawn = false;
            }
        }

        base.Update();
    }

    // AoWListBox.pas:241
    public override void SetVisible(bool isVisible)
    {
        base.SetVisible(isVisible);
        _verticalScrollBar?.Visible = Visible;
    }

    // AoWListBox.pas:304
    // { Draw draws the frame and the texture, then the visible items (one more than fit: the loop runs
    //   to F11C, original) clipped to the inside, the selected one on its highlight texture }
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                RaisePreDraw(lockedSurface: lockedSurface);

                base.Font.Color = Color;
                Rect oldClip = lockedSurface.ClipRectangle;
                int x;
                int interiorWidth;
                int y;
                int interiorHeight;
                switch (_textOnly)
                {
                    case 0:
                        SizedRectangle frameRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, WinHeight);
                        // Validate accepts the control, and picks its style, by the libraries that it has.
                        _imageLibraryFrame!.DrawFrame(_imageLibraryIndexFrame, area: frameRectangle, ref lockedSurface);
                        LibraryImage topEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.TopEdge);
                        LibraryImage bottomEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.BottomEdge);
                        LibraryImage leftEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.LeftEdge);
                        SizedRectangle interiorRectangle = new(Window.AbsoluteLeft + WinLeft + leftEdge.Width, Window.AbsoluteTop + WinTop + topEdge.Height, WinWidth - leftEdge.Width - _scrollWidth, WinHeight - topEdge.Height - bottomEdge.Height);
                        _imageLibraryTextureNormal!.DrawTiled(_imageLibraryIndexTextureNormal, area: interiorRectangle, ref lockedSurface);
                        x = Window.AbsoluteLeft + WinLeft + leftEdge.Width;
                        y = Window.AbsoluteTop + WinTop + topEdge.Height;
                        interiorHeight = WinHeight - topEdge.Height - bottomEdge.Height;
                        interiorWidth = WinWidth - leftEdge.Width - _scrollWidth;
                        break;
                    default:
                        x = Window.AbsoluteLeft + WinLeft;
                        y = Window.AbsoluteTop + WinTop;
                        interiorHeight = WinHeight;
                        interiorWidth = WinWidth - _scrollWidth;
                        break;
                }

                if (x + interiorWidth < oldClip.Right)
                {
                    Rect clipRectangle = lockedSurface.ClipRectangle;
                    clipRectangle.Right = x + interiorWidth;
                    lockedSurface.ClipRectangle = clipRectangle;
                }

                if (y + interiorHeight < oldClip.Bottom)
                {
                    Rect bottomClipRectangle = lockedSurface.ClipRectangle;
                    bottomClipRectangle.Bottom = y + interiorHeight;
                    lockedSurface.ClipRectangle = bottomClipRectangle;
                }

                for (int rowIndex = 0, last = VisibleRows; rowIndex <= last; rowIndex++)
                {
                    int count = Items.Count;
                    if (FirstShownItem + rowIndex < count)
                    {
                        _drawItem = FirstShownItem + rowIndex;
                        _drawItemRectangle = new Rect(x, (ItemHeight * rowIndex) + y, x + interiorWidth, ((rowIndex + 1) * ItemHeight) + y);
                        if (_drawItemRectangle.Bottom > lockedSurface.ClipRectangle.Bottom)
                        {
                            _drawItemRectangle.Bottom = lockedSurface.ClipRectangle.Bottom;
                        }

                        if (ItemDrawing is not null)
                        {
                            DrawItemEventArgs e = new()
                            {
                                Rectangle = _drawItemRectangle,
                                Item = _drawItem,
                                Surface = lockedSurface
                            };
                            try
                            {
                                ItemDrawing(this, e);
                            }
                            finally
                            {
                                lockedSurface = e.Surface;
                            }
                        }

                        if (FirstShownItem + rowIndex == _selected)
                        {
                            base.Font.Color = SelectedColor;
                            if (_textOnly == 0)
                            {
                                SizedRectangle frameRectangle = new(x, (ItemHeight * rowIndex) + y, interiorWidth, ItemHeight);
                                _imageLibraryTextureSelected!.DrawTiled(_imageLibraryIndexTextureSelected, area: frameRectangle, ref lockedSurface);
                            }
                        }
                        else
                        {
                            base.Font.Color = Color;
                        }

                        switch (TextAlign)
                        {
                            case TextAlignment.Left:
                                string leftItemText = Items[FirstShownItem + rowIndex];
                                base.Font.SetText(BorderWidth + x, BorderHeight + y + (ItemHeight * rowIndex), text: leftItemText, lockedSurface);
                                break;
                            case TextAlignment.Right:
                                string rightItemForWidth = Items[FirstShownItem + rowIndex];
                                int textWidth = base.Font.GetTextWidth(rightItemForWidth);
                                string rightItemText = Items[FirstShownItem + rowIndex];
                                base.Font.SetText(x + interiorWidth - BorderWidth - textWidth, BorderHeight + y + (ItemHeight * rowIndex), text: rightItemText, lockedSurface);
                                break;
                            case TextAlignment.Center:
                            default:
                                string centerItemForWidth = Items[FirstShownItem + rowIndex];
                                int fontTextWidth = base.Font.GetTextWidth(centerItemForWidth);
                                string centerItemText = Items[FirstShownItem + rowIndex];
                                base.Font.SetText(x + (interiorWidth / 2) - (fontTextWidth / 2), BorderHeight + y + (ItemHeight * rowIndex), text: centerItemText, lockedSurface);
                                break;
                        }

                        if (ItemDrawn is not null)
                        {
                            DrawItemEventArgs e = new()
                            {
                                Rectangle = _drawItemRectangle,
                                Item = _drawItem,
                                Surface = lockedSurface
                            };
                            try
                            {
                                ItemDrawn(this, e);
                            }
                            finally
                            {
                                lockedSurface = e.Surface;
                            }
                        }
                    }
                }

                lockedSurface.ClipRectangle = oldClip;
                _scrollAnchor.NoteDrawn(this);
                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(ListBox)))
            {
                throw;
            }
        }
    }

    // AoWListBox.pas:404
    // { CheckMouseDown selects the item under the mouse unless the owner already handled the click;
    //   a double click calls OnDoubleClick, the right button opens the popup menu at the mouse, moved
    //   back inside the window manager when it would stick out }
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        // A list box lies in its owner.
        if (!OwnerComponent!.Handled && x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth - _scrollWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            int itemIndex;
            if (_textOnly == 0)
            {
                LibraryImage topEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.TopEdge);
                itemIndex = ((y - Window.AbsoluteTop - WinTop - topEdge.Height) / ItemHeight) + FirstShownItem;
            }
            else
            {
                itemIndex = ((y - Window.AbsoluteTop - WinTop) / ItemHeight) + FirstShownItem;
            }

            if (Items.Count > itemIndex)
            {
                if (itemIndex != _selected)
                {
                    _selected = itemIndex;
                    IsDrawn = false;
                    RaiseChange();
                }

                if (button == MouseButton.Left && (ShiftStates.Double & shift) == ShiftStates.Double && DoubleClicked is not null)
                {
                    DoubleClicked(this, e: EventArgs.Empty);
                }

                if (_selected > -1 && button == MouseButton.Right && PopupMenu is not null)
                {
                    PopupMenu.SetPopupOwner(this);
                    PopupMenu.WinLeft = x;
                    PopupMenu.WinTop = y;
                    if (PopupMenu.WindowManagerOrNull is not null)
                    {
                        if (PopupMenu.IsHidden)
                        {
                            if (PopupMenu.MenuLeft + PopupMenu.WinWidth > PopupMenu.WindowManager.WinWidth)
                            {
                                PopupMenu.WinLeft = x - PopupMenu.WinWidth;
                            }

                            if (PopupMenu.MenuTop + PopupMenu.WinHeight > PopupMenu.WindowManager.WinHeight)
                            {
                                PopupMenu.WinTop = y - PopupMenu.WinHeight;
                            }
                        }
                        else
                        {
                            if (PopupMenu.WinLeft + PopupMenu.WinWidth > PopupMenu.WindowManager.WinWidth)
                            {
                                PopupMenu.WinLeft = x - PopupMenu.WinWidth;
                            }

                            if (PopupMenu.WinTop + PopupMenu.WinHeight > PopupMenu.WindowManager.WinHeight)
                            {
                                PopupMenu.WinTop = y - PopupMenu.WinHeight;
                            }
                        }
                    }

                    PopupMenu.Visible = true;
                }
            }

            RaiseMouseDown(button, shift, x, y);
        }
    }

    // AoWListBox.pas:460
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth - _scrollWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            RaiseMouseUp(button, shift, x, y);
        }
    }

    // AoWListBox.pas:475
    // { CheckMouseMove tracks the item under the mouse }
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        base.CheckMouseMove(shift, x, y);
        Handled = false;
        if (x < Window.AbsoluteLeft + WinLeft || x > Window.AbsoluteLeft + WinLeft + WinWidth - _scrollWidth - 1 || y < Window.AbsoluteTop + WinTop || y > Window.AbsoluteTop + WinTop + WinHeight - 1)
        {
            HoverItem = -1;
        }
        else
        {
            Handled = true;
            if (_textOnly == 0)
            {
                LibraryImage topEdge = ImageDraw.Required(_imageLibraryFrame, index: _imageLibraryIndexFrame + FramePiece.TopEdge);
                HoverItem = ((y - Window.AbsoluteTop - WinTop - topEdge.Height) / ItemHeight) + FirstShownItem;
            }
            else
            {
                HoverItem = ((y - Window.AbsoluteTop - WinTop) / ItemHeight) + FirstShownItem;
            }

            RaiseMouseMove(shift, x, y);
        }
    }

    // AoWListBox.pas:497
    public override byte CheckKeyPress(byte key)
    {
        Handled = false;
        return key;
    }

    // AoWListBox.pas:284
    public virtual void SetImageLibraryTextureNormal(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != _imageLibraryTextureNormal)
        {
            Valid = false;
            _imageLibraryTextureNormal = imageLibrary;
        }
    }

    // AoWListBox.pas:293
    public virtual void SetImageLibraryTextureSelected(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != _imageLibraryTextureSelected)
        {
            Valid = false;
            _imageLibraryTextureSelected = imageLibrary;
        }
    }

    // AoWListBox.pas:208
    public void SetIndex(int index)
    {
        if (index >= Items.Count)
        {
            index = Items.Count - 1;
        }

        if (index != _selected)
        {
            _selected = index;
            IsDrawn = false;
        }
    }

    // AoWListBox.pas:219
    public void SetListOffset(int listOffset)
    {
        if (listOffset >= Items.Count)
        {
            listOffset = Items.Count - 1;
        }

        if (listOffset < 0)
        {
            listOffset = 0;
        }

        if (listOffset != FirstShownItem)
        {
            FirstShownItem = listOffset;
            IsDrawn = false;
        }
    }

    // AoWListBox.pas:232
    public void SetVerticalScrollBar(VerticalScrollBar? verticalScrollBar)
    {
        _verticalScrollBar = verticalScrollBar;
        verticalScrollBar?.Priority = Priority;

        Priority = Priority;
        Sized = false;
    }

    // AoWListBox.pas:248
    public void SetImageLibraryIndexFrame(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexFrame)
        {
            _imageLibraryIndexFrame = imageIndex;
            Valid = false;
        }
    }

    // AoWListBox.pas:257
    public void SetImageLibraryIndexTextureNormal(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexTextureNormal)
        {
            _imageLibraryIndexTextureNormal = imageIndex;
            Valid = false;
        }
    }

    // AoWListBox.pas:266
    public void SetImageLibraryIndexTextureSelected(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexTextureSelected)
        {
            _imageLibraryIndexTextureSelected = imageIndex;
            Valid = false;
        }
    }

    public int ListOffset { get => FirstShownItem; set => SetListOffset(value); }

    /// <summary>A list that shows its last item still shows it with another height. A list that is scrolled back keeps its place.</summary>
    public bool KeepsEnd { get; set; }

    /// <summary>The last item is the newest, so a list that shows all its items is at its end. Another list is at its start then.</summary>
    public bool EndsWithNewest { get; set; }

    [Published]
    public DelphiStringList Items { get; }

    [Published]
    public VerticalScrollBar? VerticalScrollBar { get => _verticalScrollBar; set => SetVerticalScrollBar(value); }

    internal void SetVerticalScrollBarWithoutLayout(VerticalScrollBar verticalScrollBar) => _verticalScrollBar = verticalScrollBar;

    [Published]
    public int Selected { get => _selected; set => SetIndex(value); }

    [Published]
    public virtual InterfaceImageLibrary? ImageLibraryFrame
    {
        get => _imageLibraryFrame;
        set
        {
            if (value != _imageLibraryFrame)
            {
                Valid = false;
                _imageLibraryFrame = value;
            }
        }
    }

    [Published]
    public InterfaceImageLibrary? ImageLibraryTextureNormal { get => _imageLibraryTextureNormal; set => SetImageLibraryTextureNormal(value); }

    [Published]
    public InterfaceImageLibrary? ImageLibraryTextureSelected { get => _imageLibraryTextureSelected; set => SetImageLibraryTextureSelected(value); }

    [Published]
    public int ImageLibraryIndexFrame { get => _imageLibraryIndexFrame; set => SetImageLibraryIndexFrame(value); }

    [Published]
    public int ImageLibraryIndexTNormal { get => _imageLibraryIndexTextureNormal; set => SetImageLibraryIndexTextureNormal(value); }

    [Published]
    public int ImageLibraryIndexTSelected { get => _imageLibraryIndexTextureSelected; set => SetImageLibraryIndexTextureSelected(value); }

    [Published]
    public int ItemHeight { get; set; }

    [Published]
    public Menu? PopupMenu { get; set; }

    [Published]
    public TextAlignment TextAlign { get; set; }
}
