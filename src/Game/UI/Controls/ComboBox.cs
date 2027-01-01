// Translated from AoWComboBox.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;

using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// { The AoWComboBox unit of aowInt.dpl: TAOWComboBox, a drop-down list. Closed, it shows the
//   selected item in an edit field; a click opens the list below the field (at PriorityOpened, with
//   a vertical scroll bar when one is attached), a click on an item selects it and closes the list. }
// Fields: F114 (the mouse button went down on the field), FOpen (the list is shown), FItems,
// FVScrollBar, F124 (the rows the open list shows), FNumberVisible, F12C (the first item
// shown), FListBorderWidth, FListBorderHeight, FSelected, F13C (the item under the mouse, -1
// for none), FPriorityOpened, F144 (the priority before the list was opened), FOnDrawItem, F150
// (the width the scroll bar takes from the list), F154 (the scroll bar is visible), FILEdit,
// _imageLibraryFrame, _imageLibraryTextureNormal, _imageLibraryTextureSelected, _itemHeight, OnOpen, OnClose, _ileIndex,
// FILFIndex, FILTnIndex, FILTsIndex, FDrawItem, FDrawItemRect (the item and its rectangle while
// OnDrawItem runs)
public sealed partial class ComboBox : Control
{

    private bool _open;
    private VerticalScrollBar? _verticalScrollBar;
    private int _openListRows;
    private bool _opensUpwards;
    private int _firstShownItem;
    private int _selected;
    private int _hoverItem;
    private int _priorityBeforeOpen;
    [Published]
    public event EventHandler? ItemDrawn;
    private int _scrollBarWidth;

    private InterfaceImageLibrary? _imageLibraryEdit;
    private InterfaceImageLibrary? _imageLibraryFrame;
    private InterfaceImageLibrary? _imageLibraryTextureNormal;
    private InterfaceImageLibrary? _imageLibraryTextureSelected;

    [Published]
    public event EventHandler? Opened;
    [Published]
    public event EventHandler? Closed;

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private int _imageLibraryIndexTextureNormal;
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private int _imageLibraryIndexTextureSelected;

    // AoWComboBox.pas:114
    public ComboBox(Component owner) : base(owner)
    {
        Items = new DelphiStringList
        {
            OnChange = OnChangeText
        };
        _hoverItem = -1;
    }

    // AoWComboBox.pas:128
    public override void Validate()
    {
        if (_imageLibraryEdit is not null)
        {
            _imageLibraryEdit = _imageLibraryEdit.CheckImageLibrary(ILEIndex, count: 3, sender: this);
        }

        if (_imageLibraryFrame is not null)
        {
            _imageLibraryFrame = _imageLibraryFrame.CheckImageLibrary(ILFIndex, count: 8, sender: this);
        }

        if (_imageLibraryTextureNormal is not null)
        {
            _imageLibraryTextureNormal = _imageLibraryTextureNormal.CheckImageLibrary(_imageLibraryIndexTextureNormal, count: 1, sender: this);
        }

        if (_imageLibraryTextureSelected is not null)
        {
            _imageLibraryTextureSelected = _imageLibraryTextureSelected.CheckImageLibrary(_imageLibraryIndexTextureSelected, count: 1, sender: this);
        }

        if (FontOrNull is not null && _imageLibraryEdit is not null && _imageLibraryFrame is not null && _imageLibraryTextureNormal is not null && _imageLibraryTextureSelected is not null)
        {
            Valid = true;
        }

        base.Validate();
    }

