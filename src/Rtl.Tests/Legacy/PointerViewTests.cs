using System.Reflection;
using System.Runtime.InteropServices;

namespace Aow.Rtl.Tests;

public sealed class PointerViewTests
{
    [Fact]
    public void StringPointerConversionKeepsBytesAndTerminatesAtNul()
    {
        string text = "A\u00E9\0B";
        Ptr<byte> pointer = Ptr<byte>.Unbox(text);
        Assert.Equal(new byte[] { 65, 233, 0, 66, 0 }, pointer.AsSpan(5).ToArray());
        Assert.Equal("A\u00E9", PCharStrings.FromPChar(pointer));
        _ = Assert.Throws<InvalidCastException>(() => Ptr<int>.Unbox(text));
    }

    [StoredLayout]
    [StructLayout(LayoutKind.Explicit, Size = 8)]
    private struct Pair
    {
        [FieldOffset(0)] public int First;
        [FieldOffset(4)] public int Second;
    }

    [Fact]
    public void ExplicitBoxViewsKeepTheOriginalStorageAndOffset()
    {
        Ptr<Pair> pair = Ptr<Pair>.Alloc(1);
        object payload = new PtrBox<Pair>(pair);
        Ptr<int> words = ((IPointerBox)payload).As<int>();
        words[1] = 73;
        Assert.Equal(73, pair.Value.Second);
        Ptr<byte> bytes = ((IPointerBox)new PtrBox<int>(words + 1)).As<byte>();
        Assert.Equal(4, bytes.ByteIndex);
        Assert.Equal(pair.StorageIdentity, bytes.StorageIdentity);
        _ = Assert.Throws<InvalidCastException>(() => ((IPointerBox)new PtrBox<Pair>(pair)).As<string>());
    }

    [Fact]
    public void ViewsAliasFieldsKeepOffsetsAndCopyOverlappingRanges()
    {
        Ptr<Pair> records = Ptr<Pair>.Alloc(2);
        Ptr<int> words = records.Reinterpret<int>();
        words.Value = 17;
        (words + 1).Value = 23;
        Assert.Equal(17, records.Value.First);
        Assert.Equal(23, records.Value.Second);
        Assert.Equal(4, (words + 1).ByteIndex - words.ByteIndex);
        Assert.Equal(records.Reinterpret<int>(4), words + 1);
        Ptr<int>.Copy(words, destination: words + 1, count: 2);
        Assert.Equal((int[])[17, 17, 23, 0], words.AsSpan(4).ToArray());
        PtrBox<int> alias = new(words + 1);
        PtrBox<int> sameAlias = new(records.Reinterpret<int>(4));
        Assert.Equal(alias.StorageIdentity, sameAlias.StorageIdentity);
        Assert.Equal(alias.ByteIndex, sameAlias.ByteIndex);
        Assert.NotEqual(alias.ByteIndex, new PtrBox<int>(words).ByteIndex);
        _ = Assert.Throws<InvalidCastException>(() => Ptr<byte>.Unbox(new PtrBox<int>(words)));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => words.AsSpan(5));
        _ = Assert.Throws<IndexOutOfRangeException>(() => words[4]);
        _ = Assert.Throws<IndexOutOfRangeException>(() => words[-1]);
    }

    [Fact]
    public void ViewsRejectManagedReinterpretationAndKeepNil()
    {
        Assert.True(default(Ptr<int>).Reinterpret<byte>().IsNull);
        _ = Assert.Throws<InvalidCastException>(() => Ptr<string>.Alloc(1).Reinterpret<int>());
        _ = Assert.Throws<InvalidCastException>(() => Ptr<int>.Alloc(1).Reinterpret<string>());
    }

    [Fact]
    public void BoxUnboxAndOffsetChainsReadTheRightByteWithoutViews()
    {
        Ptr<byte> bytes = Ptr<byte>.Alloc(2_048);
        for (int index = 0; index < 2_048; index++)
        {
            bytes[index] = (byte)(index * 7);
        }

        object boxed = new PtrBox<byte>(bytes);
        for (int index = 0; index < 1_000; index++)
        {
            boxed = new PtrBox<byte>(Ptr<byte>.Unbox(boxed) + 1);
        }

        Ptr<byte> end = Ptr<byte>.Unbox(boxed);
        Assert.Equal(1_000, end.ByteIndex);
        Assert.Equal(unchecked((byte)(1_000 * 7)), end.Value);
        Assert.Same(bytes.Array, end.Array);
        Assert.Null(end.ViewState);
    }

    [Fact]
    public void ViewsOfViewsAddressTheOriginalStorage()
    {
        Ptr<byte> bytes = Ptr<byte>.Alloc(2_048);
        for (int index = 0; index < 2_048; index++)
        {
            bytes[index] = (byte)(index * 7);
        }

        Ptr<ushort> words = bytes.Reinterpret<ushort>();
        for (int index = 0; index < 1_000; index++)
        {
            Ptr<byte> step = ((IPointerBox)new PtrBox<ushort>(words)).As<byte>() + 1;
            AssertFlat(step.ViewState);
            words = ((IPointerBox)new PtrBox<byte>(step)).As<ushort>();
            AssertFlat(words.ViewState);
        }
        Assert.Equal(1_000, words.ByteIndex);
        Assert.Equal((ushort)(bytes[1_000] | (bytes[1_001] << 8)), words.Value);
        Assert.Same(bytes.StorageIdentity, words.StorageIdentity);
    }

    // A view captures the storage and a byte offset, never another pointer or view.
    private static void AssertFlat(object? state)
    {
        Assert.NotNull(state);
        foreach (FieldInfo field in state.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            object? value = field.GetValue(state);
            Assert.False(value is Delegate or IPointerBox, userMessage: field.Name);
        }
    }
}
