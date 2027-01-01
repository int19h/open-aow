// Translated from AOWMenuBar.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// { The MenuBar unit of aowInt.dpl: TAOWMenuBar, a horizontal bar of buttons, one per item, in a
//   window. Clicking an item selects it and shows the menus (TAOWMenu) that belong to the item
//   (their OwnerItem is the item's index); clicking it again closes it. }
// Fields: _items, _selected (-1 for none), _imageLibraryButton, LastSelected, _imageLibraryIndexUp, _imageLibraryIndexDown,
// FMenus (the TAOWMenu objects whose OwnerMenuBar is this bar), F130 (only cleared and tested:
// a click on the item last selected then does nothing)
public sealed partial class MenuBar : Control
{
    private InterfaceImageLibrary? _imageLibraryButton;
    private int _lastSelected;
    private int _imageLibraryIndexUp;
    private int _imageLibraryIndexDown;

    public List<Menu> Menus { get; }

    private bool _ignoreClickOnLastSelected;

    // AOWMenuBar.pas:65
    public MenuBar(Component owner) : base(owner)
    {
        Items = new DelphiStringList
        {
            OnChange = OnChangeText
        };
        Menus = [];
        Selected = -1;
    }

    // AOWMenuBar.pas:74
    public override void Dispose()
    {
        foreach (Menu menu in Menus)
        {
            WindowControl window = menu;
            window.DetachMenuBar();
        }

        Menus.Clear();
        base.Dispose();
    }

    // AOWMenuBar.pas:98
    public override void Validate()
    {
        if (_imageLibraryButton is not null)
        {
            _imageLibraryButton = _imageLibraryButton.CheckImageLibrary(_imageLibraryIndexUp, count: 3, sender: this);
        }

        if (_imageLibraryButton is not null)
        {
            _imageLibraryButton = _imageLibraryButton.CheckImageLibrary(_imageLibraryIndexDown, count: 3, sender: this);
        }

        if (_imageLibraryButton is not null)
        {
            Valid = true;
        }

        base.Validate();
    }

    // AOWMenuBar.pas:110
    // { The bar is at least as wide as one up and one down button per item }
    public override void SetSize()
    {
        LibraryImage up = ImageDraw.Required(_imageLibraryButton, index: _imageLibraryIndexUp);
        LibraryImage down = ImageDraw.Required(_imageLibraryButton, index: _imageLibraryIndexUp + 2);
        int count = Items.Count;
        if ((up.Width + down.Width) * count > WinWidth)
        {
            int itemCount = Items.Count;
            SetWinWidthWithoutInvalidate((up.Width + down.Width) * itemCount);
        }

        SetWinHeightWithoutInvalidate(up.Height);
        foreach (Menu menu in Menus)
        {
            menu.Aligned = false;
        }

        base.SetSize();
    }

    // AOWMenuBar.pas:122
    public override void ReAlign()
    {
        foreach (Menu menu in Menus)
        {
            menu.Aligned = false;
        }

        base.ReAlign();
    }

    // AOWMenuBar.pas:160
    // { Draw: the items side by side, each in an equal share of the width; the selected one with the up
    //   image and the text one pixel lower }
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                RaisePreDraw(lockedSurface: lockedSurface);

