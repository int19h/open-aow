using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;

namespace Aow.Game.Tests;

public sealed class StringBufferTests
{
    private static string Read(int shape, Stream stream)
        => shape == 0 ? GameEngine.StringFromStream(stream) : LibraryDrawing.ReadStringFromStream(stream);

    private static MemoryStream Input(int length, ReadOnlySpan<byte> bytes)
    {
        MemoryStream stream = new();
        stream.Write(Bytes.Of(ref length));
        stream.Write(bytes);
        stream.Position = 0;
        return stream;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void StringReadersKeepEveryByte(int shape)
    {
        byte[] bytes = [.. Enumerable.Range(0, count: 256).Select(i => (byte)i)];
        using MemoryStream stream = Input(bytes.Length, bytes);
        string text = Read(shape, stream);
        Assert.Equal(bytes, Cp1252.Encode(text).ToArray());
        Assert.Equal(stream.Length, stream.Position);
    }

    [Fact]
    public void ShortStringFromStreamEndsWithZeros()
    {
        using MemoryStream stream = Input(6, bytes: [0, 0x80, 0xFF]);
        Assert.Equal(new byte[] { 0, 0x80, 0xFF, 0, 0, 0 }, Cp1252.Encode(GameEngine.StringFromStream(stream)).ToArray());
    }

    [Fact]
    public void ShortStringBodiesOfAnImageLibraryThrow()
    {
        using MemoryStream stream = Input(6, bytes: [0, 0x80, 0xFF]);
        _ = Assert.Throws<EndOfStreamException>(() => LibraryDrawing.ReadStringFromStream(stream));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void NegativeLengthsKeepTheRangeError(int shape)
    {
        using MemoryStream stream = Input(-1, bytes: []);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => Read(shape, stream));
    }

    private sealed class FailingBodyStream : MemoryStream
    {
        internal int BodyPosition { get; init; }

        public override int Read(Span<byte> buffer)
        {
            if (Position < BodyPosition)
            {
                return base.Read(buffer);
            }

            if (!buffer.IsEmpty)
            {
                buffer[0] = 0x80;
            }

            throw new IOException("body failure");
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void FailingReadsKeepTheirError(int shape)
    {
        using MemoryStream input = Input(6, bytes: []);
        using FailingBodyStream stream = new() { BodyPosition = (int)input.Length };
        stream.Write(input.ToArray());
        stream.Position = 0;
        _ = Assert.Throws<IOException>(() => Read(shape, stream));
    }

    [Fact]
    public void MemoWalkKeepsWrappingColorsAndNulTermination()
    {
        ImageLibraryFont font = new(null);
        Memo memo = new(null)
        {
            NoFrame = true,
            Font = font,
            ColorChangeChar = '#'
        };
        memo.SetWinWidthWithoutInvalidate(28);
        memo.SetWinHeightWithoutInvalidate(30);
        _ = memo.Items.Add("#80FF00A B\0ignored");
        _ = memo.Items.Add("\u20AC \u00FF\u00FF\u00FF");
        memo.SetSize();
        Assert.Equal(3, memo.Lines.Count);
        Assert.Equal("A B", memo.Lines[0]);
        Assert.Equal("\u20AC ", memo.Lines[1]);
        Assert.Equal("\u00FF\u00FF\u00FF", memo.Lines[2]);
        ColorChange color = Assert.IsType<ColorChange>(memo.ColorList[0]);
        Assert.True(color.HasColor);
        Assert.Equal(0x80FF00, color.Color.ToPacked());
    }

    [Fact]
    public void HtmlWalkKeepsTagOffsetsAndNulTermination()
    {
        HtmlMemo memo = new(null);
        memo.SetWinWidthWithoutInvalidate(100);
        memo.SetWinHeightWithoutInvalidate(30);
        _ = memo.Items.Add("<INT><COLOR=80FF00><SPACING=3><ALIGN=RIGHT>\0<COLOR=FFFFFF>");
        memo.SetSize();
        Assert.Equal(4, memo.Changes.Count);
        HtmlMemo.ChangeInfo color = Assert.IsType<HtmlMemo.ChangeInfo>(memo.Changes[1]);
        HtmlMemo.ChangeInfo spacing = Assert.IsType<HtmlMemo.ChangeInfo>(memo.Changes[2]);
        HtmlMemo.ChangeInfo alignment = Assert.IsType<HtmlMemo.ChangeInfo>(memo.Changes[3]);
        Assert.Equal(0x80FF00, color.Color);
        Assert.Equal(3, spacing.Spacing);
        Assert.Equal(TextAlignment.Right, alignment.Align);
        Assert.Equal(0x80FF00, alignment.Color);
    }

    [Fact]
    public void HtmlWordWrappingKeepsItsExistingRangeError()
    {
        HtmlMemo memo = new(null)
        {
            Font = new ImageLibraryFont(null)
        };
        memo.SetWinWidthWithoutInvalidate(100);
        memo.SetWinHeightWithoutInvalidate(30);
        _ = memo.Items.Add("<INT>text");
        _ = Assert.Throws<IndexOutOfRangeException>(memo.SetSize);
    }
}
