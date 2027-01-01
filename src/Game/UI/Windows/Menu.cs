// Translated from AOWMenu.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Rtl;
using static Aow.Rtl.RtlHost;

namespace Aow.Game.UI.Windows;

// { The Menu unit of aowInt.dpl: TAOWMenu, a pop-up menu window. It belongs to an item of a menu
//   bar (OwnerMenuBar and OwnerItem) or of another menu (OwnerMenu: a submenu), places itself under
//   the bar's item when it is shown, highlights the item under the mouse and shows the submenus of
//   the highlighted item after SubMenuShowDelay updates. }
// Fields: PopupOwner, _imageLibraryIndexTextureSelected, MenuLeft, MenuTop (SetWinLeft and SetWinTop store
// the position here while the menu is hidden), FShowPending (SetVisible was called while
// hidden), FSelectedItem (the item clicked last, -1 for none. read by OnSelect),
// FILTextureSelected, FItems,
// OnDrawItem, _itemHeight, _ownerMenuBar, _ownerMenu, _subMenuShowDelay, OnSelect,
// FHighlighted (the item under the mouse, -1 for none), FSubMenuItem (the item whose submenus
// are shown), FSubMenus (sorted by priority), FShowDelay (updates since the highlight moved),
// FDrawItem, FDrawItemRect (the item drawn last, for OnDrawItem)
public partial class Menu : GenericWindow
{
    private int _imageLibraryIndexTextureSelected;

    public int MenuLeft { get; private set; }
    public int MenuTop { get; private set; }
    public bool ShowPending { get; private set; }
    public int SelectedItem { get; set; }

    private InterfaceImageLibrary? _imageLibraryTextureSelected;

    [Published]
    public event EventHandler<DrawItemEventArgs>? ItemDrawn;

    protected LockedSurface RaiseDrawItem(in Rect drawRectangle, int drawItem, in LockedSurface lockedSurface)
    {
        if (ItemDrawn is null)
        {
            return lockedSurface;
        }

        DrawItemEventArgs e = new()
        {
            Rectangle = drawRectangle,
            Item = drawItem,
            Surface = lockedSurface
        };
        LockedSurface drawnSurface = lockedSurface;
        try
        {
            ItemDrawn(this, e);
        }
        finally
        {
            drawnSurface = e.Surface;
        }

        return drawnSurface;
    }

    private MenuBar? _ownerMenuBar;
    private Menu? _ownerMenu;

    [Published]
    public event EventHandler? ItemSelected;

    public int Highlighted { get; protected set; }

    private int _subMenuItem;

    public List<Menu> SubMenus { get; }

    private int _showDelay;

    // AOWMenu.pas:102
    public Menu(Component? owner) : base(owner)
    {
        Items = new DelphiStringList
        {
            OnChange = OnChangeText
        };
        Highlighted = -1;
        SelectedItem = -1;
        _subMenuItem = -1;
        ItemHeight = DefaultLineHeight;
        SubMenus = [];
        SetVisibleWithoutUpdate(false);
    }

    // AOWMenu.pas:117
    // { Destroy removes the menu from the lists of its owner menu and menu bar and detaches its
    //   submenus }
    public override void Dispose()
    {
        if (_ownerMenu is not null)
        {
            try
            {
                int menuIndex = _ownerMenu.SubMenus.FindIndex(this, match: static (menu, listed) => listed == menu);
                if (menuIndex >= 0)
                {
                    _ownerMenu.SubMenus.RemoveAt(menuIndex);
                }
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(Logger, error: error);
            }
        }

        if (_ownerMenuBar is not null)
        {
            try
            {
                int menuIndex = _ownerMenuBar.Menus.FindIndex(this, match: static (menu, listed) => listed == menu);
                if (menuIndex >= 0)
                {
                    _ownerMenuBar.Menus.RemoveAt(menuIndex);
                }
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(Logger, error: error);
            }
        }
        foreach (Menu menu in SubMenus)
        {
            menu.DetachMenu();
        }

        SubMenus.Clear();
        base.Dispose();
    }

