// Translated from AoWComp.pas.
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Graphics;
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// Fields: Color, SelectedColor, Valid (Validate found everything it needs), Aligned, Sized,
// _cursor, OnDraw, OnPreDraw, OnMouseDown, OnMouseUp, OnMouseMove, OnKeyPress,
// FOnKeyDown, FOnChange, FMouseDown, FVisible, FHandled (a Check* method consumed the input),
// _winWidth, _winHeight, _winLeft, _winTop, _font, _text, Redraw, _borderWidth,
// FBorderHeight, FPriority, FDrawn (the component is drawn as it is now), FFirstDraw, FMouseIn,
// ToolTipCount, _radioIndex, _checked, _ownerItem, OnUpdate, _captureInput, OnDebugMessage,
// OwnerComponent, Children (sorted by _priority), _alignment, _masked, BlitList, DrawList
// (DirtyRectangle), BlitCount, DrawCount, ToolTipLeft, OldRectangle, Hidden, _doubleBuffered,
// SurfaceValid
public partial class UIComponent(Rtl.Component? owner) : Rtl.Component(owner)
{
    public virtual Color Color
    {
        get;
        set
        {
            field = value;
            IsDrawn = false;
        }
    }

    public virtual Color SelectedColor
    {
        get;
        set
        {
            field = value;
            IsDrawn = false;
        }
    }

    // Set on a check box that gives an order, or on a panel of such boxes.
    internal bool RequiresTap { get; set; }

    public bool Valid { get; set; }
    public bool Aligned { get; set; }
    public bool Sized { get; set; }

    [Published]
    public virtual int Cursor { get; set; }

    [Published]
    public event EventHandler<SurfaceEventArgs>? Drawn;

    protected void RaiseDraw(LockedSurface lockedSurface) => Drawn?.Invoke(this, e: new SurfaceEventArgs { Surface = lockedSurface });

    [Published]
    public event EventHandler<SurfaceEventArgs>? Drawing;

    protected void RaisePreDraw(LockedSurface lockedSurface) => Drawing?.Invoke(this, e: new SurfaceEventArgs { Surface = lockedSurface });

    [Published]
    public event EventHandler<MouseEventArgs>? MousePressed;

    protected void RaiseMouseDown(MouseButton button, ShiftStates shift, int x, int y) => MousePressed?.Invoke(this, e: new MouseEventArgs { Button = button, Shift = shift, X = x, Y = y });

    [Published]
    public event EventHandler<MouseEventArgs>? MouseReleased;

    protected void RaiseMouseUp(MouseButton button, ShiftStates shift, int x, int y) => MouseReleased?.Invoke(this, e: new MouseEventArgs { Button = button, Shift = shift, X = x, Y = y });

    [Published]
    public event EventHandler<MouseMoveEventArgs>? MouseMoved;

    protected void RaiseMouseMove(ShiftStates shift, int x, int y) => MouseMoved?.Invoke(this, e: new MouseMoveEventArgs { Shift = shift, X = x, Y = y });

    [Published]
    public event EventHandler<CharacterEventArgs>? CharacterTyped;

    // Raises the event and returns the character that the handlers leave.
    protected byte RaiseKeyPress(byte key)
    {
        if (CharacterTyped is null)
        {
            return key;
        }

        CharacterEventArgs e = new() { Character = key };
        CharacterTyped(this, e);
        return e.Character;
    }

    [Published]
    public event EventHandler<KeyEventArgs>? KeyPressed;

    // Raises the event and returns the key that the handlers leave.
    protected VirtualKey RaiseKeyDown(VirtualKey key, ShiftStates shift)
    {
        if (KeyPressed is null)
        {
            return key;
        }

        KeyEventArgs e = new() { Key = key, Shift = shift };
        KeyPressed(this, e);
        return e.Key;
    }

    public event EventHandler? Changed;

    internal void RaiseChange() => Changed?.Invoke(this, e: EventArgs.Empty);

    public bool IsMouseDown { get; protected set; }

    private bool _visible = true;

