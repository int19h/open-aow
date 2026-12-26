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
// Fields: PopupOwner, _imageLibraryIndexTSelected, MenuLeft, MenuTop (SetWinLeft and SetWinTop store
// the position here while the menu is hidden), FShowPending (SetVisible was called while
// hidden), FSelectedItem (the item clicked last, -1 for none. read by OnSelect),
// FILTextureSelected, FItems, FItemTypes (never created: SetITStrings fails, original bug),
// OnDrawItem, _itemHeight, _ownerMenuBar, _ownerMenu, _subMenuShowDelay, OnSelect,
// FHighlighted (the item under the mouse, -1 for none), FSubMenuItem (the item whose submenus
// are shown), FSubMenus (sorted by priority), FShowDelay (updates since the highlight moved),
// FDrawItem, FDrawItemRect (the item drawn last, for OnDrawItem)
public partial class Menu : GenericWindow
{

    private int _imageLibraryIndexTSelected;

    public int MenuLeft { get; private set; }
    public int MenuTop { get; private set; }
    public bool ShowPending { get; private set; }
    public int SelectedItem { get; set; }

    private InterfaceImageLibrary? _imageLibraryTextureSelected;

    [Published]
    public event EventHandler<DrawItemEventArgs>? ItemDrawn;

    protected void RaiseDrawItem(in Rect drawRectangle, int drawItem, ref LockedSurface lockedSurface)
    {
        if (ItemDrawn is not null)
        {
            DrawItemEventArgs e = new()
            {
                Rectangle = drawRectangle,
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
        ItemHeight = 10;
        SubMenus = [];
        SetVisibleWithoutUpdate(false);
    }

    // AOWMenu.pas:117
    // { Destroy removes the menu from the lists of its owner menu and menu bar and detaches its
    //   submenus }
    public override void Dispose()
    {
        int index = 0;
        Menu listedMenu;
        if (_ownerMenu is not null)
        {
            try
            {
                while (index < _ownerMenu.SubMenus.Count)
                {
                    listedMenu = _ownerMenu.SubMenus[index];
                    if (listedMenu == this)
                    {
                        _ownerMenu.SubMenus.RemoveAt(index);
                        index = _ownerMenu.SubMenus.Count;
                    }

                    index += 1;
                }
            }
            catch (Exception error)
            {
                HostLog.FallbackAtCallSite(Logger, error: error);
            }
        }

        index = 0;
        if (_ownerMenuBar is not null)
        {
            try
            {
                while (index < _ownerMenuBar.Menus.Count)
                {
                    listedMenu = _ownerMenuBar.Menus[index];
                    if (listedMenu == this)
                    {
                        _ownerMenuBar.Menus.RemoveAt(index);
                        index = _ownerMenuBar.Menus.Count;
                    }

                    index += 1;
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
            _imageLibraryTextureSelected = _imageLibraryTextureSelected.CheckImageLibrary(_imageLibraryIndexTSelected, count: 1, sender: this);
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
            ItemHeight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 3).Height;
        }

        if (WinHeight == 0)
        {
            LibraryImage menuTop = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
            LibraryImage menuCap = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 7);
            int count = Items.Count;
            SetWinHeightWithoutInvalidate(menuTop.Height + menuCap.Height + (count * ItemHeight));
        }

        LibraryImage corner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
        LibraryImage topRight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 2);
        if (corner.Width + topRight.Width > WinWidth)
        {
            SetWinWidthWithoutInvalidate(corner.Width + topRight.Width);
        }

        int fItemsCount = Items.Count;
        LibraryImage bottomLeft = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 5);
        if (corner.Height + (fItemsCount * ItemHeight) + bottomLeft.Height > WinHeight)
        {
            int count = Items.Count;
            SetWinHeightWithoutInvalidate(corner.Height + (count * ItemHeight) + bottomLeft.Height);
        }

        if (WindowManagerOrNull is not null && _ownerMenuBar is not null)
        {
            MenuBar mb = _ownerMenuBar;
            BaseWindow? window = mb.WindowOrNull;
            if (window is not null)
            {
                int count = mb.Items.Count;
                SetWinLeftWithoutInvalidate(window.AbsoluteLeft + mb.WinLeft + (mb.WinWidth / count * _ownerMenuBar.Selected));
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
            LibraryImage leftEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 3);
            LibraryImage rightEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 4);
            LibraryImage topEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 1);
            LibraryImage bottomEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 6);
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
                            LibraryImage frameRight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 2);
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
    public override void SetWinLeft(int value)
    {
        if (IsHidden)
        {
            MenuLeft = value;
        }
        else
        {
            SetWinLeftWithoutInvalidate(value);
        }

        IsDrawn = false;
    }

    // AOWMenu.pas:182
    public override void SetWinTop(int value)
    {
        if (IsHidden)
        {
            MenuTop = value;
        }
        else
        {
            SetWinTopWithoutInvalidate(value);
        }

        IsDrawn = false;
    }

    // AOWMenu.pas:203
    // { SetVisible: a menu shown under a menu bar places itself under the bar's selected item, kept
    //   inside the window manager's screen; hiding it clears the bar's selection }
    public override void SetVisible(bool value)
    {
        if (value != Visible)
        {
            if (IsHidden)
            {
                ShowPending = true;
            }
            else
            {
                SetVisibleWithoutUpdate(value);
                if (Visible)
                {
                    Highlighted = -1;
                    if (WindowManagerOrNull is not null && _ownerMenuBar is not null)
                    {
                        MenuBar mb = _ownerMenuBar;
                        BaseWindow? window = mb.WindowOrNull;
                        if (window is not null)
                        {
                            int count = mb.Items.Count;
                            SetWinLeftWithoutInvalidate(window.AbsoluteLeft + mb.WinLeft + (mb.WinWidth / count * _ownerMenuBar.Selected));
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
                SizedRectangle rectangle = new(WinLeft, WinTop, WinWidth, WinHeight);
                // Validate accepts the control, and picks its style, by the libraries that it has.
                ImageLibraryFrame!.DrawFrame(ImageLibraryIndexFrame, area: rectangle, ref lockedSurface);
                LibraryImage topEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 1);
                LibraryImage bottomEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 6);
                LibraryImage leftEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 3);
                LibraryImage rightEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 4);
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
                                _imageLibraryTextureSelected!.DrawTiled(_imageLibraryIndexTSelected, area: highlightRectangle, ref lockedSurface);
                            }
                            else
                            {
                                base.Font.Color = Color;
                            }

                            string item = Items[itemIndex];
                            base.Font.SetText(WinLeft + BorderWidth + leftEdge.Width, WinTop + BorderHeight + frameCorner.Height + (ItemHeight * itemIndex), text: item, lockedSurface);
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
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int X, int Y)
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
                if (!Handled && child!.CaptureInput)
                {
                    child.CheckMouseDown(button, shift, X, Y);
                }

                if (child!.Handled)
                {
                    Handled = true;
                }
            }

            bool show = Visible;
            Menu subMenu;
            if (X > WinLeft - 1 && X < WinLeft + WinWidth && Y > WinTop - 1 && Y < WinTop + WinHeight)
            {
                if (!Handled)
                {
                    Redraw = true;
                    Handled = true;
                    if (Highlighted > -1)
                    {
                        show = false;
                        for (int i = 0, last = SubMenus.Count - 1; i <= last; i++)
                        {
                            subMenu = SubMenus[i];
                            if (subMenu.Handled && subMenu.Visible)
                            {
                                show = true;
                            }

                            if (subMenu.OwnerItem == Highlighted && !subMenu.Handled)
                            {
                                LibraryImage frameRight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 2);
                                subMenu.SetWinLeft(WinLeft + WinWidth - frameRight.Width);
                                LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
                                subMenu.SetWinTop(WinTop + frameCorner.Height + (ItemHeight * Highlighted));
                                subMenu.SetVisible(true);
                                show = true;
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
                show = false;
                bool keep = true;
                foreach (Menu menu in SubMenus)
                {
                    subMenu = menu;
                    if (subMenu.Handled)
                    {
                        if (subMenu.Visible)
                        {
                            show = true;
                            Redraw = true;
                        }
                        else
                        {
                            keep = false;
                        }
                    }

                    if (!show)
                    {
                        _subMenuItem = -1;
                    }

                    if (keep)
                    {
                    }
                }
            }

            SetVisible(show);
            if (Handled)
            {
                RaiseMouseDown(button, shift, X, Y);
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
                UIComponent child = Children[i]!;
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
            int i = Children.Count - 1;
            for (; i >= 0; i -= 1)
            {
                // No slot of the child list is empty.
                UIComponent c = Children[i]!;
                if ((!Handled || c.Redraw || c.ToolTipCount > 0) && c.CaptureInput)
                {
                    c.CheckMouseMove(shift, x, y);
                }

                if (c.Handled)
                {
                    Handled = true;
                }
            }

            Handled = true;
            i = -1;
            LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
            bool condition = x > WinLeft + frameCorner.Width - 1;
            if (condition)
            {
                condition = x < WinLeft + WinWidth - ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 7).Width;
            }

            bool test = condition;
            if (test)
            {
                test = y > WinTop + frameCorner.Height - 1;
            }

            bool passed = test;
            if (passed)
            {
                passed = y < WinTop + WinHeight - ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + 7).Height;
            }

            if (passed)
            {
                i = (y - WinTop - frameCorner.Height) / ItemHeight;
                RaiseMouseMove(shift, x, y);
            }

            if (i > -2 && i < Items.Count)
            {
                Highlighted = i;
            }

            if (i == -1)
            {
                if (_subMenuItem > -1)
                {
                    foreach (Menu component in SubMenus)
                    {
                        if (component.Handled)
                        {
                            Highlighted = component.OwnerItem;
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
    public override void CheckKeyPress(ref byte key)
    {
        Handled = false;
        for (int i = 0, last = Children.Count - 1; i <= last; i++)
        {
            UIComponent? child = Children[i];
            // No slot of the child list is empty.
            child!.CheckKeyPress(ref key);
            if (child.Handled)
            {
                Handled = true;
            }
        }

        RaiseKeyPress(ref key);
    }

    // AOWMenu.pas:731
    public override void CheckKeyDown(ref ushort key, ShiftStates shift)
    {
        Handled = false;
        for (int i = 0, last = Children.Count - 1; i <= last; i++)
        {
            UIComponent? child = Children[i];
            // No slot of the child list is empty.
            child!.CheckKeyDown(ref key, shift);
            if (child.Handled)
            {
                Handled = true;
            }
        }

        RaiseKeyDown(ref key, shift);
    }

    // AOWMenu.pas:196
    public override void DetachMenuBar() => _ownerMenuBar = null;

    // AOWMenu.pas:271
    // { SetMenu moves the menu from the submenu list of its old owner menu to the list of the new one,
    //   in priority order }
    public virtual void SetMenu(Menu? value)
    {
        if (value != _ownerMenu)
        {
            int index;
            Menu listedMenu;
            if (_ownerMenu is not null)
            {
                index = 0;
                while (index < _ownerMenu.SubMenus.Count)
                {
                    listedMenu = _ownerMenu.SubMenus[index];
                    if (listedMenu == this)
                    {
                        _ownerMenu.SubMenus.RemoveAt(index);
                        index = _ownerMenu.SubMenus.Count;
                    }

                    index += 1;
                }
            }

            _ownerMenu = value;
            if (_ownerMenu != this && _ownerMenu is not null)
            {
                index = 0;
                int newIndex = -1;
                while (index < _ownerMenu.SubMenus.Count)
                {
                    listedMenu = _ownerMenu.SubMenus[index];
                    if (listedMenu.Priority > Priority)
                    {
                        newIndex = index;
                        index = _ownerMenu.SubMenus.Count;
                    }

                    index += 1;
                }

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
    public virtual void SetMenuBar(MenuBar? value)
    {
        if (value != _ownerMenuBar)
        {
            int index;
            Menu listedMenu;
            if (_ownerMenuBar is not null)
            {
                index = 0;
                while (index < _ownerMenuBar.Menus.Count)
                {
                    listedMenu = _ownerMenuBar.Menus[index];
                    if (listedMenu == this)
                    {
                        _ownerMenuBar.Menus.RemoveAt(index);
                        index = _ownerMenuBar.Menus.Count;
                    }

                    index += 1;
                }
            }

            _ownerMenuBar = value;
            if (_ownerMenuBar is not null)
            {
                index = 0;
                int newIndex = -1;
                while (index < _ownerMenuBar.Menus.Count)
                {
                    listedMenu = _ownerMenuBar.Menus[index];
                    if (listedMenu.Priority > Priority)
                    {
                        newIndex = index;
                        index = _ownerMenuBar.Menus.Count;
                    }

                    index += 1;
                }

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
    public virtual void SetImageLibraryTileSelected(InterfaceImageLibrary? value)
    {
        if (value != _imageLibraryTextureSelected)
        {
            Valid = false;
            _imageLibraryTextureSelected = value;
        }
    }

    // AOWMenu.pas:191
    public void DetachMenu() => _ownerMenu = null;

    // AOWMenu.pas:369
    public void SetImageLibraryTsIndex(int value)
    {
        if (value != _imageLibraryIndexTSelected)
        {
            _imageLibraryIndexTSelected = value;
            Valid = false;
        }
    }

    // AOWMenu.pas:440
    public void SetFStrings(DelphiStringList value)
    {
        Items.Clear();
        for (int i = 0, last = value.Count - 1; i <= last; i++)
        {
            string valueValue = value[i];
            _ = Items.Add(valueValue);
        }
    }

    // AOWMenu.pas:449
    public void SetITStrings(DelphiStringList value)
    {
        // Nothing makes the list, so a call fails here as in the original (#636). The game never calls it.
        ItemTypes!.Clear();
        for (int i = 0, last = value.Count - 1; i <= last; i++)
        {
            string valueValue = value[i];
            _ = ItemTypes.Add(valueValue);
        }
    }

    // AOWMenu.pas:458
    public void SetPopupOwner(UIComponent value)
    {
    }

    [Published]
    public InterfaceImageLibrary? ImageLibraryTextureNormal { get => ImageLibraryTexture; set => SetImageLibraryTexture(value); }

    [Published]
    public InterfaceImageLibrary? ImageLibraryTextureSelected { get => _imageLibraryTextureSelected; set => SetImageLibraryTileSelected(value); }

    [Published]
    public int ImageLibraryIndexTNormal { get => ImageLibraryIndexTexture; set => SetImageLibraryTileIndex(value); }

    [Published]
    public int ImageLibraryIndexTSelected { get => _imageLibraryIndexTSelected; set => SetImageLibraryTsIndex(value); }

    [Published]
    public DelphiStringList Items { get; }

    [Published]
    public DelphiStringList? ItemTypes { get; }

    [Published]
    public int ItemHeight { get; set; }

    [Published]
    public MenuBar? OwnerMenuBar { get => _ownerMenuBar; set => SetMenuBar(value); }

    [Published]
    public Menu? OwnerMenu { get => _ownerMenu; set => SetMenu(value); }

    [Published]
    public int SubMenuShowDelay { get; set; }
}
