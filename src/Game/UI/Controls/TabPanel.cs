// Translated from AoWTabPanel.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// { The AoWTabPanel unit of aowInt.dpl: TAOWTabPanel, a row of tabs, one per item, in a window.
//   Clicking a tab selects it; the panels (TAOWPanel) whose TabPanel is this control are shown when
//   their OwnerItem is the selected tab and hidden otherwise. }
// Fields: FItems, FSelected, FILButton, FBorderHeightSelected (the text offset of the selected
// tab), FILIndexUp, FILIndexDown, FPanels (the TAOWPanel objects of the tabs)
public sealed partial class TabPanel : Control
{
    private int _selected;
    private InterfaceImageLibrary? _imageLibraryButton;
    private int _imageLibraryIndexUp;
    private int _imageLibraryIndexDown;

    public List<Panel> Panels { get; }

    // AoWTabPanel.pas:62
    public TabPanel(Component owner) : base(owner)
    {
        Items = new DelphiStringList
        {
            OnChange = OnChangeText
        };
        Panels = [];
    }

    // AoWTabPanel.pas:70
    public override void Dispose()
    {
        foreach (Panel panel in Panels)
        {
            WindowControl window = panel;
            window.DetachMenuBar();
        }

        Panels.Clear();
        base.Dispose();
    }

    // AoWTabPanel.pas:112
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

        if (_imageLibraryButton is not null && FontOrNull is not null)
        {
            Valid = true;
        }

        base.Validate();
    }

    // AoWTabPanel.pas:123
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
        if (Items.Count <= _selected)
        {
            _selected = Items.Count - 1;
        }

        base.SetSize();
    }

    // AoWTabPanel.pas:164
    // { Draw: the tabs side by side in equal shares of the width, the text centered; the selected tab
    //   with the down image and its text BorderHeightSelected pixels down }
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
                    if (itemIndex != _selected)
                    {
                        int count = Items.Count;
                        int itemCountForLeft = Items.Count;
                        SizedRectangle rectangle = new(Window.AbsoluteLeft + WinLeft + (WinWidth * itemIndex / itemCountForLeft), Window.AbsoluteTop + WinTop, WinWidth / count, WinHeight);
                        // Validate accepts the control, and picks its style, by the libraries that it has.
                        _imageLibraryButton!.DrawHorizontalStrip(_imageLibraryIndexUp, area: rectangle, ref lockedSurface);
                        if (FontOrNull is not null)
                        {
                            Font.Color = SelectedColor;
                            string itemForWidth = Items[itemIndex];
                            int textWidth = Font.GetTextWidth(itemForWidth);
                            int itemCountForText = Items.Count;
                            string itemForDraw = Items[itemIndex];
                            Font.SetText(Window.AbsoluteLeft + WinLeft + (WinWidth * ((2 * itemIndex) + 1) / (2 * itemCountForText)) - (textWidth / 2), Window.AbsoluteTop + WinTop + BorderHeight, text: itemForDraw, lockedSurface);
                        }
                    }
                    else
                    {
                        int count = Items.Count;
                        int itemCountForLeft = Items.Count;
                        SizedRectangle rectangle = new(Window.AbsoluteLeft + WinLeft + (WinWidth * itemIndex / itemCountForLeft), Window.AbsoluteTop + WinTop, WinWidth / count, WinHeight);
                        _imageLibraryButton!.DrawHorizontalStrip(_imageLibraryIndexDown, area: rectangle, ref lockedSurface);
                        if (FontOrNull is not null)
                        {
                            Font.Color = Color;
                            string itemForWidth = Items[itemIndex];
                            int textWidth = Font.GetTextWidth(itemForWidth);
                            int itemCountForText = Items.Count;
                            string itemForDraw = Items[itemIndex];
                            Font.SetText(Window.AbsoluteLeft + WinLeft + (WinWidth * ((2 * itemIndex) + 1) / (2 * itemCountForText)) - (textWidth / 2), Window.AbsoluteTop + WinTop + BorderHeightSelected, text: itemForDraw, lockedSurface);
                        }
                    }
                }

                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(TabPanel)))
            {
                throw;
            }
        }
    }

    // AoWTabPanel.pas:211
    // { CheckMouseDown: a left click on a tab selects it }
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            if (button == MouseButton.Left)
            {
                int count = Items.Count;
                SetIndex((x - Window.AbsoluteLeft - WinLeft) / (WinWidth / count));
            }

            RaiseMouseDown(button, shift, x, y);
        }
    }

    // AoWTabPanel.pas:226
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight && Valid && Visible)
        {
            Handled = true;
            RaiseMouseUp(button, shift, x, y);
        }
    }

    // AoWTabPanel.pas:239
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

    // AoWTabPanel.pas:252
    public override byte CheckKeyPress(byte key)
    {
        Handled = false;
        return key;
    }

    // AoWTabPanel.pas:94
    public void SetImageLibraryIndexUp(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexUp)
        {
            _imageLibraryIndexUp = imageIndex;
            Valid = false;
        }
    }

    // AoWTabPanel.pas:103
    public void SetImageLibraryIndexDown(int imageIndex)
    {
        if (imageIndex != _imageLibraryIndexDown)
        {
            _imageLibraryIndexDown = imageIndex;
            Valid = false;
        }
    }

    // AoWTabPanel.pas:143
    // { SetIndex selects a tab: the panels of the tab are shown, the others hidden }
    public void SetIndex(int index)
    {
        if (index != _selected)
        {
            _selected = index;
            for (int i = 0, last = Panels.Count - 1; i <= last; i++)
            {
                Panel component = Panels[i];
                if (component.OwnerItem == _selected)
                {
                    component.SetVisible(true);
                }
                else
                {
                    component.SetVisible(false);
                }
            }

            RaiseChange();

            IsDrawn = false;
        }
    }

    [Published]
    public DelphiStringList Items { get; }

    [Published]
    public int Selected { get => _selected; set => SetIndex(value); }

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

    [Published]
    public int BorderHeightSelected { get; set; }
}
