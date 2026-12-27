// Translated from NetworkE.pas.
using static Aow.Rtl.DelphiMemory;
using static Aow.Rtl.PointerMemory;

namespace Aow.Game.Net;

// FList, the memory streams of the packages that wait to be received
public sealed class PackageDataList
{
    private readonly List<MemoryStream> _list = [];

    // NetworkE.pas:883
    public int GetCount() => _list.Count;

    // NetworkE.pas:888
    public MemoryStream this[int index] => _list[index];

    // NetworkE.pas:905
    public void Add(MemoryStream stream)
    {
        MemoryStream copy = new();
        copy.SetLength(stream.Length);
        int byteCount = (int)copy.Length;
        Move(stream.GetBuffer().AsSpan(0, length: byteCount), destination: copy.GetBuffer().AsSpan(0, length: byteCount), count: byteCount);
        _list.Add(copy);
    }

    // NetworkE.pas:915
    public void AddData(object buffer, int byteCount)
    {
        MemoryStream stream = new();
        stream.SetLength(byteCount);
        Move(BufferBytes(buffer)[..byteCount], destination: stream.GetBuffer().AsSpan(0, length: byteCount), count: byteCount);
        _list.Add(stream);
    }

    // NetworkE.pas:935
    public void Delete(int index) => _list.RemoveAt(index);

    public int Count => GetCount();

    public sealed class PackageDataAccessor(PackageDataList target)
    {
        public MemoryStream this[int index] => target[index];
    }

    public PackageDataAccessor PackageData => new(this);
}
