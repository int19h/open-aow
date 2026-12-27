// Translated from Sound.pas.
namespace Aow.Game.Audio;

/// <summary>
/// The sound data of one wave file. It never changes after its creation. The samples that play it share it, and it
/// goes with the last of them.
/// </summary>
public class SampleData
{
    public static SampleDataClass Descriptor { get; } = new("SampleData", Create, createEx: Create);

    // Sound.pas:674
    protected SampleData(string name) => Name = name;

    public string Name { get; }

    // Sound.pas:60
    public static SampleData Create(string name) => new(name);

    // Sound.pas:683
    // Sound data from memory has no name.
    public static SampleData Create(in WaveFormat format, object data, int size) => new("");

    public static Sample? CreateSample(SampleData sampleData) => AudioHost.SoundSystem?.SampleClass().CreateInstance(sampleData);
}
