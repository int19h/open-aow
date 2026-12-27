// Translated from Sound.pas.
using Aow.Rtl;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Audio;

// the loaded TSampleData
public sealed class SampleDataList : DelphiList<SampleData>
{
    // Sound.pas:659
    // The list holds no empty slot.
    public SampleData? Find(string name)
        => this.FirstOrDefault(sample => CompareText(name, b: sample!.Name) == 0);
}
