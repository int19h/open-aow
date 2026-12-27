namespace Aow.Rtl;

public static class PointerMemory
{
    public static ReadOnlySpan<byte> BufferBytes(object? value) => value switch
    {
        null => default,
        byte[] bytes => bytes,
        ReadOnlyMemory<byte> memory => memory.Span,
        Memory<byte> memory => memory.Span,
        IPointerBox pointer => pointer.As<byte>().AsSpan(),
        _ => throw new InvalidCastException("Buffer has no byte storage")
    };

    public static T ReadLegacyRecord<T>(object value) => Ptr<T>.Unbox(value).Value;
}
