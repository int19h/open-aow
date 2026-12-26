// Translated from AoWHTMLMemo.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Graphics;
using Aow.Rtl;
using static Aow.Rtl.DelphiConversions;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;
using static Aow.Rtl.PCharStrings;
using static Aow.Rtl.RtlHost;

namespace Aow.Game.UI.Windows;

// Fields: F1EC (a list that is created and freed only), FChanges (TChangeInfo), FLines (the
// wrapped lines), FItems (the text), FVScrollBar, FFilename, FScrollWidth, FBackDrawn (the back
// surface holds the text), FImages (the background textures), FTopItem (the first pixel row
// shown), FFonts (the fonts loaded, TImageLibraryFont), FAOWWindow, FTextWidth, FTextHeight
// (the size of the back surface)
public sealed partial class HtmlMemo : BaseWindow
{
    public List<ChangeInfo> Changes { get; }

    private readonly DelphiStringList _lines;
    private VerticalScrollBar? _verticalScrollBar;
    private string _fileName = "";
    private int _scrollWidth;
    private bool _backDrawn;
    private readonly InterfaceImageLibrary _images;
    private int _topItem;
    private readonly List<ImageLibraryFont> _fonts;
    [AllowNull]
    private BaseWindow _window;
    private int _textWidth;
    private int _textHeight;

    // AoWHTMLMemo.pas:93
    public HtmlMemo(Component? owner) : base(owner)
    {
        _lines = [];
        Items = new DelphiStringList
        {
            OnChange = OnChangeText
        };
        Changes = [];
        _fonts = [];
        _images = new InterfaceImageLibrary(this);
    }

    // AoWHTMLMemo.pas:105
    public override void Dispose()
    {
        for (int i = 0, last = Changes.Count - 1; i <= last; i++)
        {
        }

        for (int i = 0, last = _fonts.Count - 1; i <= last; i++)
        {
            _fonts[i].Dispose();
        }

        _fonts.Clear();
        Changes.Clear();
        _images.Dispose();
        base.Dispose();
    }

    // AoWHTMLMemo.pas:174
    public override void OnChangeText(object sender)
    {
        SetListOff(0);
        Sized = false;
    }

