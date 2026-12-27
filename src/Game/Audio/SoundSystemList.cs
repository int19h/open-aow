// Translated from Sound.pas.
using Aow.Rtl;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Audio;

// the registered sound system classes
public sealed class SoundSystemList : DelphiList<SoundSystemClass>
{
    // Sound.pas:1293
    // Only classes are registered, so every slot below the count holds one.
    public SoundSystemClass? Find(string name)
        => this.FirstOrDefault(soundSystem => CompareText(name, b: soundSystem!.Name) == 0);
}