    public bool Handled { get; set; }

    private int _winWidth;
    private int _winHeight;
    private int _winLeft;
    private int _winTop;

    // The layout sets it. A control that writes no text has none.
    [Published]
    [AllowNull]
    public virtual ImageLibraryFont Font { get; set; }

    public ImageLibraryFont? FontOrNull => Font;

    [Published]
    public virtual string Text { get; set; } = "";

    public bool Redraw { get; set; }

    [Published]
    public int BorderWidth { get; set; }

    [Published]
    public int BorderHeight { get; set; }

    private int _priority;

    public bool IsDrawn { get; set; }
    public bool FirstDraw { get; set; } = true;
    public bool MouseIn { get; protected set; }
    public int ToolTipCount { get; protected set; }

    [Published]
    public int RadioIndex { get; set; }

    [Published]
    public virtual bool Checked { get; set; }

    [Published]
    public int OwnerItem { get; set; }

    [Published]
    public event EventHandler? Updated;

    protected virtual void RaiseUpdate() => Updated?.Invoke(this, e: EventArgs.Empty);

    // Nothing in the port raises OnDebugMessage. The bound handler is kept.
    [SuppressMessage("Style", "IDE0052:Remove unread private members", Justification = "Public event OnDebugMessage keeps this backing field until the port raises it.")]
    private AoWOnDebugEvent? _onDebugMessage;

    [Published]
    public event AoWOnDebugEvent? DebugMessageWritten { add => _onDebugMessage += value; remove => _onDebugMessage -= value; }

    public List<UIComponent> Children { get; init; } = [];

    // The height of a line of a list, a menu or a text until something gives it another one.
    private protected const int DefaultLineHeight = 10;

    public List<DirtyRectangle> BlitList { get; } = [];
    public List<DirtyRectangle> DrawList { get; } = [];
    public int BlitCount { get; protected set; }
    public int DrawCount { get; protected set; }
    public int ToolTipLeft { get; protected set; }

    public SizedRectangle OldRectangle { get; protected set; }

    public bool IsHidden { get; set; }

    [Published]
    public virtual bool DoubleBuffered { get; set; }

    public bool SurfaceValid { get; set; }

    // AoWComp.pas:233
    public override void Dispose()
    {
        SetOwner(null);
        while (Children.Count > 0)
        {
            // No slot of the child list is empty.
            Children[0].SetOwner(null);
        }

        BlitList.Clear();
        DrawList.Clear();
        base.Dispose();
    }

    // AoWComp.pas:251
    public virtual void OnChangeText(object sender) => Sized = false;

    // AoWComp.pas:300
    public virtual void Validate()
    {
        Sized = false;
        Aligned = false;
        foreach (UIComponent? component in Children)
        {
            // No slot of the child list is empty.
            component.Valid = false;
        }
    }

    // AoWComp.pas:678
    public virtual void SetSize()
    {
        Sized = true;
        IsDrawn = false;
        BlitCount = 0;
        DrawCount = 0;
        foreach (UIComponent? component in Children)
        {
            // No slot of the child list is empty.
            component.Aligned = false;
        }
    }

