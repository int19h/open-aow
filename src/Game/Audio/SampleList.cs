// Translated from Sound.pas.
using System.Collections;

namespace Aow.Game.Audio;

public sealed class SampleList : IEnumerable<Sample>, IDisposable
{
    private readonly List<Sample> _items = [];

    public bool IsDisposed { get; private set; }

    public int Count => _items.Count;

    public Sample this[int index] => _items[index];

    public void Add(Sample sample) => _items.Add(sample);

    public bool Remove(Sample sample) => _items.Remove(sample);

    public bool Contains(Sample sample) => _items.Contains(sample);

    public IEnumerator<Sample> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void Dispose()
    {
        IsDisposed = true;
        Clear();
    }

    public void Clear()
    {
        TeardownSequence teardown = new();
        for (int i = Count - 1; i >= 0; i--)
        {
            Sample sample = _items[i];
            teardown.Step("sample", step: sample.Dispose);
        }

        _items.Clear();
        teardown.Finish();
    }
}