    // AoWHTMLMemo.pas:210
    // { SetSize parses the text into FLines and FChanges, wrapping the lines at the width of the
    //   window, and sets up the scroll bar }
    public override void SetSize()
    {
        ChangeInfo currentChange;
        int contentHeight;
        int lineIndex;
        void NewLine()
        {
            _ = _lines.Add("");
            contentHeight += currentChange.Height;
            lineIndex += 1;
        }

        void AddText(string text)
        {
            if (FontOrNull is not null)
            {
                int characterIndex = 0;
                int start = 0;
                int length = text.Length;
                string line = _lines[lineIndex];
                int lineWidth = Font.GetTextWidth(line) + (BorderWidth * 2) + _scrollWidth;
                while (characterIndex < length)
                {
                    if (text[characterIndex - 1] == 32 || characterIndex == length - 1)
                    {
                        if (characterIndex == length - 1)
                        {
                            characterIndex += 1;
                        }

                        string word = Copy(text, index: start + 1, count: characterIndex - start);
                        int wordWidth = Font.GetTextWidth(word);
                        if (lineWidth + wordWidth > WinWidth)
                        {
                            NewLine();
                            string lineForAppend = _lines[lineIndex];
                            _lines[lineIndex] = lineForAppend + word;
                            lineWidth = (BorderWidth * 2) + _scrollWidth + wordWidth;
                        }
                        else
                        {
                            string lineForAppend = _lines[lineIndex];
                            _lines[lineIndex] = lineForAppend + word;
                            lineWidth += wordWidth;
                        }

                        start = characterIndex;
                    }

                    characterIndex += 1;
                }
            }
        }

        void NewChange()
        {
            ChangeInfo nextChange = new()
            {
                Height = currentChange.Height,
                Color = currentChange.Color,
                Font = currentChange.Font,
                Align = currentChange.Align,
                Spacing = currentChange.Spacing,
                Position = currentChange.Position,
                Line = currentChange.Line
            };
            Changes.Add(nextChange);
            currentChange = nextChange;
        }

        IntegerParseMode state;
        void ParseTag(string tag)
        {
            tag = UpperCase(tag);
            switch (state)
            {
                case IntegerParseMode.InBackground:
                    if (tag == "INDEX")
                    {
                        state = IntegerParseMode.BackgroundIndex;
                    }

                    break;
                case IntegerParseMode.None:
                case IntegerParseMode.Start:
                case IntegerParseMode.Font:
                case IntegerParseMode.ItemHeight:
                case IntegerParseMode.Color:
                case IntegerParseMode.Background:
                case IntegerParseMode.BackgroundIndex:
                case IntegerParseMode.Space:
                case IntegerParseMode.Align:
                default:
                    if (tag == "P")
                    {
                        NewLine();
                        NewLine();
                    }
                    else
                    {
                        if (tag == "BR")
                        {
                            NewLine();
                        }
                        else
                        {
                            if (tag == "FONT")
                            {
                                state = IntegerParseMode.Font;
                            }
                            else
                            {
                                if (tag == "ITEMHEIGHT")
                                {
                                    state = IntegerParseMode.ItemHeight;
                                }
                                else
                                {
                                    if (tag == "COLOR")
                                    {
                                        state = IntegerParseMode.Color;
                                    }
                                    else
                                    {
                                        if (tag == "SPACING")
                                        {
                                            state = IntegerParseMode.Space;
                                        }
                                        else
                                        {
                                            if (tag == "ALIGN")
                                            {
                                                state = IntegerParseMode.Align;
                                            }
                                            else
                                            {
                                                if (tag == "BACKGROUND")
                                                {
                                                    state = IntegerParseMode.Background;
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }

                    break;
            }
        }

        _scrollWidth = 0;
        if (_verticalScrollBar is not null)
        {
            _scrollWidth = _verticalScrollBar.WinWidth;
            _verticalScrollBar.Position = _topItem;
        }

        contentHeight = _textHeight;
        _lines.Clear();
        state = IntegerParseMode.None;
        if (Items.Count > 0 && UpperCase(Copy(Items[0], index: 1, count: 5)) == "<INT>")
        {
            _ = _lines.Add("");
            contentHeight = BorderHeight * 2;
            _images.Clear();
            for (int i = 0, last = Changes.Count - 1; i <= last; i++)
            {
            }

            Changes.Clear();
            currentChange = new ChangeInfo
            {
                Height = 10,
                Color = 0xFF_FF_FF,
                Font = "",
                Align = TextAlignment.Left,
                Position = 0,
                Line = 0,
                Spacing = 0
            };
            Changes.Add(currentChange);
            lineIndex = 0;
            for (int i = 0, last = Items.Count - 1; i <= last; i++)
            {
                string item = NullTerminatedText(Items[i]);
                ReadOnlySpan<byte> text = Cp1252.Encode(item);
                int lastByte = text.Length - 1;
                int textStart = 0;
                int textEnd = -1;
                int tagStart = 0;
                for (int byteIndex = 0; byteIndex <= lastByte; byteIndex++)
                {
                    int characterCode = text[byteIndex];
                    switch (state)
                    {
                        case IntegerParseMode.None:
                            switch (characterCode)
                            {
                                case 60:
                                    state = IntegerParseMode.Start;
                                    textEnd = byteIndex - 1;
                                    tagStart = byteIndex + 1;
                                    break;
                                default:
                                    break;
                            }

                            break;
                        case IntegerParseMode.Start:
                        case IntegerParseMode.InBackground:
                            switch (characterCode)
                            {
                                case 62:
                                    ParseTag(Copy(item, index: tagStart + 1, count: byteIndex - tagStart));
                                    state = IntegerParseMode.None;
                                    textStart = byteIndex + 1;
                                    break;
                                case 32:
                                case 61:
                                    ParseTag(Copy(item, index: tagStart + 1, count: byteIndex - tagStart));
                                    tagStart = byteIndex + 1;
                                    break;
                                default:
                                    break;
                            }

                            break;
                        case IntegerParseMode.Font:
                            if (characterCode is 32 or 62)
                            {
                                string line = _lines[lineIndex];
                                currentChange.Position = line.Length;
                                currentChange.Line = lineIndex;
                                currentChange.Font = Copy(item, index: tagStart + 1, count: byteIndex - tagStart);
                                if (!IsEmpty(currentChange.Font))
                                {
                                    if (!LoadFont(currentChange.Font))
                                    {
                                        currentChange.Font = "";
                                    }
                                }

                                NewChange();
                                if (characterCode == 62)
                                {
                                    state = IntegerParseMode.None;
                                    textStart = byteIndex + 1;
                                }
                                else
                                {
                                    state = IntegerParseMode.Start;
                                    tagStart = byteIndex + 1;
                                }
                            }

                            break;
                        case IntegerParseMode.ItemHeight:
                            if (characterCode is 32 or 62)
                            {
                                string line = _lines[lineIndex];
                                currentChange.Position = line.Length;
                                currentChange.Line = lineIndex;
                                try
                                {
                                    currentChange.Height = StrToInt(Copy(item, index: tagStart + 1, count: byteIndex - tagStart));
                                }
                                catch (Exception error)
                                {
                                    HostLog.FallbackAtCallSite(Logger, error: error);
                                }

                                NewChange();
                                if (characterCode == 62)
                                {
                                    state = IntegerParseMode.None;
                                    textStart = byteIndex + 1;
                                }
                                else
                                {
                                    state = IntegerParseMode.Start;
                                    tagStart = byteIndex + 1;
                                }
                            }

                            break;
                        case IntegerParseMode.Color:
                            if (characterCode is 32 or 62)
                            {
                                string line = _lines[lineIndex];
                                currentChange.Position = line.Length;
                                currentChange.Line = lineIndex;
                                if (byteIndex - tagStart == 6)
                                {
                                    currentChange.Color = 0;
                                    for (int k = 0; k <= 5; k++)
                                    {
                                        int v = text[tagStart + k];
                                        v = v < 58 ? v - 48 : v - 55;

                                        currentChange.Color = (currentChange.Color << 4) + v;
                                    }

                                    NewChange();
                                }

                                if (characterCode == 62)
                                {
                                    state = IntegerParseMode.None;
                                    textStart = byteIndex + 1;
                                }
                                else
                                {
                                    state = IntegerParseMode.Start;
                                    tagStart = byteIndex + 1;
                                }
                            }

                            break;
                        case IntegerParseMode.Space:
                            if (characterCode is 32 or 62)
                            {
                                string line = _lines[lineIndex];
                                currentChange.Position = line.Length;
                                currentChange.Line = lineIndex;
                                try
                                {
                                    currentChange.Spacing = StrToInt(Copy(item, index: tagStart + 1, count: byteIndex - tagStart));
                                    FontOrNull?.CharacterDistance = currentChange.Spacing;
                                }
                                catch (Exception error)
                                {
                                    HostLog.FallbackAtCallSite(Logger, error: error);
                                }

                                NewChange();
                                if (characterCode == 62)
                                {
                                    state = IntegerParseMode.None;
                                    textStart = byteIndex + 1;
                                }
                                else
                                {
                                    state = IntegerParseMode.Start;
                                    tagStart = byteIndex + 1;
                                }
                            }

                            break;
                        case IntegerParseMode.Align:
                            if (characterCode is 32 or 62)
                            {
                                string alignToken = UpperCase(Copy(item, index: tagStart + 1, count: byteIndex - tagStart));
                                string line = _lines[lineIndex];
                                currentChange.Position = line.Length;
                                currentChange.Line = lineIndex;
                                currentChange.Align = alignToken == "RIGHT" ? TextAlignment.Right : alignToken == "CENTER" ? TextAlignment.Center : TextAlignment.Left;

                                NewChange();
                                if (characterCode == 62)
                                {
                                    state = IntegerParseMode.None;
                                    textStart = byteIndex + 1;
                                }
                                else
                                {
                                    state = IntegerParseMode.Start;
                                    tagStart = byteIndex + 1;
                                }
                            }

                            break;
                        case IntegerParseMode.Background:
                            if (characterCode is 32 or 62)
                            {
                                if (Files.FileExists(ExtractFilePath(LegacyApplication.Application.ExeName) + Copy(item, index: tagStart + 1, count: byteIndex - tagStart)))
                                {
                                    string filePath = ExtractFilePath(LegacyApplication.Application.ExeName);
                                    _images.LoadFromFile(filePath + Copy(item, index: tagStart + 1, count: byteIndex - tagStart));
                                }

                                ImageLibraryIndexTexture = 0;
                                if (characterCode == 62)
                                {
                                    state = IntegerParseMode.None;
                                    textStart = byteIndex + 1;
                                }
                                else
                                {
                                    state = IntegerParseMode.InBackground;
                                    tagStart = byteIndex + 1;
                                }
                            }

                            break;
                        case IntegerParseMode.BackgroundIndex:
                            if (characterCode is 32 or 62)
                            {
                                try
                                {
                                    ImageLibraryIndexTexture = StrToInt(Copy(item, index: tagStart + 1, count: byteIndex - tagStart));
                                }
                                catch (Exception error)
                                {
                                    HostLog.FallbackAtCallSite(Logger, error: error);
                                }

                                if (characterCode == 62)
                                {
                                    state = IntegerParseMode.None;
                                    textStart = byteIndex + 1;
                                }
                                else
                                {
                                    state = IntegerParseMode.InBackground;
                                    tagStart = byteIndex + 1;
                                }
                            }

                            break;
                        default:
                            break;
                    }

                    if (textEnd >= textStart)
                    {
                        AddText(Copy(item, index: textStart + 1, count: textEnd - textStart + 1));
                        textStart = textEnd;
                    }
                }

                switch (state)
                {
                    case IntegerParseMode.None:
                        if (textStart <= lastByte)
                        {
                            AddText(Copy(item, index: textStart + 1, count: lastByte - textStart + 1));
                        }

                        break;
                    case IntegerParseMode.Start:
                        if (tagStart <= lastByte)
                        {
                            ParseTag(Copy(item, index: tagStart + 1, count: lastByte - tagStart));
                        }

                        break;
                    case IntegerParseMode.Font:
                    case IntegerParseMode.ItemHeight:
                    case IntegerParseMode.Color:
                    case IntegerParseMode.Background:
                    case IntegerParseMode.InBackground:
                    case IntegerParseMode.BackgroundIndex:
                    case IntegerParseMode.Space:
                    case IntegerParseMode.Align:
                    default:
                        break;
                }
            }

            contentHeight += currentChange.Height;
        }

        if (WinWidth - _scrollWidth != _textWidth || _textHeight != contentHeight)
        {
            _textWidth = WinWidth - _scrollWidth;
            _textHeight = contentHeight;
            if (_textHeight < WinHeight)
            {
                _textHeight = WinHeight;
            }

            _ = (BackSurface?.Resize(_textWidth, _textHeight));
        }

        SurfaceValid = false;
        _backDrawn = false;
        if (_verticalScrollBar is not null)
        {
            if (_window != _verticalScrollBar.Window)
            {
                _verticalScrollBar.Window = _window;
            }

            _verticalScrollBar.Min = 0;
            _verticalScrollBar.Max = _textHeight;
            _verticalScrollBar.Priority = Priority + 1;
            _verticalScrollBar.Position = _topItem;
            _verticalScrollBar.NumberVisible = WinHeight;
            _verticalScrollBar.WinHeight = WinHeight;
            _verticalScrollBar.LargeChange = WinHeight;
            _verticalScrollBar.SmallChange = 20;
            _verticalScrollBar.Visible = Visible;
            _verticalScrollBar.Sized = false;
            _verticalScrollBar.WinLeft = WinLeft + WinWidth - _verticalScrollBar.WinWidth;
            _verticalScrollBar.WinTop = WinTop;
        }

        base.SetSize();
    }

    // AoWHTMLMemo.pas:747
    // { Update follows the scroll bar; a masked memo asks its owner to redraw it under the text }
    public override void Update()
    {
        if (Visible)
        {
            if (_verticalScrollBar is not null && _lines.Count > 0)
            {
                if (_verticalScrollBar.Position != _topItem)
                {
                    SetListOff(_verticalScrollBar.Position);
                }
            }

            if (!IsDrawn)
            {
                SurfaceValid = false;
            }

            IsDrawn = false;
        }

        base.Update();
        if (Visible && Masked && !SurfaceValid)
        {
            // The owner is a window or a panel of one, so it has an owner itself.
            Rect drawRectangle = OwnerComponent!.OwnerComponent!.OwnerComponent is null
                ? new Rect(WinLeft, WinTop, WinLeft + WinWidth - 1, WinTop + WinHeight - 1)
                : new Rect(OwnerComponent.WindowRelativeLeft + WinLeft, OwnerComponent.WindowRelativeTop + WinTop, OwnerComponent.WindowRelativeLeft + WinLeft + WinWidth - 1, OwnerComponent.WindowRelativeTop + WinTop + WinHeight - 1);

            OwnerComponent.AddDrawRectangle(ref drawRectangle, sender: this);
        }
    }

    // AoWHTMLMemo.pas:122
    public override void InvalidateRectangle(int index, ref Rect rectangle, UIComponent? sender)
    {
        if (Valid && Visible)
        {
            AddDrawRectangle(ref rectangle, sender);
        }
    }

    // AoWHTMLMemo.pas:128
    public override void SetOwner(UIComponent? value)
    {
        base.SetOwner(value);
        // The owner is a UIComponent. This memo sits in a window, and the cast stays.
        _window = (BaseWindow?)OwnerComponent;
    }

    // AoWHTMLMemo.pas:584
    // { Draw renders the text into the back surface when it changed, then blits the dirty rectangles
    //   of the window (or the whole visible part) from it }
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                int oldLeft = WinLeft;
                int oldTop = WinTop;
                SetWinLeftWithoutInvalidate(0);
                SetWinTopWithoutInvalidate(0);
                if (BackSurface is not null)
                {
                    if (BackSurface.PixelFormatId != lockedSurface.PixelFormatId)
                    {
                        BackSurface = null;
                    }
                }

                if (BackSurface is null)
                {
                    BackSurface = new DataSurface(_textWidth, _textHeight, lockedSurface.PixelFormatId, palette: null);
                    _backDrawn = false;
                }

                LockedSurface backSurfaceDescription = default;
                if (!_backDrawn)
                {
                    if (_images.Count <= ImageLibraryIndexTexture)
                    {
                        _ = BackSurface.Clear(Masked ? MaskColor : Color.Black);

                        _ = BackSurface.Lock(ref backSurfaceDescription);
                    }
                    else
                    {
                        _ = BackSurface.Lock(ref backSurfaceDescription);
                        SizedRectangle rectangle = new(0, 0, _textWidth, _textHeight);
                        _images.DrawTiled(ImageLibraryIndexTexture, area: rectangle, lockedSurface: ref backSurfaceDescription);
                    }

                    int changeIndex = 1;
                    ChangeInfo currentChange = Changes[0];
                    TextAlignment align = TextAlignment.Left;
                    string fontName = "";
                    int x = BorderWidth;
                    int y = BorderHeight;
                    int lineHeight = 10;
                    for (int lineIndex = 0, last = _lines.Count - 1; lineIndex <= last; lineIndex++)
                    {
                        int position = 0;
                        switch (align)
                        {
                            case TextAlignment.Left:
                                x = BorderWidth;
                                break;
                            case TextAlignment.Center:
                                x = 0;
                                break;
                            case TextAlignment.Right:
                                x = _textWidth - BorderWidth;
                                break;
                            default:
                                break;
                        }

                        while (currentChange.Line == lineIndex && changeIndex <= Changes.Count)
                        {
                            if (!IsEmpty(fontName) && currentChange.Position > position)
                            {
                                switch (align)
                                {
                                    case TextAlignment.Left:
                                        string line = _lines[lineIndex];
                                        Font.SetText(x, y, text: Copy(line, index: position + 1, count: currentChange.Position - position), lockedSurface: backSurfaceDescription);
                                        string leftLineForWidth = _lines[lineIndex];
                                        x += Font.GetTextWidth(Copy(leftLineForWidth, index: position + 1, count: currentChange.Position - position));
                                        break;
                                    case TextAlignment.Center:
                                        string centerLineForWidth = _lines[lineIndex];
                                        int textWidth = Font.GetTextWidth(Copy(centerLineForWidth, index: position + 1, count: currentChange.Position - position));
                                        string centerLineForText = _lines[lineIndex];
                                        Font.SetText((_textWidth / 2) - (textWidth / 2), y, text: Copy(centerLineForText, index: position + 1, count: currentChange.Position - position), lockedSurface: backSurfaceDescription);
                                        break;
                                    case TextAlignment.Right:
                                        string rightLineForWidth = _lines[lineIndex];
                                        int fontTextWidth = Font.GetTextWidth(Copy(rightLineForWidth, index: position + 1, count: currentChange.Position - position));
                                        string rightLineForText = _lines[lineIndex];
                                        Font.SetText(x - fontTextWidth, y, text: Copy(rightLineForText, index: position + 1, count: currentChange.Position - position), lockedSurface: backSurfaceDescription);
                                        string rightLineForAdvance = _lines[lineIndex];
                                        x -= Font.GetTextWidth(Copy(rightLineForAdvance, index: position + 1, count: currentChange.Position - position));
                                        break;
                                    default:
                                        break;
                                }
                            }

                            position = currentChange.Position;
                            if (!IsEmpty(currentChange.Font))
                            {
                                _ = LoadFont(currentChange.Font);
                            }

                            Font.FontColorPaletteIndex = 1;
                            Font.Color = Color.FromPacked(currentChange.Color);
                            Font.CharacterDistance = currentChange.Spacing;
                            fontName = currentChange.Font;
                            lineHeight = currentChange.Height;
                            if (currentChange.Align != align)
                            {
                                switch (align)
                                {
                                    case TextAlignment.Left:
                                        x = BorderWidth;
                                        break;
                                    case TextAlignment.Center:
                                        x = 0;
                                        break;
                                    case TextAlignment.Right:
                                        x = _textWidth - BorderWidth;
                                        break;
                                    default:
                                        break;
                                }
                            }

                            align = currentChange.Align;
                            if (changeIndex < Changes.Count)
                            {
                                currentChange = Changes[changeIndex];
                            }

                            changeIndex += 1;
                        }

                        if (!IsEmpty(fontName))
                        {
                            switch (align)
                            {
                                case TextAlignment.Left:
                                    string lineLength = _lines[lineIndex];
                                    string line = _lines[lineIndex];
                                    Font.SetText(x, y, text: Copy(line, index: position + 1, count: lineLength.Length - position), lockedSurface: backSurfaceDescription);
                                    break;
                                case TextAlignment.Center:
                                    string centerLineForLength = _lines[lineIndex];
                                    string centerLineForWidth = _lines[lineIndex];
                                    int textWidth = Font.GetTextWidth(Copy(centerLineForWidth, index: position + 1, count: centerLineForLength.Length - position));
                                    string centerLineForCount = _lines[lineIndex];
                                    string centerLineForText = _lines[lineIndex];
                                    Font.SetText((_textWidth / 2) - (textWidth / 2), y, text: Copy(centerLineForText, index: position + 1, count: centerLineForCount.Length - position), lockedSurface: backSurfaceDescription);
                                    break;
                                case TextAlignment.Right:
                                    string rightLineForLength = _lines[lineIndex];
                                    string rightLineForWidth = _lines[lineIndex];
                                    int fontTextWidth = Font.GetTextWidth(Copy(rightLineForWidth, index: position + 1, count: rightLineForLength.Length - position));
                                    string rightLineForCount = _lines[lineIndex];
                                    string rightLineForText = _lines[lineIndex];
                                    Font.SetText(x - fontTextWidth, y, text: Copy(rightLineForText, index: position + 1, count: rightLineForCount.Length - position), lockedSurface: backSurfaceDescription);
                                    break;
                                default:
                                    break;
                            }
                        }

                        y += lineHeight;
                    }

                    _ = BackSurface.Unlock();
                    _backDrawn = true;
                }

                SetWinLeftWithoutInvalidate(oldLeft);
                SetWinTopWithoutInvalidate(oldTop);
                RaisePreDraw(lockedSurface: lockedSurface);

                _ = BackSurface.Lock(ref backSurfaceDescription);
                Rect sourceR;
                if (SurfaceValid)
                {
                    for (int i = 0, last = DrawCount - 1; i <= last; i++)
                    {
                        DirtyRectangle entry = DrawList[i];
                        // The memo lies in its owner.
                        if (OwnerComponent!.AbsoluteLeft + WinLeft > entry.Rectangle.Left)
                        {
                            Rect entryRectangleLeft = entry.Rectangle;
                            entryRectangleLeft.Left = OwnerComponent.AbsoluteLeft + WinLeft;
                            entry.Rectangle = entryRectangleLeft;
                        }

                        if (OwnerComponent.AbsoluteTop + WinTop > entry.Rectangle.Top)
                        {
                            Rect entryRectangleTop = entry.Rectangle;
                            entryRectangleTop.Top = OwnerComponent.AbsoluteTop + WinTop;
                            entry.Rectangle = entryRectangleTop;
                        }

                        if (OwnerComponent.AbsoluteLeft + WinLeft + WinWidth < entry.Rectangle.Right)
                        {
                            Rect entryRectangleRight = entry.Rectangle;
                            entryRectangleRight.Right = OwnerComponent.AbsoluteLeft + WinLeft + WinWidth;
                            entry.Rectangle = entryRectangleRight;
                        }

                        if (OwnerComponent.AbsoluteTop + WinTop + WinHeight < entry.Rectangle.Bottom)
                        {
                            Rect entryRectangleBottom = entry.Rectangle;
                            entryRectangleBottom.Bottom = OwnerComponent.AbsoluteTop + WinTop + WinHeight;
                            entry.Rectangle = entryRectangleBottom;
                        }

                        sourceR = new Rect(entry.Rectangle.Left - OwnerComponent.AbsoluteLeft - WinLeft, _topItem + entry.Rectangle.Top - OwnerComponent.AbsoluteTop - WinTop, entry.Rectangle.Right - OwnerComponent.AbsoluteLeft - WinLeft, _topItem + entry.Rectangle.Bottom - OwnerComponent.AbsoluteTop - WinTop);
                        _ = Masked
                            ? LockedSurface.BlitSpriteClipped16(backSurfaceDescription, sourceRectangle: sourceR, destination: lockedSurface, entry.Rectangle.Left, entry.Rectangle.Top, colorKey: MaskColor)
                            : LockedSurface.BlitSurfaceDescriptionRectangleClipped(backSurfaceDescription, sourceRectangle: sourceR, destination: lockedSurface, entry.Rectangle.Left, entry.Rectangle.Top);
                    }
                }
                else
                {
                    sourceR = new Rect(0, _topItem, WinWidth, _topItem + WinHeight);
                    _ = Masked
                        ? LockedSurface.BlitSpriteClipped16(backSurfaceDescription, sourceRectangle: sourceR, destination: lockedSurface, _window.AbsoluteLeft + WinLeft, _window.AbsoluteTop + WinTop, colorKey: MaskColor)
                        : LockedSurface.BlitSurfaceDescriptionRectangleClipped(backSurfaceDescription, sourceRectangle: sourceR, destination: lockedSurface, _window.AbsoluteLeft + WinLeft, _window.AbsoluteTop + WinTop);
                }

                _ = BackSurface.Unlock();
                RaiseDraw(lockedSurface: lockedSurface);

                SurfaceValid = true;
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(HtmlMemo)))
            {
                throw;
            }
        }
    }

    // AoWHTMLMemo.pas:134
    public void SetWindow(BaseWindow? value) => SetOwner(value);

    // AoWHTMLMemo.pas:139
    public void SetFStrings(DelphiStringList value)
    {
        Items.Clear();
        Items.AddStrings(value);
    }

    // AoWHTMLMemo.pas:145
    public void SetVScroll(VerticalScrollBar? value)
    {
        if (value != _verticalScrollBar)
        {
            _verticalScrollBar = value;
            _verticalScrollBar?.Priority = Priority;

            Sized = false;
        }
    }

    // AoWHTMLMemo.pas:156
    public void SetListOff(int value)
    {
        if (value != _topItem)
        {
            _topItem = value;
            SurfaceValid = false;
        }
    }

    // AoWHTMLMemo.pas:165
    public void SetFileName(string value)
    {
        if (value != _fileName && Files.FileExists(value))
        {
            _fileName = value;
            Items.LoadFromFile(_fileName);
        }
    }

    // AoWHTMLMemo.pas:182
    // { LoadFont makes the font in FileName (relative to the program) the current font, loading it
    //   the first time }
    public bool LoadFont(string fileName)
    {
        fileName = ExtractFilePath(LegacyApplication.Application.ExeName) + fileName;
        ImageLibraryFont? font = null;
        int fontIndex = 0;
        while (fontIndex < _fonts.Count && font is null)
        {
            if (_fonts[fontIndex].FileName == fileName)
            {
                font = _fonts[fontIndex];
            }

            fontIndex += 1;
        }

        if (font is null && Files.FileExists(fileName))
        {
            font = new ImageLibraryFont(this)
            {
                FontColorPaletteIndex = 1
            };
            font.LoadFromFile(fileName);
            _fonts.Add(font);
        }

        if (font is not null)
        {
            Font = font;
        }

        return font is not null;
    }

    public DelphiStringList Items { get; }
    public int ListOffset { get => _topItem; set => SetListOff(value); }

    // The window the memo lies in. A memo has none until its form gives it one.
    [Published]
    [AllowNull]
    public BaseWindow Window { get => _window; set => SetWindow(value); }

    public BaseWindow? WindowOrNull => Window;

    [Published]
    public VerticalScrollBar? VerticalScrollBar { get => _verticalScrollBar; set => SetVScroll(value); }

    [Published]
    public string FileName { get => _fileName; set => SetFileName(value); }

    // a style change in the text. FHeight (the line height), FColor, FFont (the font file, '' for
    // the current font), FAlign, FPos (the character of the line where it starts), FLine, FSpacing
    public sealed class ChangeInfo
    {
        public int Height { get; set; }
        public int Color { get; set; }
        public string Font { get; set; } = "";
        public TextAlignment Align { get; set; }
        public int Position { get; set; }
        public int Line { get; set; }
        public int Spacing { get; set; }
    }
}
