using System.Collections.Immutable;
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

// The second layout of a window or a panel, for a small image (WindowManager.IsSmallImage, issue 778). The window
// notices in Setup that the image has another size. It takes the changes for the old image back, and makes
// those for the new one.
public partial class BaseWindow
{
    /// <summary>
    /// Changes this window or panel for a small image, with plain assignments to WinLeft, WinTop, WinWidth,
    /// WinHeight, the size limits, Visible and Alignment of itself and of the controls in it. It starts from the full
    /// layout each time, also when a small image gets another small size. The window takes the assignments back
    /// itself, except a value that the game changed since. What is not on that list belongs to
    /// <see cref="LayoutSwitched"/>.
    /// </summary>
    public Action? SmallLayout { get; set; }

    /// <summary>
    /// Raised when the window has taken its place on a small image of another size, or on a full image after a
    /// small one. The sizes of the visible controls are the new ones.
    /// </summary>
    public event EventHandler? LayoutSwitched;

    /// <summary>
    /// For the <see cref="SmallLayout"/> of a full screen page of the title window, which is never lower than 480
    /// rows otherwise. The page gets the height of the image, so a control that is bound to its lower edge or to its
    /// middle is on the image.
    /// </summary>
    public void TakeImageHeight() => MinHeight = 0;

    private ImageSize _followedImage;
    private bool _followsSmallImage;
    private readonly List<LayoutChange> _smallChanges = [];

    private protected void RaiseLayoutSwitched() => LayoutSwitched?.Invoke(this, e: EventArgs.Empty);

    // Tells whether the window changed its layout.
    private protected bool FollowImage(WindowManager? manager)
    {
        if (manager is null)
        {
            return false;
        }

        ImageSize image = new(manager.WinWidth, manager.WinHeight);
        if (_followedImage == image)
        {
            return false;
        }

        bool isFirstImage = _followedImage == default;
        _followedImage = image;
        bool followedSmallImage = _followsSmallImage;
        _followsSmallImage = manager.IsSmallImage;
        if (!followedSmallImage && !_followsSmallImage)
        {
            return false;
        }

        UndoSmallChanges();
        if (_followsSmallImage && SmallLayout is not null)
        {
            MakeSmallChanges(SmallLayout);
        }

        // The first image is not another one, so a window that has its size and its place keeps them.
        if (!isFirstImage || _smallChanges.Count > 0)
        {
            Sized = false;
            Aligned = false;
        }

        return true;
    }

    private void MakeSmallChanges(Action smallLayout)
    {
        List<(UIComponent Control, object[] Values)> full = [];
        ReadLayout(this, layout: full);
        try
        {
            smallLayout();
        }
        catch (Exception error) when (DrawFault.Record(error, itemKind: nameof(SmallLayout)))
        {
            // The changes up to the error stay, and the next image takes them back.
        }

        foreach ((UIComponent control, object[] values) in full)
        {
            for (int i = 0; i < s_layoutValues.Length; i++)
            {
                object small = s_layoutValues[i].Read(control);
                if (!small.Equals(values[i]))
                {
                    _smallChanges.Add(new LayoutChange(control, value: s_layoutValues[i], full: values[i], small: small));
                }
            }
        }
    }

    private static void ReadLayout(UIComponent control, List<(UIComponent Control, object[] Values)> layout)
    {
        layout.Add((control, [.. s_layoutValues.Select(value => value.Read(control))]));
        foreach (UIComponent child in control.Children)
        {
            ReadLayout(child, layout: layout);
        }
    }

    // The panels go first, because a panel can have made a change on top of one of its window.
    private void UndoSmallChanges()
    {
        foreach (BaseWindow panel in Children.OfType<BaseWindow>())
        {
            panel.UndoSmallChanges();
            // The panel makes its own changes again when its turn comes.
            panel._followedImage = default;
            panel.Sized = false;
            panel.Aligned = false;
        }

        // Such a list holds the top of its control at another place than the layout.
        foreach (ComboBox comboBox in Children.OfType<ComboBox>())
        {
            comboBox.CloseUpwardList();
        }

        foreach (LayoutChange change in Enumerable.Reverse(_smallChanges))
        {
            if (change.Value.Read(change.Control).Equals(change.Small))
            {
                change.Value.Write(change.Control, change.Full);
            }
        }

        _smallChanges.Clear();
    }

    // SetSize writes the place and the size that fit into the image over the ones of the window. On a small image
    // the window keeps those in mind and gets them back with a larger image.
    private protected void FitLeft(int left)
    {
        KeepFull(s_left, fitting: left);
        SetWinLeftWithoutInvalidate(left);
    }