    // AoWComboBox.pas:146
    // { SetSize closes the list and sets up the scroll bar. The scroll bar's range and page are one
    //   item short of the open list's, and its top is taken from the first edit image (original) }
    public override void SetSize()
    {
        FoldList();
        LibraryImage editFace = ImageDraw.Required(_imageLibraryEdit, index: ILEIndex);
        LibraryImage editCap = ImageDraw.Required(_imageLibraryEdit, index: ILEIndex + 2);
        if (editFace.Width + editCap.Width > WinWidth)
        {
            SetWinWidthWithoutInvalidate(editFace.Width + editCap.Width);
        }

        _openListRows = NumberVisible;
        int count = Items.Count;
        if (_openListRows > count)
        {
            _openListRows = Items.Count;
        }

        if (Items.Count <= _selected)
        {
            _selected = Items.Count - 1;
        }

        SetWinHeightWithoutInvalidate(ImageDraw.Required(_imageLibraryEdit, index: ILEIndex).Height);
        if (_verticalScrollBar is not null)
        {
            if (_verticalScrollBar.Window != Window)
            {
                _verticalScrollBar.SetWindow(Window);
            }

            _verticalScrollBar.Priority = Priority + 1;
            _verticalScrollBar.SetMin(0);
            int itemCount = Items.Count;
            _verticalScrollBar.SetMax(itemCount - 2);
            _verticalScrollBar.SetPosition(_firstShownItem);
            _verticalScrollBar.SetNumberVisible(_openListRows - 1);
            LibraryImage frameBottom = ImageDraw.Required(_imageLibraryFrame, index: ILFIndex + FramePiece.BottomEdge);
            _verticalScrollBar.WinHeight = frameBottom.Height + (ItemHeight * _openListRows) + BorderHeight;
            _verticalScrollBar.SetLargeChange(_openListRows - 1);
            _verticalScrollBar.Visible = _open;
            if (_verticalScrollBar.VanishWhenFull && Items.Count - 1 < _openListRows)
            {
                _verticalScrollBar.Visible = false;
            }

            _verticalScrollBar.Sized = false;
            _verticalScrollBar.WinLeft = WinLeft + WinWidth - _verticalScrollBar.WinWidth;
            LibraryImage editSlot = ImageDraw.Required(_imageLibraryEdit, index: 0);
            _verticalScrollBar.WinTop = editSlot.Height + WinTop;
        }

        base.SetSize();
    }

    // AoWComboBox.pas:356
    // { Update keeps the first item shown in step with the scroll bar }
    public override void Update()
    {
        ReturnToLayoutPriority();
        base.Update();
        if (Visible)
        {
            Redraw = _open;
            if (_verticalScrollBar is not null && Items.Count > 0)
            {
                if (_verticalScrollBar.Position != _firstShownItem)
                {
                    _firstShownItem = _verticalScrollBar.Position;
                    int count = Items.Count;
                    if (_firstShownItem + _openListRows > count)
                    {
                        _firstShownItem = Items.Count - _openListRows;
                    }

                    IsDrawn = false;
                }
            }
        }
    }

    // AoWComboBox.pas:204
    public override void SetVisible(bool isVisible)
    {
        base.SetVisible(isVisible);
        if (_open && _verticalScrollBar is not null)
        {
            _verticalScrollBar.Visible = Visible;
        }
    }

    // AoWComboBox.pas:286
    // { Draw draws the edit field with the selected item and, when the list is open, the frame, the
    //   texture of the list, the highlight of the item under the mouse and the items, clipped short of
    //   the scroll bar; OnDrawItem is called for every item with FDrawItem and FDrawItemRect set }
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                RaisePreDraw(lockedSurface: lockedSurface);

                Font.Color = Color;
                Rect oldClip = lockedSurface.ClipRectangle;
                int fieldTop = AbsoluteFieldTop;
                SizedRectangle fieldRectangle = new(Window.AbsoluteLeft + WinLeft, fieldTop, WinWidth, Window.AbsoluteTop + WinTop + WinHeight - fieldTop);
                // Validate accepts the control, and picks its style, by the libraries that it has.
                _imageLibraryEdit!.DrawHorizontalStrip(ILEIndex, area: fieldRectangle, ref lockedSurface);
                if (_selected > -1 && Items.Count > _selected)
                {
                    string selectedText = Items[_selected];
                    Font.SetText(Window.AbsoluteLeft + WinLeft + BorderWidth, fieldTop + BorderHeight, text: selectedText, lockedSurface);
                }

