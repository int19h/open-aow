// Translated from Sound.pas.
using System.Collections;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Audio;

public sealed class SoundSystemList : IEnumerable<SoundSystemClass>
{
    private readonly List<SoundSystemClass> _items = [];

    public int Count => _items.Count;

    public SoundSystemClass this[int index] => _items[index];

    public void Add(SoundSystemClass soundSystem) => _items.Add(soundSystem);

    public void Clear() => _items.Clear();

    public IEnumerator<SoundSystemClass> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public SoundSystemClass? Find(string name)
        => _items.FirstOrDefault(soundSystem => CompareText(name, b: soundSystem.Name) == 0);
}
