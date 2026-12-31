using System.Diagnostics.CodeAnalysis;
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

// { The AoWWinGeneric unit of aowInt.dpl: TAOWGenericWindow, the base window class that publishes
//   the window manager's settings (the ancestor of TAOWWindow, TAOWToolTip and TAOWMenu). }
// no fields of its own
public class GenericWindow(Component? owner) : BaseWindow(owner)
{
    // AoWWinGeneric.pas:45
    public override void SetOwner(UIComponent? newOwner)
    {
        base.SetOwner(newOwner);
        // The owner is a UIComponent. This window sits in a window manager, and the cast stays.
        base.WindowManager = (WindowManager?)OwnerComponent;
    }

    // AoWWinGeneric.pas:51
    public void SetCursor(int cursor)
    {
        if (cursor != base.Cursor)
        {
            base.Cursor = cursor;
            WindowCursor = cursor;
            RaiseChangeCursor();
        }
    }

    // AoWWinGeneric.pas:62
    public void SetDoubleBuffered(bool isDoubleBuffered)
    {
        if (isDoubleBuffered != base.DoubleBuffered)
        {
            IsDrawn = false;
            base.DoubleBuffered = isDoubleBuffered;
            if (!base.DoubleBuffered)
            {
                if (BackSurface is not null)
                {
                    BackSurface = null;
                }
            }
        }
    }

    [Published]
    [AllowNull]
    public override WindowManager WindowManager { get => base.WindowManager; set => SetManager(value); }

    [Published]
    public override int Cursor { get => base.Cursor; set => SetCursor(value); }

    [Published]
    public override bool DoubleBuffered { get => base.DoubleBuffered; set => SetDoubleBuffered(value); }
}