    // AoWComp.pas:690
    public virtual void ReAlign()
    {
        if (OwnerComponent is not null && (Alignment.AlignWidth != AlignWidth.None || Alignment.AlignHeight != AlignHeight.None))
        {
            switch (Alignment.AlignWidth)
            {
                case AlignWidth.Left:
                    _winLeft = (OwnerComponent._winWidth * Alignment.LeftOffsetPercent / 100) + Alignment.LeftOffset;
                    if (Alignment.WidthPercent > 0)
                    {
                        _winWidth = OwnerComponent._winWidth * Alignment.WidthPercent / 100;
                    }

                    break;
                case AlignWidth.Right:
                    if (Alignment.WidthPercent > 0)
                    {
                        _winWidth = OwnerComponent._winWidth * Alignment.WidthPercent / 100;
                    }

                    _winLeft = OwnerComponent._winWidth - Alignment.RightOffset - _winWidth - (OwnerComponent._winWidth * Alignment.RightOffsetPercent / 100);
                    break;
                case AlignWidth.Both:
                    _winLeft = (OwnerComponent._winWidth * Alignment.LeftOffsetPercent / 100) + Alignment.LeftOffset;
                    _winWidth = OwnerComponent._winWidth - _winLeft - Alignment.RightOffset - (OwnerComponent._winWidth * Alignment.RightOffsetPercent / 100);
                    break;
                case AlignWidth.Center:
                    _winLeft = (OwnerComponent._winWidth / 2) - (_winWidth / 2);
                    break;
                case AlignWidth.None:
                default:
                    break;
            }

            switch (Alignment.AlignHeight)
            {
                case AlignHeight.Top:
                    _winTop = (OwnerComponent.ContentHeight * Alignment.TopOffsetPercent / 100) + Alignment.TopOffset;
                    if (Alignment.HeightPercent > 0)
                    {
                        _winHeight = OwnerComponent.ContentHeight * Alignment.HeightPercent / 100;
                    }

                    break;
                case AlignHeight.Bottom:
                    if (Alignment.HeightPercent > 0)
                    {
                        _winHeight = OwnerComponent.ContentHeight * Alignment.HeightPercent / 100;
                    }

                    _winTop = OwnerComponent.ContentHeight - Alignment.BottomOffset - _winHeight - (OwnerComponent.ContentHeight * Alignment.BottomOffsetPercent / 100);
                    break;
                case AlignHeight.Both:
                    _winTop = (OwnerComponent.ContentHeight * Alignment.TopOffsetPercent / 100) + Alignment.TopOffset;
                    _winHeight = OwnerComponent.ContentHeight - _winTop - Alignment.BottomOffset - (OwnerComponent.ContentHeight * Alignment.BottomOffsetPercent / 100);
                    break;
                case AlignHeight.Center:
                    _winTop = (OwnerComponent.ContentHeight / 2) - (_winHeight / 2);
                    break;
                case AlignHeight.None:
                default:
                    break;
            }
        }

        Aligned = true;
        Sized = false;
        foreach (UIComponent? component in Children)
        {
            // No slot of the child list is empty.
            component.Aligned = false;
        }
    }

    // AoWComp.pas:753
    // { Setup brings the component up to date: Validate, SetSize and ReAlign when their flag is clear,
    //   then Setup of every visible child; an exception in any step is reported in a message box }
    // A tick records the kind Update (deviations.md section 130).
    public virtual void Setup()
    {
        if (_visible)
        {
            try
            {
                if (!Valid)
                {
                    Validate();
                }
            }
            catch (Exception error)
            {
                if (!DrawFault.Record(error, itemKind: "Update"))
                {
                    throw;
                }
            }

            if (Valid)
            {
                try
                {
                    if (!Sized)
                    {
                        SetSize();
                    }
                }
                catch (Exception error)
                {
                    if (!DrawFault.Record(error, itemKind: "Update"))
                    {
                        throw;
                    }
                }

                try
                {
                    if (!Aligned)
                    {
                        ReAlign();
                    }
                }
                catch (Exception error)
                {
                    if (!DrawFault.Record(error, itemKind: "Update"))
                    {
                        throw;
                    }
                }

                try
                {
                    if (!Sized)
                    {
                        SetSize();
                    }
                }
                catch (Exception error)
                {
                    if (!DrawFault.Record(error, itemKind: "Update"))
                    {
                        throw;
                    }
                }

                try
                {
                    for (int i = 0, last = Children.Count - 1; i <= last; i++)
                    {
                        // No slot of the child list is empty.
                        if (Children[i]._visible)
                        {
                            Children[i].Setup();
                        }
                    }
                }
                catch (Exception error)
                {
                    if (!DrawFault.Record(error, itemKind: "Update"))
                    {
                        throw;
                    }
                }
            }
        }
    }