                lockedSurface.ClipRectangle = oldClip;
                if (_open)
                {
                    LibraryImage frameTop = ImageDraw.Required(_imageLibraryFrame, index: ILFIndex + FramePiece.TopEdge);
                    LibraryImage frameBottom = ImageDraw.Required(_imageLibraryFrame, index: ILFIndex + FramePiece.BottomEdge);
                    int listTop = AbsoluteListTop;
                    LibraryImage frameLeft = ImageDraw.Required(_imageLibraryFrame, index: ILFIndex + FramePiece.LeftEdge);
                    LibraryImage frameRight = ImageDraw.Required(_imageLibraryFrame, index: ILFIndex + FramePiece.RightEdge);
                    SizedRectangle listFrame = new(Window.AbsoluteLeft + WinLeft, listTop, WinWidth, frameTop.Height + frameBottom.Height + (ItemHeight * _openListRows) + ListBorderHeight);
                    _imageLibraryFrame!.DrawFrame(ILFIndex, area: listFrame, ref lockedSurface);
                    SizedRectangle listInterior = new(Window.AbsoluteLeft + WinLeft + frameLeft.Width, listTop + frameTop.Height, WinWidth - frameLeft.Width - frameRight.Width, (ItemHeight * _openListRows) + ListBorderHeight);
                    _imageLibraryTextureNormal!.DrawTiled(_imageLibraryIndexTextureNormal, area: listInterior, ref lockedSurface);
                    if (_hoverItem >= _firstShownItem && _hoverItem < _openListRows + _firstShownItem)
                    {
                        SizedRectangle hoverRow = new(Window.AbsoluteLeft + WinLeft + frameLeft.Width, listTop + frameTop.Height + ((_hoverItem - _firstShownItem) * ItemHeight), WinWidth - frameLeft.Width - frameRight.Width, ItemHeight);
                        _imageLibraryTextureSelected!.DrawTiled(_imageLibraryIndexTextureSelected, area: hoverRow, ref lockedSurface);
                    }

                    if (Window.AbsoluteLeft + WinLeft + WinWidth - _scrollBarWidth < oldClip.Right)
                    {
                        Rect clipRectangle = lockedSurface.ClipRectangle;
                        clipRectangle.Right = Window.AbsoluteLeft + WinLeft + WinWidth - _scrollBarWidth;
                        lockedSurface.ClipRectangle = clipRectangle;
                    }

                    for (int rowIndex = 0, last = _openListRows - 1; rowIndex <= last; rowIndex++)
                    {
                        if (rowIndex < Items.Count)
                        {
                            if (_firstShownItem + rowIndex == _hoverItem)
                            {
                                Font.Color = SelectedColor;
                            }

                            string itemText = Items[_firstShownItem + rowIndex];
                            Font.SetText(Window.AbsoluteLeft + WinLeft + ListBorderWidth, listTop + frameTop.Height + ListBorderHeight + (ItemHeight * rowIndex), text: itemText, lockedSurface);
                            if (_firstShownItem + rowIndex == _hoverItem)
                            {
                                Font.Color = Color;
                            }
                            // The original reads the pictures here for the rectangle of the item, which nothing uses in the port.
                            // A read can load a picture, so the reads stay.
                            _ = _imageLibraryEdit[ILEIndex + 1];
                            _ = _imageLibraryFrame[ILFIndex + FramePiece.TopEdge];
                            _ = _imageLibraryEdit[ILEIndex + 1];
                            _ = _imageLibraryFrame[ILFIndex + FramePiece.TopEdge];
                            _ = _imageLibraryFrame[ILFIndex + FramePiece.LeftEdge];
                            _ = _imageLibraryFrame[ILFIndex + FramePiece.LeftEdge];
                            ItemDrawn?.Invoke(this, e: EventArgs.Empty);
                        }
                    }

                    lockedSurface.ClipRectangle = oldClip;
                }

                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(ComboBox)))
            {
                throw;
            }
        }
    }

    // AoWComboBox.pas:375
    // { CheckMouseDown opens or closes the list with a click on the edit field and closes it with a
    //   click outside the control }
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        bool isOverField = x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > AbsoluteFieldTop - 1;
        if (isOverField)
        {
            LibraryImage editFace = ImageDraw.Required(_imageLibraryEdit, index: ILEIndex);
            isOverField = y < AbsoluteFieldTop + editFace.Height;
        }

        if (isOverField)
        {
            Handled = true;
            if (button == MouseButton.Left)
            {
                IsMouseDown = true;
                if (Valid && Visible)
                {
                    if (_open)
                    {
                        if (_priorityBeforeOpen != Priority)
                        {
                            Priority = _priorityBeforeOpen;
                        }

                        FoldList();
                        _verticalScrollBar?.Visible = false;

                        Closed?.Invoke(this, e: EventArgs.Empty);
                    }
                    else
                    {
                        _priorityBeforeOpen = Priority;
                        if (PriorityOpened != Priority)
                        {
                            Priority = PriorityOpened;
                        }

                        _open = true;
                        if (Items.Count < _openListRows)
                        {
                            _openListRows = Items.Count;
                        }

                        LibraryImage editFace = ImageDraw.Required(_imageLibraryEdit, index: ILEIndex);
                        LibraryImage frameTop = ImageDraw.Required(_imageLibraryFrame, index: ILFIndex + FramePiece.TopEdge);
                        LibraryImage frameBottom = ImageDraw.Required(_imageLibraryFrame, index: ILFIndex + FramePiece.BottomEdge);
                        UnfoldList(editFace.Height, listHeight: ListBorderHeight + (ItemHeight * _openListRows) + frameTop.Height + frameBottom.Height);
                        if (Items.Count < _firstShownItem + _openListRows)
                        {
                            _firstShownItem = Items.Count - _openListRows;
                        }

                        IsDrawn = false;
                        _scrollBarWidth = ImageDraw.Required(_imageLibraryFrame, index: ILFIndex + FramePiece.RightEdge).Width;
                        if (_verticalScrollBar is not null && _openListRows > 0)
                        {
                            if (Priority + 1 != _verticalScrollBar.Priority)
                            {
                                _verticalScrollBar.Priority = Priority + 1;
                            }

                            _verticalScrollBar.SetMin(0);
                            int count = Items.Count;
                            _verticalScrollBar.SetMax(count - 1);
                            _verticalScrollBar.SetPosition(_firstShownItem);
                            _verticalScrollBar.SetNumberVisible(_openListRows);
                            _verticalScrollBar.WinHeight = frameBottom.Height + (ItemHeight * _openListRows) + BorderHeight;
                            _verticalScrollBar.Visible = true;
                            if (_verticalScrollBar.VanishWhenFull && Items.Count - 1 < _openListRows)
                            {
                                _verticalScrollBar.Visible = false;
                            }
                            else
                            {
                                _scrollBarWidth = _verticalScrollBar.WinWidth;
                            }
                            _verticalScrollBar.Sized = false;
                            _verticalScrollBar.WinLeft = WinLeft + WinWidth - _verticalScrollBar.WinWidth;
                            _verticalScrollBar.WinTop = _opensUpwards ? WinTop : editFace.Height + WinTop;
                            _verticalScrollBar.IsDrawn = false;
                        }

                        Opened?.Invoke(this, e: EventArgs.Empty);
                    }
                }
                else
                {
                    if (_open)
                    {
                        if (_priorityBeforeOpen != Priority)
                        {
                            Priority = _priorityBeforeOpen;
                        }

                        FoldList();
                        _verticalScrollBar?.Visible = false;

                        Closed?.Invoke(this, e: EventArgs.Empty);
                    }
                }
            }

            RaiseMouseDown(button, shift, x, y);
        }
        else
        {
            if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
            {
                Handled = true;
            }
            else
            {
                if (_open)
                {
                    if (_priorityBeforeOpen != Priority)
                    {
                        Priority = _priorityBeforeOpen;
                    }

                    FoldList();
                    _verticalScrollBar?.Visible = false;

                    Closed?.Invoke(this, e: EventArgs.Empty);
                }
            }
        }
    }

    // AoWComboBox.pas:476
    // { CheckMouseUp selects the item under the mouse in the open list and closes the list }
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        IsMouseDown = false;
        Redraw = false;
        bool isOverField = x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > AbsoluteFieldTop - 1;
        if (isOverField)
        {
            LibraryImage editFace = ImageDraw.Required(_imageLibraryEdit, index: ILEIndex);
            isOverField = y < AbsoluteFieldTop + editFace.Height;
        }

        if (isOverField)
        {
            Handled = true;
            RaiseMouseUp(button, shift, x, y);
        }
        else
        {
            if (button == MouseButton.Left && Valid && Visible && _open)
            {
                bool isAtOrBelowList = x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth;
                if (isAtOrBelowList)
                {
                    isAtOrBelowList = y > AbsoluteListTop - 1;
                }

                if (isAtOrBelowList && y < Window.AbsoluteTop + WinTop + WinHeight)
                {
                    if (x < Window.AbsoluteLeft + WinLeft + WinWidth - _scrollBarWidth)
                    {
                        int itemIndex = ((y - AbsoluteListTop - BorderHeight) / ItemHeight) + _firstShownItem;
                        if (itemIndex < Items.Count)
                        {
                            _selected = itemIndex;
                        }

                        FoldList();
                        Redraw = false;
                        _verticalScrollBar?.Visible = false;

                        Handled = true;
                        RaiseChange();

                        Closed?.Invoke(this, e: EventArgs.Empty);
                    }
                }
                else
                {
                    FoldList();
                    Redraw = false;
                    _verticalScrollBar?.Visible = false;

                    Closed?.Invoke(this, e: EventArgs.Empty);
                }
            }
        }
    }

    // AoWComboBox.pas:530
    // { CheckMouseMove tracks the item under the mouse in the open list }
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        base.CheckMouseMove(shift, x, y);
        Handled = false;
        int oldItem = _hoverItem;
        _hoverItem = -1;
        if (x >= Window.AbsoluteLeft + WinLeft && x < Window.AbsoluteLeft + WinLeft + WinWidth - _scrollBarWidth && y >= Window.AbsoluteTop + WinTop && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            if (_open)
            {
                bool isOverListRow = y >= AbsoluteListTop + BorderHeight;
                if (isOverListRow)
                {
                    isOverListRow = y < AbsoluteListTop + BorderHeight + (ItemHeight * _openListRows);
                }

                if (isOverListRow)
                {
                    _hoverItem = ((y - AbsoluteListTop - BorderHeight) / ItemHeight) + _firstShownItem;
                }
            }

            RaiseMouseMove(shift, x, y);
        }

        if (_open && oldItem != _hoverItem)
        {
            IsDrawn = false;
            _verticalScrollBar?.IsDrawn = false;
        }
    }

    // AoWComboBox.pas:247
    public void SetImageLibraryTextureNormal(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != _imageLibraryTextureNormal)
        {
            Valid = false;
            _imageLibraryTextureNormal = imageLibrary;
        }
    }

    // AoWComboBox.pas:265
    public void SetImageLibraryTextureSelected(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != _imageLibraryTextureSelected)
        {
            Valid = false;
            _imageLibraryTextureSelected = imageLibrary;
        }
    }

    // AoWComboBox.pas:179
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

    // AoWComboBox.pas:196
    public void SetVerticalScrollBar(VerticalScrollBar? verticalScrollBar)
    {
        _verticalScrollBar = verticalScrollBar;
        verticalScrollBar?.Priority = Priority;

        Sized = false;
    }

    [Published]
    public DelphiStringList Items { get; }

    [Published]
    public int ListBorderWidth { get; set; }

    [Published]
    public int ListBorderHeight { get; set; }

    [Published]
    public VerticalScrollBar? VerticalScrollBar { get => _verticalScrollBar; set => SetVerticalScrollBar(value); }

    [Published]
    public int NumberVisible { get; set; }

    [Published]
    public int Selected { get => _selected; set => SetIndex(value); }

    [Published]
    public int PriorityOpened { get; set; }

    [Published]
    public InterfaceImageLibrary? ImageLibraryEdit
    {
        get => _imageLibraryEdit;
        set
        {
            if (value != _imageLibraryEdit)
            {
                Valid = false;
                _imageLibraryEdit = value;
            }
        }
    }

    [Published]
    public int ILEIndex
    {
        get;
        set
        {
            if (value != field)
            {
                field = value;
                Valid = false;
            }
        }
    }

    [Published]
    public InterfaceImageLibrary? ImageLibraryFrame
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
    public int ILFIndex
    {
        get;
        set
        {
            if (value != field)
            {
                field = value;
                Valid = false;
            }
        }
    }

    [Published]
    public InterfaceImageLibrary? ImageLibraryTextureNormal { get => _imageLibraryTextureNormal; set => SetImageLibraryTextureNormal(value); }

    [Published]
    public int ImageLibraryTnIndex
    {
        get => _imageLibraryIndexTextureNormal;
        set
        {
            if (value != _imageLibraryIndexTextureNormal)
            {
                _imageLibraryIndexTextureNormal = value;
                Valid = false;
            }
        }
    }

    [Published]
    public InterfaceImageLibrary? ImageLibraryTextureSelected { get => _imageLibraryTextureSelected; set => SetImageLibraryTextureSelected(value); }

    [Published]
    public int ImageLibraryTsIndex
    {
        get => _imageLibraryIndexTextureSelected;
        set
        {
            if (value != _imageLibraryIndexTextureSelected)
            {
                _imageLibraryIndexTextureSelected = value;
                Valid = false;
            }
        }
    }

    [Published]
    public int ItemHeight { get; set; }
}