    // AOWMenu.pas:159
    public override void Validate()
    {
        if (ImageLibraryFrame is not null)
        {
            ImageLibraryFrame = ImageLibraryFrame.CheckImageLibrary(ImageLibraryIndexFrame, count: 8, sender: this);
        }

        if (ImageLibraryTexture is not null)
        {
            ImageLibraryTexture = ImageLibraryTexture.CheckImageLibrary(ImageLibraryIndexTexture, count: 1, sender: this);
        }

        if (_imageLibraryTextureSelected is not null)
        {
            _imageLibraryTextureSelected = _imageLibraryTextureSelected.CheckImageLibrary(_imageLibraryIndexTextureSelected, count: 1, sender: this);
        }

        if (OwnerComponent is not null && ImageLibraryFrame is not null && ImageLibraryTexture is not null && _imageLibraryTextureSelected is not null && FontOrNull is not null)
        {
            Valid = true;
        }

        base.Validate();
    }

    // AOWMenu.pas:381
    // { SetSize: the height fits the items between the top and bottom frame pieces; the menu is placed
    //   under its menu bar item and inside the window manager's borders; the frame rectangle is set
    //   for masked menus }
    public override void SetSize()
    {
        if (ItemHeight == 0)
        {
            ItemHeight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.LeftEdge).Height;
        }

