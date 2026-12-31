using Aow.Game.Draw.Images;

namespace Aow.Game.UI.Controls;

// The open list is a part of the control. It lies below the field. On an image lower than 480 rows it lies above
// the field when it does not fit below, so the control moves its top up while the list is open (issue 778).
public sealed partial class ComboBox
{
    // The priority of the layout, while the control lies in front of the others for a list above the field.
    private int? _layoutPriority;

    private int AbsoluteFieldTop
        => Window.AbsoluteTop + WinTop + (_opensUpwards ? WinHeight - FieldHeight : 0);

    private int AbsoluteListTop
        => Window.AbsoluteTop + WinTop + (_opensUpwards ? 0 : FieldHeight);

    private int FieldHeight => ImageDraw.Required(_imageLibraryEdit, index: ILEIndex).Height;

    /// <summary>Closes a list that lies above the field, before the control gets another place.</summary>
    internal void CloseUpwardList()
    {
        if (_opensUpwards)
        {
            FoldList();
            _verticalScrollBar?.Visible = false;
        }
    }

    public override void ReAlign()
    {
        CloseUpwardList();
        base.ReAlign();
    }

    // The press that closes the list walks through the controls in their order, so the order changes after it.
    private void ReturnToLayoutPriority()
    {
        if (!_open && _layoutPriority is { } priority)
        {
            _layoutPriority = null;
            Priority = priority;
        }
    }

    private void FoldList()
    {
        _open = false;
        int fieldHeight = FieldHeight;
        if (_opensUpwards)
        {
            SetWinTopWithoutInvalidate(WinTop + WinHeight - fieldHeight);
            _opensUpwards = false;
        }

        SetWinHeightWithoutInvalidate(fieldHeight);
    }

    private void UnfoldList(int fieldHeight, int listHeight)
    {
        _opensUpwards = HasMoreRoomAbove(fieldHeight, listHeight: listHeight);
        if (_opensUpwards)
        {
            SetWinTopWithoutInvalidate(WinTop - listHeight);
            // The layout puts the controls above the field in front, because a list below never meets them.
            _layoutPriority ??= _priorityBeforeOpen;
            Priority = OwnerComponent!.Children.Max(control => control.Priority) + 1;
            _priorityBeforeOpen = Priority;
        }

        SetWinHeightWithoutInvalidate(fieldHeight + listHeight);
    }

    // Every panel around the control cuts the list off, and so does the image.
    private bool HasMoreRoomAbove(int fieldHeight, int listHeight)
    {
        int fieldTop = Window.AbsoluteTop + WinTop;
        int top = 0;
        int bottom = int.MaxValue;
        WindowManager? manager = null;
        for (UIComponent? owner = OwnerComponent; owner is not null; owner = owner.OwnerComponent)
        {
            manager = owner as WindowManager;
            top = Math.Max(top, val2: owner.AbsoluteTop);
            bottom = Math.Min(bottom, val2: owner.AbsoluteTop + owner.WinHeight);
        }

        int listTop = fieldTop + fieldHeight;
        return manager is { IsSmallImage: true } && listTop + listHeight > bottom && fieldTop - top > bottom - listTop;
    }
}