    private protected void FitTop(int top)
    {
        KeepFull(s_top, fitting: top);
        SetWinTopWithoutInvalidate(top);
    }

    private protected void FitWidth(int width)
    {
        KeepFull(s_width, fitting: width);
        SetWinWidthWithoutInvalidate(width);
    }

    private protected void FitHeight(int height)
    {
        KeepFull(s_height, fitting: height);
        SetWinHeightWithoutInvalidate(height);
    }

    private void KeepFull(LayoutValue value, int fitting)
    {
        if (!_followsSmallImage)
        {
            return;
        }

        object full = value.Read(this);
        int index = _smallChanges.FindIndex(change => change.Control == this && change.Value == value);
        if (index >= 0)
        {
            // A value that the game set after the last change is the full one from now on.
            full = _smallChanges[index].Small.Equals(full) ? _smallChanges[index].Full : full;
            _smallChanges.RemoveAt(index);
        }

        _smallChanges.Add(new LayoutChange(this, value: value, full: full, small: fitting));
    }

    private readonly record struct ImageSize(int Width, int Height);

    // These two are classes and not records, because nothing compares or hashes them by their content (issue 417).
    private sealed class LayoutChange(UIComponent control, LayoutValue value, object full, object small)
    {
        public UIComponent Control { get; } = control;
        public LayoutValue Value { get; } = value;
        public object Full { get; } = full;
        public object Small { get; } = small;
    }

    private sealed class LayoutValue(Func<UIComponent, object> read, Action<UIComponent, object> write)
    {
        public Func<UIComponent, object> Read { get; } = read;
        public Action<UIComponent, object> Write { get; } = write;
    }

    private static readonly LayoutValue s_left = new(control => control.WinLeft, write: (control, value) => control.WinLeft = (int)value);
    private static readonly LayoutValue s_top = new(control => control.WinTop, write: (control, value) => control.WinTop = (int)value);
    private static readonly LayoutValue s_width = new(control => control.WinWidth, write: (control, value) => control.WinWidth = (int)value);
    private static readonly LayoutValue s_height = new(control => control.WinHeight, write: (control, value) => control.WinHeight = (int)value);

    // A limit of a window or a panel. Another control has none.
    private static LayoutValue Limit(Func<WindowControl, int> read, Action<WindowControl, int> write)
        => new(control => control is WindowControl window ? read(window) : 0, write: (control, value) => write((WindowControl)control, (int)value));

    private static readonly ImmutableArray<LayoutValue> s_layoutValues =
    [
        s_left,
        s_top,
        s_width,
        s_height,
        Limit(window => window.MinWidth, write: (window, value) => window.MinWidth = value),
        Limit(window => window.MinHeight, write: (window, value) => window.MinHeight = value),
        Limit(window => window.MaxWidth, write: (window, value) => window.MaxWidth = value),
        Limit(window => window.MaxHeight, write: (window, value) => window.MaxHeight = value),
        new(control => control.Visible, write: (control, value) => control.Visible = (bool)value),
        new(control => control.Alignment.AlignWidth, write: (control, value) => control.Alignment.AlignWidth = (AlignWidth)value),
        new(control => control.Alignment.AlignHeight, write: (control, value) => control.Alignment.AlignHeight = (AlignHeight)value),
        new(control => control.Alignment.WidthPercent, write: (control, value) => control.Alignment.WidthPercent = (int)value),
        new(control => control.Alignment.HeightPercent, write: (control, value) => control.Alignment.HeightPercent = (int)value),
        new(control => control.Alignment.LeftOffsetPercent, write: (control, value) => control.Alignment.LeftOffsetPercent = (int)value),
        new(control => control.Alignment.RightOffsetPercent, write: (control, value) => control.Alignment.RightOffsetPercent = (int)value),
        new(control => control.Alignment.TopOffsetPercent, write: (control, value) => control.Alignment.TopOffsetPercent = (int)value),
        new(control => control.Alignment.BottomOffsetPercent, write: (control, value) => control.Alignment.BottomOffsetPercent = (int)value),
        new(control => control.Alignment.LeftOffset, write: (control, value) => control.Alignment.LeftOffset = (int)value),
        new(control => control.Alignment.RightOffset, write: (control, value) => control.Alignment.RightOffset = (int)value),
        new(control => control.Alignment.TopOffset, write: (control, value) => control.Alignment.TopOffset = (int)value),
        new(control => control.Alignment.BottomOffset, write: (control, value) => control.Alignment.BottomOffset = (int)value),
    ];
}