        if (WinHeight == 0)
        {
            LibraryImage menuTop = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
            LibraryImage menuCap = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomRight);
            int count = Items.Count;
            SetWinHeightWithoutInvalidate(menuTop.Height + menuCap.Height + (count * ItemHeight));
        }

        LibraryImage corner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
        LibraryImage topRight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopRight);
        if (corner.Width + topRight.Width > WinWidth)
        {
            SetWinWidthWithoutInvalidate(corner.Width + topRight.Width);
        }

        int itemCount = Items.Count;
        LibraryImage bottomLeft = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomLeft);
        if (corner.Height + (itemCount * ItemHeight) + bottomLeft.Height > WinHeight)
        {
            int count = Items.Count;
            SetWinHeightWithoutInvalidate(corner.Height + (count * ItemHeight) + bottomLeft.Height);
        }

        if (WindowManagerOrNull is not null && _ownerMenuBar is not null)
        {
            MenuBar menuBar = _ownerMenuBar;
            BaseWindow? window = menuBar.WindowOrNull;
            if (window is not null)
            {
                int count = menuBar.Items.Count;
                SetWinLeftWithoutInvalidate(window.AbsoluteLeft + menuBar.WinLeft + (menuBar.WinWidth / count * _ownerMenuBar.Selected));
                SetWinTopWithoutInvalidate(_ownerMenuBar.Window.AbsoluteTop + _ownerMenuBar.WinTop + _ownerMenuBar.WinHeight);
                if (WindowManager.WinWidth < WinLeft + WinWidth)
                {
                    SetWinLeftWithoutInvalidate(WindowManager.WinWidth - WinWidth);
                }

                if (WinTop + WinHeight > WindowManager.WinHeight)
                {
                    SetWinTopWithoutInvalidate(_ownerMenuBar.Window.AbsoluteTop + _ownerMenuBar.WinTop - WinHeight);
                }
            }
        }

        if (UseManagerBorders)
        {
            if (WindowManager.BorderLeft > WinLeft)
            {
                SetWinLeftWithoutInvalidate(WindowManager.BorderLeft);
            }

            if (WindowManager.WinWidth - WindowManager.BorderRight < WinLeft + WinWidth)
            {
                SetWinLeftWithoutInvalidate(WindowManager.WinWidth - WindowManager.BorderRight - WinWidth);
            }

            if (WindowManager.BorderTop > WinTop)
            {
                SetWinTopWithoutInvalidate(WindowManager.BorderTop);
            }

            if (WindowManager.WinHeight - WindowManager.BorderBottom < WinTop + WinHeight)
            {
                SetWinTopWithoutInvalidate(WindowManager.WinHeight - WindowManager.BorderBottom - WinHeight);
            }
        }

        if (Masked)
        {
            LibraryImage leftEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.LeftEdge);
            LibraryImage rightEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.RightEdge);
            LibraryImage topEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopEdge);
            LibraryImage bottomEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomEdge);
            FrameLeft = leftEdge.Width;
            FrameRight = WinWidth - rightEdge.Width;
            FrameTop = topEdge.Height;
            FrameBottom = WinHeight - bottomEdge.Height;
        }

        if (DoubleBuffered && BackSurface is not null)
        {
            _ = BackSurface.Resize(WinWidth, WinHeight);
            if (Masked)
            {
                _ = BackSurface.Clear(MaskColor);
            }
        }

        base.SetSize();
    }

    // AOWMenu.pas:465
    // { Update: after the highlight rested SubMenuShowDelay updates on an item, the submenus of the
    //   previous item are hidden and those of the highlighted item are shown beside it }
    public override void Update()
    {
        if (Valid && Visible)
        {
            base.Update();
            if (Highlighted > -1)
            {
                if (_showDelay < SubMenuShowDelay)
                {
                    _showDelay += 1;
                }
                else
                {
                    Menu subMenu;
                    if (Highlighted != _subMenuItem)
                    {
                        for (int i = 0, last = SubMenus.Count - 1; i <= last; i++)
                        {
                            subMenu = SubMenus[i];
                            if (subMenu.OwnerItem == _subMenuItem)
                            {
                                subMenu.SetVisible(false);
                            }
                        }
                    }

                    for (int i = 0, last = SubMenus.Count - 1; i <= last; i++)
                    {
                        subMenu = SubMenus[i];
                        if (subMenu.OwnerItem == Highlighted)
                        {
                            LibraryImage frameRight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopRight);
                            subMenu.SetWinLeft(WinLeft + WinWidth - frameRight.Width);
                            LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
                            subMenu.SetWinTop(WinTop + frameCorner.Height + (ItemHeight * Highlighted));
                            subMenu.SetVisible(true);
                            _subMenuItem = Highlighted;
                        }
                    }
                }
            }
        }
    }

    // AOWMenu.pas:173
    public override void SetWinLeft(int left)
    {
        if (IsHidden)
        {
            MenuLeft = left;
        }
        else
        {
            SetWinLeftWithoutInvalidate(left);
        }

        IsDrawn = false;
    }

    // AOWMenu.pas:182
    public override void SetWinTop(int top)
    {
        if (IsHidden)
        {
            MenuTop = top;
        }
        else
        {
            SetWinTopWithoutInvalidate(top);
        }

        IsDrawn = false;
    }

    // AOWMenu.pas:203
    // { SetVisible: a menu shown under a menu bar places itself under the bar's selected item, kept
    //   inside the window manager's screen; hiding it clears the bar's selection }
    public override void SetVisible(bool isVisible)
    {
        if (isVisible != Visible)
        {
            if (IsHidden)
            {
                ShowPending = true;
            }
            else
            {
                SetVisibleWithoutUpdate(isVisible);
                if (Visible)
                {
                    Highlighted = -1;
                    if (WindowManagerOrNull is not null && _ownerMenuBar is not null)
                    {
                        MenuBar menuBar = _ownerMenuBar;
                        BaseWindow? window = menuBar.WindowOrNull;
                        if (window is not null)
                        {
                            int count = menuBar.Items.Count;
                            SetWinLeftWithoutInvalidate(window.AbsoluteLeft + menuBar.WinLeft + (menuBar.WinWidth / count * _ownerMenuBar.Selected));
                            SetWinTopWithoutInvalidate(_ownerMenuBar.Window.AbsoluteTop + _ownerMenuBar.WinTop + _ownerMenuBar.WinHeight);
                            if (WindowManager.WinWidth < WinLeft + WinWidth)
                            {
                                SetWinLeftWithoutInvalidate(WindowManager.WinWidth - WinWidth);
                            }

                            if (WinTop + WinHeight > WindowManager.WinHeight)
                            {
                                SetWinTopWithoutInvalidate(_ownerMenuBar.Window.AbsoluteTop + _ownerMenuBar.WinTop - WinHeight);
                            }
                        }
                    }

                    IsDrawn = false;
                    if (!IsHidden)
                    {
                        BackRectangle = new SizedRectangle(WinLeft, WinTop, WinWidth, WinHeight);
                    }

                    IsHidden = false;
                    ShowPending = false;
                    RaiseShow();
                }
                else
                {
                    MenuBar? bar = _ownerMenuBar;
                    if (bar is not null)
                    {
                        bar.Selected = -1;
                        bar.IsDrawn = false;
                    }

                    IsHidden = true;
                    RaiseHide();
                }
            }
        }

        if (Visible)
        {
            if (!Valid || !Aligned || !Sized)
            {
                Setup();
            }

            ClearBlitList();
            ClearDrawList();
            IsDrawn = false;
            SetPriority(Priority);
        }
    }

    // AOWMenu.pas:501
    // { Draw: the frame, the texture, and the items; the highlighted item on the selected texture }
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                SizedRectangle frameRectangle = new(WinLeft, WinTop, WinWidth, WinHeight);
                // Validate accepts the control, and picks its style, by the libraries that it has.
                ImageLibraryFrame!.DrawFrame(ImageLibraryIndexFrame, area: frameRectangle, ref lockedSurface);
                LibraryImage topEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopEdge);
                LibraryImage bottomEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomEdge);
                LibraryImage leftEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.LeftEdge);
                LibraryImage rightEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.RightEdge);
                LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
                SizedRectangle interiorRectangle = new(WinLeft + leftEdge.Width, WinTop + topEdge.Height, WinWidth - leftEdge.Width - rightEdge.Width, WinHeight - topEdge.Height - bottomEdge.Height);
                ImageLibraryTexture!.DrawTiled(ImageLibraryIndexTexture, area: interiorRectangle, ref lockedSurface);
                base.Font.Color = Color;
                Rect oldClip = lockedSurface.ClipRectangle;
                if (Items.Count > 0)
                {
                    for (int itemIndex = 0, last = Items.Count - 1; itemIndex <= last; itemIndex++)
                    {
                        if (WinLeft + WinWidth - rightEdge.Width < oldClip.Right)
                        {
                            Rect clipRectangle = lockedSurface.ClipRectangle;
                            clipRectangle.Right = WinLeft + WinWidth - rightEdge.Width;
                            lockedSurface.ClipRectangle = clipRectangle;
                        }

                        if (itemIndex < Items.Count && Items.Count > 0)
                        {
                            if (itemIndex == Highlighted)
                            {
                                base.Font.Color = SelectedColor;
                                SizedRectangle highlightRectangle = new(WinLeft + leftEdge.Width, WinTop + frameCorner.Height + (ItemHeight * itemIndex), WinWidth - leftEdge.Width - rightEdge.Width, ItemHeight);
                                _imageLibraryTextureSelected!.DrawTiled(_imageLibraryIndexTextureSelected, area: highlightRectangle, ref lockedSurface);
                            }
                            else
                            {
                                base.Font.Color = Color;
                            }

                            string itemText = Items[itemIndex];
                            base.Font.SetText(WinLeft + BorderWidth + leftEdge.Width, WinTop + BorderHeight + frameCorner.Height + (ItemHeight * itemIndex), text: itemText, lockedSurface);
                            int drawItem = itemIndex;
                            Rect drawItemRectangle = new(WinLeft + leftEdge.Width, WinTop + topEdge.Height + (leftEdge.Height * itemIndex), WinLeft + WinWidth, WinTop + topEdge.Height + (leftEdge.Height * (itemIndex + 1)));
                            if (ItemDrawn is not null)
                            {
                                DrawItemEventArgs e = new()
                                {
                                    Rectangle = drawItemRectangle,
                                    Item = drawItem,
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

                        lockedSurface.ClipRectangle = oldClip;
                    }
                }
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(Menu)))
            {
                throw;
            }
        }
    }

    // AOWMenu.pas:555
    // { CheckMouseDown: the controls of the menu first; a click on an item selects it (OnSelect) and
    //   shows its submenus; a click outside hides the menu unless a submenu took it }
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        Redraw = false;
        SelectedItem = -1;
        if (Visible)
        {
            for (int i = Children.Count - 1; i >= 0; i--)
            {
                UIComponent? child = Children[i];
                // No slot of the child list is empty.
                if (!Handled && child.CaptureInput)
                {
                    child.CheckMouseDown(button, shift, x, y);
                }

                if (child.Handled)
                {
                    Handled = true;
                }
            }

            bool isShown = Visible;
            Menu subMenu;
            if (x > WinLeft - 1 && x < WinLeft + WinWidth && y > WinTop - 1 && y < WinTop + WinHeight)
            {
                if (!Handled)
                {
                    Redraw = true;
                    Handled = true;
                    if (Highlighted > -1 && shift.AllowsCommand)
                    {
                        isShown = false;
                        for (int i = 0, last = SubMenus.Count - 1; i <= last; i++)
                        {
                            subMenu = SubMenus[i];
                            if (subMenu.Handled && subMenu.Visible)
                            {
                                isShown = true;
                            }

                            if (subMenu.OwnerItem == Highlighted && !subMenu.Handled)
                            {
                                LibraryImage frameRight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopRight);
                                subMenu.SetWinLeft(WinLeft + WinWidth - frameRight.Width);
                                LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
                                subMenu.SetWinTop(WinTop + frameCorner.Height + (ItemHeight * Highlighted));
                                subMenu.SetVisible(true);
                                isShown = true;
                                Redraw = true;
                                _subMenuItem = Highlighted;
                            }
                        }

                        SelectedItem = Highlighted;
                        ItemSelected?.Invoke(this, e: EventArgs.Empty);
                    }
                }
            }
            else
            {
                isShown = false;
                foreach (Menu menu in SubMenus)
                {
                    subMenu = menu;
                    if (subMenu.Handled)
                    {
                        if (subMenu.Visible)
                        {
                            isShown = true;
                            Redraw = true;
                        }
                    }

                    if (!isShown)
                    {
                        _subMenuItem = -1;
                    }
                }
            }

            SetVisible(isShown);
            if (Handled)
            {
                RaiseMouseDown(button, shift, x, y);
            }
        }
    }

    // AOWMenu.pas:634
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (Visible)
        {
            for (int i = Children.Count - 1; i >= 0; i--)
            {
                // No slot of the child list is empty.
                UIComponent child = Children[i];
                if ((!Handled || child.Redraw) && child.CaptureInput)
                {
                    child.CheckMouseUp(button, shift, x, y);
                }

                if (child.Handled)
                {
                    Handled = true;
                }
            }

            if (x > WinLeft - 1 && x < WinLeft + WinWidth && y > WinTop - 1 && y < WinTop + WinHeight)
            {
                Handled = true;
                RaiseMouseUp(button, shift, x, y);
            }
        }
    }

    // AOWMenu.pas:662
    // { CheckMouseMove highlights the item under the mouse; when the highlight moves, the submenus of
    //   the old item are hidden (by the item index into the submenu list: original bug) }
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        // { Keep the child on the stack and I in a register. }
        Handled = false;
        InResizeArea = true;
        if (Visible)
        {
            Redraw = true;
            int oldHighlighted = Highlighted;
            Cursor = -2;
            for (int childIndex = Children.Count - 1; childIndex >= 0; childIndex -= 1)
            {
                // No slot of the child list is empty.
                UIComponent child = Children[childIndex];
                if ((!Handled || child.Redraw || child.ToolTipCount > 0) && child.CaptureInput)
                {
                    child.CheckMouseMove(shift, x, y);
                }

                if (child.Handled)
                {
                    Handled = true;
                }
            }

            Handled = true;
            int itemIndex = -1;
            LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
            bool isInItemColumns = x > WinLeft + frameCorner.Width - 1;
            if (isInItemColumns)
            {
                isInItemColumns = x < WinLeft + WinWidth - ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomRight).Width;
            }

            bool isBelowFrameTop = isInItemColumns;
            if (isBelowFrameTop)
            {
                isBelowFrameTop = y > WinTop + frameCorner.Height - 1;
            }

            bool isOverItems = isBelowFrameTop;
            if (isOverItems)
            {
                isOverItems = y < WinTop + WinHeight - ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomRight).Height;
            }

            if (isOverItems)
            {
                itemIndex = (y - WinTop - frameCorner.Height) / ItemHeight;
                RaiseMouseMove(shift, x, y);
            }

            if (itemIndex >= -1 && itemIndex < Items.Count)
            {
                Highlighted = itemIndex;
            }

            if (itemIndex == -1)
            {
                if (_subMenuItem > -1)
                {
                    foreach (Menu subMenu in SubMenus)
                    {
                        if (subMenu.Handled)
                        {
                            Highlighted = subMenu.OwnerItem;
                        }
                    }
                }
            }

            if (oldHighlighted != Highlighted)
            {
                _showDelay = 0;
                if (oldHighlighted > -1 && SubMenus.Count > oldHighlighted)
                {
                    SubMenus[oldHighlighted].SetVisible(false);
                }

                IsDrawn = false;
                RaiseChange();
            }
        }
    }

    // AOWMenu.pas:714
    public override byte CheckKeyPress(byte key)
    {
        Handled = false;
        for (int i = 0, last = Children.Count - 1; i <= last; i++)
        {
            UIComponent? child = Children[i];
            // No slot of the child list is empty.
            key = child.CheckKeyPress(key);
            if (child.Handled)
            {
                Handled = true;
            }
        }

        return RaiseKeyPress(key);
    }

    // AOWMenu.pas:731
    public override VirtualKey CheckKeyDown(VirtualKey key, ShiftStates shift)
    {
        Handled = false;
        for (int i = 0, last = Children.Count - 1; i <= last; i++)
        {
            UIComponent? child = Children[i];
            // No slot of the child list is empty.
            key = child.CheckKeyDown(key, shift);
            if (child.Handled)
            {
                Handled = true;
            }
        }

        return RaiseKeyDown(key, shift);
    }

    // AOWMenu.pas:196
    public override void DetachMenuBar() => _ownerMenuBar = null;

    // AOWMenu.pas:271
    // { SetMenu moves the menu from the submenu list of its old owner menu to the list of the new one,
    //   in priority order }
    public virtual void SetMenu(Menu? ownerMenu)
    {
        if (ownerMenu != _ownerMenu)
        {
            if (_ownerMenu is not null)
            {
                int menuIndex = _ownerMenu.SubMenus.FindIndex(this, match: static (menu, listed) => listed == menu);
                if (menuIndex >= 0)
                {
                    _ownerMenu.SubMenus.RemoveAt(menuIndex);
                }
            }

            _ownerMenu = ownerMenu;
            if (_ownerMenu != this && _ownerMenu is not null)
            {
                int newIndex = _ownerMenu.SubMenus.FindIndex(this, match: static (menu, listed) => listed.Priority > menu.Priority);

                if (newIndex == -1)
                {
                    _ownerMenu.SubMenus.Add(this);
                }
                else
                {
                    _ownerMenu.SubMenus.Insert(newIndex, item: this);
                }
            }
        }
    }

    // AOWMenu.pas:316
    // { SetMenuBar: the same for the menu list of the menu bar }
    public virtual void SetMenuBar(MenuBar? ownerMenuBar)
    {
        if (ownerMenuBar != _ownerMenuBar)
        {
            if (_ownerMenuBar is not null)
            {
                int menuIndex = _ownerMenuBar.Menus.FindIndex(this, match: static (menu, listed) => listed == menu);
                if (menuIndex >= 0)
                {
                    _ownerMenuBar.Menus.RemoveAt(menuIndex);
                }
            }

            _ownerMenuBar = ownerMenuBar;
            if (_ownerMenuBar is not null)
            {
                int newIndex = _ownerMenuBar.Menus.FindIndex(this, match: static (menu, listed) => listed.Priority > menu.Priority);

                if (newIndex == -1)
                {
                    _ownerMenuBar.Menus.Add(this);
                }
                else
                {
                    _ownerMenuBar.Menus.Insert(newIndex, item: this);
                }
            }
        }
    }

    // AOWMenu.pas:360
    public virtual void SetImageLibraryTextureSelected(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != _imageLibraryTextureSelected)
        {
            Valid = false;
            _imageLibraryTextureSelected = imageLibrary;
        }
    }

    // AOWMenu.pas:191
    public void DetachMenu() => _ownerMenu = null;

    // AOWMenu.pas:369
    public void SetImageLibraryIndexTextureSelected(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexTextureSelected)
        {
            _imageLibraryIndexTextureSelected = imageIndex;
            Valid = false;
        }
    }

    // AOWMenu.pas:458
    public void SetPopupOwner(UIComponent owner)
    {
    }

    [Published]
    public InterfaceImageLibrary? ImageLibraryTextureNormal { get => ImageLibraryTexture; set => SetImageLibraryTexture(value); }

    [Published]
    public InterfaceImageLibrary? ImageLibraryTextureSelected { get => _imageLibraryTextureSelected; set => SetImageLibraryTextureSelected(value); }

    [Published]
    public int ImageLibraryIndexTNormal { get => ImageLibraryIndexTexture; set => SetImageLibraryIndexTexture(value); }

    [Published]
    public int ImageLibraryIndexTSelected { get => _imageLibraryIndexTextureSelected; set => SetImageLibraryIndexTextureSelected(value); }

    [Published]
    public DelphiStringList Items { get; }

    [Published]
    public int ItemHeight { get; set; }

    [Published]
    public MenuBar? OwnerMenuBar { get => _ownerMenuBar; set => SetMenuBar(value); }

    [Published]
    public Menu? OwnerMenu { get => _ownerMenu; set => SetMenu(value); }

    [Published]
    public int SubMenuShowDelay { get; set; }
}