                Rect oldClip = lockedSurface.ClipRectangle;
                for (int itemIndex = 0, last = Items.Count - 1; itemIndex <= last; itemIndex++)
                {
                    if (itemIndex != Selected)
                    {
                        int count = Items.Count;
                        int itemCountForLeft = Items.Count;
                        SizedRectangle rectangle = new(Window.AbsoluteLeft + WinLeft + (WinWidth * itemIndex / itemCountForLeft), Window.AbsoluteTop + WinTop, WinWidth / count, WinHeight);
                        // Validate accepts the control, and picks its style, by the libraries that it has.
                        _imageLibraryButton!.DrawHorizontalStrip(_imageLibraryIndexDown, area: rectangle, ref lockedSurface);
                        if (FontOrNull is not null)
                        {
                            Font.Color = SelectedColor;
                            string itemText = Items[itemIndex];
                            int itemCountForText = Items.Count;
                            Font.SetText(Window.AbsoluteLeft + WinLeft + (WinWidth * itemIndex / itemCountForText) + BorderWidth, Window.AbsoluteTop + WinTop + BorderHeight, text: itemText, lockedSurface);
                        }
                    }
                    else
                    {
                        int count = Items.Count;
                        int itemCountForLeft = Items.Count;
                        SizedRectangle rectangle = new(Window.AbsoluteLeft + WinLeft + (WinWidth * itemIndex / itemCountForLeft), Window.AbsoluteTop + WinTop, WinWidth / count, WinHeight);
                        _imageLibraryButton!.DrawHorizontalStrip(_imageLibraryIndexUp, area: rectangle, ref lockedSurface);
                        if (FontOrNull is not null)
                        {
                            Font.Color = Color;
                            string itemText = Items[itemIndex];
                            int itemCountForText = Items.Count;
                            Font.SetText(Window.AbsoluteLeft + WinLeft + (WinWidth * itemIndex / itemCountForText) + BorderWidth, Window.AbsoluteTop + WinTop + BorderHeight + 1, text: itemText, lockedSurface);
                        }
                    }
                }

                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(MenuBar)))
            {
                throw;
            }
        }
    }

    // AOWMenuBar.pas:206
    // { CheckMouseDown: a left click on an item selects it and shows its menus, or closes it when it
    //   was selected; a click outside the bar closes the selected item }
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            Redraw = true;
            if (button == MouseButton.Left)
            {
                int count = Items.Count;
                int itemIndex = (x - Window.AbsoluteLeft - WinLeft) / (WinWidth / count);
                if (itemIndex == Selected)
                {
                    Selected = -1;
                    RaiseChange();

                    IsDrawn = false;
                }
                else
                {
                    if (!_ignoreClickOnLastSelected || (itemIndex > -1 && itemIndex != _lastSelected))
                    {
                        Selected = itemIndex;
                        _lastSelected = itemIndex;
                        for (int i = 0, last = Menus.Count - 1; i <= last; i++)
                        {
                            Menu menu = Menus[i];
                            if (menu.OwnerItem == Selected)
                            {
                                menu.SetVisible(true);
                            }
                        }

                        RaiseChange();

                        IsDrawn = false;
                    }
                }
            }

            RaiseMouseDown(button, shift, x, y);
        }
        else
        {
            if (Selected > -1)
            {
                Selected = -1;
                IsDrawn = false;
            }
        }

        _ignoreClickOnLastSelected = false;
    }

    // AOWMenuBar.pas:251
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight && Valid && Visible)
        {
            Handled = true;
            RaiseMouseUp(button, shift, x, y);
        }
    }

    // AOWMenuBar.pas:264
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        base.CheckMouseMove(shift, x, y);
        Handled = false;
        if (x >= Window.AbsoluteLeft + WinLeft && x <= Window.AbsoluteLeft + WinLeft + WinWidth - 1 && y >= Window.AbsoluteTop + WinTop && y <= Window.AbsoluteTop + WinTop + WinHeight - 1)
        {
            Handled = true;
            RaiseMouseMove(shift, x, y);
        }
    }

    // AOWMenuBar.pas:277
    public override byte CheckKeyPress(byte key)
    {
        Handled = false;
        return key;
    }

    // AOWMenuBar.pas:131
    public void SetImageLibraryIndexUp(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexUp)
        {
            _imageLibraryIndexUp = imageIndex;
            Valid = false;
        }
    }

    // AOWMenuBar.pas:140
    public void SetImageLibraryIndexDown(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexDown)
        {
            _imageLibraryIndexDown = imageIndex;
            Valid = false;
        }
    }

    [Published]
    public DelphiStringList Items { get; }

    [Published]
    public int Selected { get; set; }

    [Published]
    public InterfaceImageLibrary? ImageLibraryButton
    {
        get => _imageLibraryButton;
        set
        {
            if (value != _imageLibraryButton)
            {
                Valid = false;
                _imageLibraryButton = value;
            }
        }
    }

    [Published]
    public int ImageLibraryIndexDown { get => _imageLibraryIndexDown; set => SetImageLibraryIndexDown(value); }

    [Published]
    public int ImageLibraryIndexUp { get => _imageLibraryIndexUp; set => SetImageLibraryIndexUp(value); }
}