    // AoWComp.pas:796. A tick records the kind Update (deviations.md section 130).
    public virtual void Update()
    {
        try
        {
            if (Valid && _visible)
            {
                RaiseUpdate();

                for (int i = Children.Count - 1; i >= 0; i--)
                {
                    // No slot of the child list is empty.
                    Children[i].Update();
                }

                if (!Valid || !Aligned || !Sized)
                {
                    Setup();
                }
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: "Update"))
            {
                throw;
            }
        }
    }

    // AoWComp.pas:202
    public virtual void ClearDrawList()
    {
        DrawCount = 0;
        foreach (UIComponent? component in Children)
        {
            // No slot of the child list is empty.
            if (component._visible)
            {
                component.ClearDrawList();
            }
        }
    }

    // AoWComp.pas:212
    public virtual void ClearBlitList()
    {
        BlitCount = 0;
        foreach (UIComponent? component in Children)
        {
            // No slot of the child list is empty.
            if (component._visible)
            {
                component.ClearBlitList();
            }
        }
    }

    // AoWComp.pas:576
    // The three rectangle methods return the rectangle as the lists cut it. A walk over several windows goes on
    // with the cut rectangle.
    public virtual Rect InvalidateRectangle(int index, Rect rectangle, UIComponent? sender) => rectangle;

    // AoWComp.pas:314
    // { AddBltRect adds ARect to the rectangles to blit, clipped against the rectangles already in the
    //   list so that no two overlap: the parts of ARect that another rectangle covers are cut off (a
    //   cut that leaves two pieces adds one of them as a new rectangle), and an old rectangle that ARect
    //   covers on one side is trimmed or emptied. }
    public virtual Rect AddBlitRectangle(Rect rectangle, UIComponent? sender)
    {
        if (Valid && _visible)
        {
            int count = BlitCount;
            bool isUncovered = true;
            if (rectangle.Left < 0)
            {
                rectangle.Left = 0;
            }

            if (rectangle.Top < 0)
            {
                rectangle.Top = 0;
            }

            DirtyRectangle entry;
            if (rectangle.Right < rectangle.Left || rectangle.Bottom < rectangle.Top)
            {
                isUncovered = false;
            }
            else
            {
                int listIndex = 0;
                while (listIndex < count && isUncovered)
                {
                    entry = BlitList[listIndex];
                    if (rectangle.Right >= entry.Rectangle.Left && rectangle.Left <= entry.Rectangle.Right && rectangle.Bottom >= entry.Rectangle.Top && rectangle.Top <= entry.Rectangle.Bottom)
                    {
                        DirtyRectangle piece;
                        if (entry.Rectangle.Left <= rectangle.Left)
                        {
                            if (rectangle.Right <= entry.Rectangle.Right)
                            {
                                if (rectangle.Top >= entry.Rectangle.Top)
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        isUncovered = false;
                                    }
                                    else
                                    {
                                        rectangle.Top = entry.Rectangle.Bottom + 1;
                                    }
                                }
                                else
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        rectangle.Bottom = entry.Rectangle.Top - 1;
                                    }
                                    else
                                    {
                                        if (BlitCount == BlitList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            BlitList.Add(dirtyRectangle);
                                        }

                                        piece = BlitList[BlitCount];
                                        piece.Rectangle = new Rect(rectangle.Left, rectangle.Top, rectangle.Right, entry.Rectangle.Top - 1);
                                        BlitCount += 1;
                                        rectangle.Top = entry.Rectangle.Bottom + 1;
                                    }
                                }
                            }
                            else
                            {
                                if (rectangle.Top >= entry.Rectangle.Top)
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        rectangle.Left = entry.Rectangle.Right + 1;
                                    }
                                    else
                                    {
                                        if (BlitCount == BlitList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            BlitList.Add(dirtyRectangle);
                                        }

                                        piece = BlitList[BlitCount];
                                        piece.Rectangle = new Rect(rectangle.Left, entry.Rectangle.Bottom + 1, entry.Rectangle.Right, rectangle.Bottom);
                                        BlitCount += 1;
                                        rectangle.Left = entry.Rectangle.Right + 1;
                                    }
                                }
                                else
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        if (BlitCount == BlitList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            BlitList.Add(dirtyRectangle);
                                        }

                                        piece = BlitList[BlitCount];
                                        piece.Rectangle = new Rect(rectangle.Left, rectangle.Top, entry.Rectangle.Right, entry.Rectangle.Top - 1);
                                        BlitCount += 1;
                                        rectangle.Left = entry.Rectangle.Right + 1;
                                    }
                                    else
                                    {
                                        Rect leftRemainder = entry.Rectangle;
                                        leftRemainder.Right = rectangle.Left - 1;
                                        entry.Rectangle = leftRemainder;
                                    }
                                }
                            }
                        }
                        else
                        {
                            if (rectangle.Right <= entry.Rectangle.Right)
                            {
                                if (rectangle.Top >= entry.Rectangle.Top)
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        rectangle.Right = entry.Rectangle.Left - 1;
                                    }
                                    else
                                    {
                                        if (BlitCount == BlitList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            BlitList.Add(dirtyRectangle);
                                        }

                                        piece = BlitList[BlitCount];
                                        piece.Rectangle = new Rect(entry.Rectangle.Left, entry.Rectangle.Bottom + 1, rectangle.Right, rectangle.Bottom);
                                        BlitCount += 1;
                                        rectangle.Right = entry.Rectangle.Left - 1;
                                    }
                                }
                                else
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        if (BlitCount == BlitList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            BlitList.Add(dirtyRectangle);
                                        }

                                        piece = BlitList[BlitCount];
                                        piece.Rectangle = new Rect(entry.Rectangle.Left, rectangle.Top, rectangle.Right, entry.Rectangle.Top - 1);
                                        BlitCount += 1;
                                        rectangle.Right = entry.Rectangle.Left - 1;
                                    }
                                    else
                                    {
                                        Rect rightRemainder = entry.Rectangle;
                                        rightRemainder.Left = rectangle.Right + 1;
                                        entry.Rectangle = rightRemainder;
                                    }
                                }
                            }
                            else
                            {
                                if (rectangle.Top >= entry.Rectangle.Top)
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        if (BlitCount == BlitList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            BlitList.Add(dirtyRectangle);
                                        }

                                        piece = BlitList[BlitCount];
                                        piece.Rectangle = new Rect(rectangle.Left, rectangle.Top, entry.Rectangle.Left - 1, rectangle.Bottom);
                                        BlitCount += 1;
                                        rectangle.Left = entry.Rectangle.Right + 1;
                                    }
                                    else
                                    {
                                        Rect topRemainder = entry.Rectangle;
                                        topRemainder.Bottom = rectangle.Top - 1;
                                        entry.Rectangle = topRemainder;
                                    }
                                }
                                else
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        Rect bottomRemainder = entry.Rectangle;
                                        bottomRemainder.Top = rectangle.Bottom + 1;
                                        entry.Rectangle = bottomRemainder;
                                    }
                                    else
                                    {
                                        entry.Rectangle = new Rect(0, 0, 0, 0);
                                    }
                                }
                            }
                        }
                    }

                    listIndex += 1;
                }
            }

            if (isUncovered)
            {
                if (BlitCount == BlitList.Count)
                {
                    DirtyRectangle dirtyRectangle = new();
                    BlitList.Add(dirtyRectangle);
                }

                entry = BlitList[BlitCount];
                entry.Rectangle = rectangle;
                BlitCount += 1;
            }
        }

        return rectangle;
    }

    // AoWComp.pas:445
    // { AddDrawRect: the same for the rectangles to redraw; the rectangle added last records Sender }
    public virtual Rect AddDrawRectangle(Rect rectangle, UIComponent? sender)
    {
        if (Valid && _visible)
        {
            int count = DrawCount;
            bool isUncovered = true;
            if (rectangle.Left < 0)
            {
                rectangle.Left = 0;
            }

            if (rectangle.Top < 0)
            {
                rectangle.Top = 0;
            }

            DirtyRectangle entry;
            if (rectangle.Right < rectangle.Left || rectangle.Bottom < rectangle.Top)
            {
                isUncovered = false;
            }
            else
            {
                int listIndex = 0;
                while (listIndex < count && isUncovered)
                {
                    entry = DrawList[listIndex];
                    if (rectangle.Right >= entry.Rectangle.Left && rectangle.Left <= entry.Rectangle.Right && rectangle.Bottom >= entry.Rectangle.Top && rectangle.Top <= entry.Rectangle.Bottom)
                    {
                        DirtyRectangle piece;
                        if (entry.Rectangle.Left <= rectangle.Left)
                        {
                            if (rectangle.Right <= entry.Rectangle.Right)
                            {
                                if (rectangle.Top >= entry.Rectangle.Top)
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        isUncovered = false;
                                    }
                                    else
                                    {
                                        rectangle.Top = entry.Rectangle.Bottom + 1;
                                    }
                                }
                                else
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        rectangle.Bottom = entry.Rectangle.Top - 1;
                                    }
                                    else
                                    {
                                        if (DrawCount == DrawList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            DrawList.Add(dirtyRectangle);
                                        }

                                        piece = DrawList[DrawCount];
                                        piece.Rectangle = new Rect(rectangle.Left, rectangle.Top, rectangle.Right, entry.Rectangle.Top - 1);
                                        DrawCount += 1;
                                        rectangle.Top = entry.Rectangle.Bottom + 1;
                                    }
                                }
                            }
                            else
                            {
                                if (rectangle.Top >= entry.Rectangle.Top)
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        rectangle.Left = entry.Rectangle.Right + 1;
                                    }
                                    else
                                    {
                                        if (DrawCount == DrawList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            DrawList.Add(dirtyRectangle);
                                        }

                                        piece = DrawList[DrawCount];
                                        piece.Rectangle = new Rect(rectangle.Left, entry.Rectangle.Bottom + 1, entry.Rectangle.Right, rectangle.Bottom);
                                        DrawCount += 1;
                                        rectangle.Left = entry.Rectangle.Right + 1;
                                    }
                                }
                                else
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        if (DrawCount == DrawList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            DrawList.Add(dirtyRectangle);
                                        }

                                        piece = DrawList[DrawCount];
                                        piece.Rectangle = new Rect(rectangle.Left, rectangle.Top, entry.Rectangle.Right, entry.Rectangle.Top - 1);
                                        DrawCount += 1;
                                        rectangle.Left = entry.Rectangle.Right + 1;
                                    }
                                    else
                                    {
                                        Rect leftRemainder = entry.Rectangle;
                                        leftRemainder.Right = rectangle.Left - 1;
                                        entry.Rectangle = leftRemainder;
                                    }
                                }
                            }
                        }
                        else
                        {
                            if (rectangle.Right <= entry.Rectangle.Right)
                            {
                                if (rectangle.Top >= entry.Rectangle.Top)
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        rectangle.Right = entry.Rectangle.Left - 1;
                                    }
                                    else
                                    {
                                        if (DrawCount == DrawList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            DrawList.Add(dirtyRectangle);
                                        }

                                        piece = DrawList[DrawCount];
                                        piece.Rectangle = new Rect(entry.Rectangle.Left, entry.Rectangle.Bottom + 1, rectangle.Right, rectangle.Bottom);
                                        DrawCount += 1;
                                        rectangle.Right = entry.Rectangle.Left - 1;
                                    }
                                }
                                else
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        if (DrawCount == DrawList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            DrawList.Add(dirtyRectangle);
                                        }

                                        piece = DrawList[DrawCount];
                                        piece.Rectangle = new Rect(entry.Rectangle.Left, rectangle.Top, rectangle.Right, entry.Rectangle.Top - 1);
                                        DrawCount += 1;
                                        rectangle.Right = entry.Rectangle.Left - 1;
                                    }
                                    else
                                    {
                                        Rect rightRemainder = entry.Rectangle;
                                        rightRemainder.Left = rectangle.Right + 1;
                                        entry.Rectangle = rightRemainder;
                                    }
                                }
                            }
                            else
                            {
                                if (rectangle.Top >= entry.Rectangle.Top)
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        if (DrawCount == DrawList.Count)
                                        {
                                            DirtyRectangle dirtyRectangle = new();
                                            DrawList.Add(dirtyRectangle);
                                        }

                                        piece = DrawList[DrawCount];
                                        piece.Rectangle = new Rect(rectangle.Left, rectangle.Top, entry.Rectangle.Left - 1, rectangle.Bottom);
                                        DrawCount += 1;
                                        rectangle.Left = entry.Rectangle.Right + 1;
                                    }
                                    else
                                    {
                                        Rect topRemainder = entry.Rectangle;
                                        topRemainder.Bottom = rectangle.Top - 1;
                                        entry.Rectangle = topRemainder;
                                    }
                                }
                                else
                                {
                                    if (rectangle.Bottom <= entry.Rectangle.Bottom)
                                    {
                                        Rect bottomRemainder = entry.Rectangle;
                                        bottomRemainder.Top = rectangle.Bottom + 1;
                                        entry.Rectangle = bottomRemainder;
                                    }
                                    else
                                    {
                                        entry.Rectangle = new Rect(0, 0, 0, 0);
                                    }
                                }
                            }
                        }
                    }

                    listIndex += 1;
                }
            }

            if (isUncovered)
            {
                if (DrawCount == DrawList.Count)
                {
                    DirtyRectangle dirtyRectangle = new();
                    DrawList.Add(dirtyRectangle);
                }

                entry = DrawList[DrawCount];
                entry.Rectangle = rectangle;
                entry.Owner = sender;
                DrawCount += 1;
            }
        }

        return rectangle;
    }

    // AoWComp.pas:262
    public virtual void SetOwner(UIComponent? newOwner)
    {
        int oldIndex;
        if (OwnerComponent is not null)
        {
            oldIndex = OwnerComponent.Children.IndexOf(this);
            OwnerComponent.Children.RemoveAt(oldIndex);
        }
        else
        {
            oldIndex = -2;
        }

        if (newOwner != OwnerComponent)
        {
            Valid = false;
        }

        OwnerComponent = newOwner;
        int newIndex = -1;
        if (OwnerComponent is not null)
        {
            int childIndex = 0;
            while (childIndex < OwnerComponent.Children.Count)
            {
                // No slot of the child list is empty.
                if (OwnerComponent.Children[childIndex]._priority > _priority)
                {
                    newIndex = childIndex;
                    childIndex = OwnerComponent.Children.Count;
                }
                else
                {
                    childIndex += 1;
                }
            }

            if (newIndex == -1)
            {
                OwnerComponent.Children.Add(this);
            }
            else
            {
                OwnerComponent.Children.Insert(newIndex, item: this);
            }
        }

        if (newIndex != oldIndex)
        {
            if (DoubleBuffered)
            {
                SurfaceValid = false;
            }
            else
            {
                IsDrawn = false;
            }
        }
    }

    // AoWComp.pas:580
    public virtual void SetWinLeft(int left)
    {
        _winLeft = left;
        IsDrawn = false;
    }

    // AoWComp.pas:586
    public virtual void SetWinTop(int top)
    {
        _winTop = top;
        IsDrawn = false;
    }

    // AoWComp.pas:592
    public virtual void SetWidth(int width)
    {
        _winWidth = width;
        Sized = false;
    }

    // AoWComp.pas:598
    public virtual void SetHeight(int height)
    {
        _winHeight = height;
        Sized = false;
    }

    // AoWComp.pas:604
    public virtual void SetPriority(int priority)
    {
        _priority = priority;
        SetOwner(OwnerComponent);
    }

    // AoWComp.pas:610
    public virtual void SetVisible(bool isVisible)
    {
        if (isVisible != _visible)
        {
            _visible = isVisible;
            IsDrawn = false;
            if (_visible)
            {
                IsHidden = false;
                ClearBlitList();
                ClearDrawList();
                if (!Valid || !Aligned || !Sized)
                {
                    Setup();
                }
            }
            else
            {
                IsHidden = true;
            }
        }
    }

    // AoWComp.pas:641
    public virtual void DrawSurface(Surface? surface)
    {
    }

    // AoWComp.pas:645
    public virtual void DrawTo(LockedSurface lockedSurface)
    {
    }

    // AoWComp.pas:649
    public virtual void Draw(LockedSurface lockedSurface)
    {
    }

    // AoWComp.pas:653
    public virtual void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y) => Handled = false;

    // AoWComp.pas:658
    public virtual void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y) => Handled = false;

    // AoWComp.pas:663
    public virtual void CheckMouseMove(ShiftStates shift, int x, int y) => Handled = false;

    // AoWComp.pas:668
    // Gives the typed character to this component and returns the character that goes on to the next one.
    public virtual byte CheckKeyPress(byte key)
    {
        Handled = false;
        return key;
    }

    // AoWComp.pas:673
    // Gives the pressed key to this component and returns the key that goes on to the next one.
    public virtual VirtualKey CheckKeyDown(VirtualKey key, ShiftStates shift)
    {
        Handled = false;
        return key;
    }

    public int Priority { get => _priority; set => SetPriority(value); }

    internal void SetPriorityWithoutReorder(int priority) => _priority = priority;

    public int WinLeft { get => _winLeft; set => SetWinLeft(value); }

    public int AbsoluteLeft => OwnerComponent is Windows.BaseWindow owner ? WinLeft + owner.AbsoluteLeft : WinLeft;

    public int WindowRelativeLeft => OwnerComponent is Windows.Panel panel ? WinLeft + panel.WindowRelativeLeft : WinLeft;

    protected internal void SetWinLeftWithoutInvalidate(int left) => _winLeft = left;

    public int WinTop { get => _winTop; set => SetWinTop(value); }

    public int AbsoluteTop => OwnerComponent is Windows.BaseWindow owner ? WinTop + owner.AbsoluteTop : WinTop;

    public int WindowRelativeTop => OwnerComponent is Windows.Panel panel ? WinTop + panel.WindowRelativeTop : WinTop;

    protected internal void SetWinTopWithoutInvalidate(int top) => _winTop = top;

    public int WinWidth { get => _winWidth; set => SetWidth(value); }

    protected internal void SetWinWidthWithoutInvalidate(int width) => _winWidth = width;

    public int WinHeight { get => _winHeight; set => SetHeight(value); }

    protected internal void SetWinHeightWithoutInvalidate(int height) => _winHeight = height;

    /// <summary>The height that the controls inside are bound to. It is another one than the height of the component only for a window with cut rows.</summary>
    protected internal virtual int ContentHeight => _winHeight;

    public Color TextColor { get => Color; set => Color = value; }
    public Color TextSelectedColor { get => SelectedColor; set => SelectedColor = value; }
    public UIComponent? OwnerComponent { get; private set; }
    public Alignment Alignment { get; } = new();
    public bool Masked { get; set; }
    public bool CaptureInput { get; set; }

    [Published]
    [DefaultValue(true)]
    public bool Visible { get => _visible; set => SetVisible(value); }

    protected internal void SetVisibleWithoutUpdate(bool isVisible)
    {
        if (_visible && !isVisible)
        {
            ReleasePress();
        }

        _visible = isVisible;
    }

    /// <summary>
    /// Lets go of a press that this component or one inside it holds, without a click. A window that goes away
    /// during a press gets no release, and with the press still held it takes the next move for a drag when it opens
    /// again. Every window, panel and menu hides through <see cref="SetVisibleWithoutUpdate"/>.
    /// </summary>
    internal void ReleasePress()
    {
        ReleaseOwnPress();
        foreach (UIComponent child in Children)
        {
            child.ReleasePress();
        }
    }

    protected virtual void ReleaseOwnPress() => IsMouseDown = false;

    public delegate void AoWOnDebugEvent(string debugText);
}

public enum UIComponentButtonType : byte
{
    Text = 0, Icon = 1
}
