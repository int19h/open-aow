using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Game.Audio;
using Aow.Game.Combat;

using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

public sealed class MapNetSoundFailureTests
{
    private sealed class SoundOwner : EngineFixture.Owner
    {

        internal List<string> Events { get; } = [];

        public override int AddChild(EngineObject? child)
        {
            Events.Add("insert");
            _ = base.AddChild(child);
            return Members.Count - 1;
        }

        public override int RemoveChild(EngineObject? child)
        {
            Events.Add("remove");
            int index = Members.IndexOf(child!); // No test removes null.
            _ = base.RemoveChild(child);
            return index;
        }
    }

    private sealed class FailingSample : Sample
    {
        private FailingSample(ConstructionContext context, SampleData data) : base(context, sampleData: data)
        {
            _ = Assert.Single(AudioHost.SampleList);
            throw new InvalidDataException("sample");
        }

        internal static new FailingSample Create(SampleData data)
            => ConstructionContext.Create(data, static (context, value) => new FailingSample(context, data: value));
    }

    private sealed class Container(GameMap map) : MapContainer(map)
    {
        private readonly List<string> _events = [];

        public override int AddChild(EngineObject? child)
        {
            _events.Add("insert");
            return base.AddChild(child);
        }

        public override int RemoveChild(EngineObject? child)
        {
            _events.Add("remove");
            return base.RemoveChild(child);
        }

        public override void Clear()
        {
            _events.Add($"clear:{Count}");
            base.Clear();
        }
    }

    [Fact]
    public void PlainDynamicLevelRemainsPublishedUntilDestroy()
    {
        SoundOwner owner = new();
        // A level takes a container as its owner. This one passes membership on to the recorder.
        EngineFixture.ContainerOwner container = new(owner);
        MapLevel level = new(container);
        Assert.Same(level, Assert.Single(owner.Members));
        Assert.Same(container, level.Owner);
        Assert.Equal(0, level.Count);
        Assert.Equal(["insert"], owner.Events);
        level.Dispose();
        Assert.Empty(owner.Members);
        Assert.Equal(["insert", "remove"], owner.Events);
    }

    [Fact]
    public void PlainWorldAndCombatLevelsKeepTheRegisteredTypeAndOwner()
    {
        foreach (EngineClass? descriptor in new[] { EngineClass.Of<MapLevel>(), EngineClass.Of<CombatMapLevel>() })
        {
            SoundOwner owner = new();
            EngineFixture.ContainerOwner container = new(owner);
            MapLevel level = Assert.IsAssignableFrom<MapLevel>(descriptor.CreateInstance(container, holder: EngineFixture.Engine));
            Assert.IsType(descriptor.Type, @object: level);
            Assert.Same(level, Assert.Single(owner.Members));
            Assert.Same(container, level.Owner);
            Assert.Equal(0, level.Count);
            level.Dispose();
            Assert.Empty(owner.Members);
            Assert.Equal(["insert", "remove"], owner.Events);
        }
    }

    [Fact]
    public void FailedSampleLeavesTheList()
    {
        SampleList? oldSamples = AudioHost.SampleListOrNull;
        try
        {
            AudioHost.SampleList = [];
            SampleData data = SampleData.Create("reference");
            _ = Assert.Throws<InvalidDataException>(() => new SampleClass("FailingSample", FailingSample.Create).CreateInstance(data));
            Assert.Empty(AudioHost.SampleList.List.Take(AudioHost.SampleList.Count));
        }
        finally
        {
            AudioHost.SampleList = oldSamples;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingAndCorruptSdlWavesFailAgainOnRetry(bool corrupt)
    {
        SampleList? oldSamples = AudioHost.SampleListOrNull;
        SoundSystemList? oldSystems = AudioHost.SoundSystemsOrNull;
        string oldPath = AudioHost.BaseSoundEnginePath;
        string path = Path.Combine(AppContext.BaseDirectory, "9.3b-8-corrupt.wav");
        if (corrupt)
        {
            File.WriteAllBytes(path, bytes: [1, 2, 3]);
        }
        else
        {
            path += ".missing";
        }

        try
        {
            AudioHost.SampleList = [];
            AudioHost.SoundSystems = [];
            AudioHost.BaseSoundEnginePath = "";
            SdlSoundSystem.Install(mute: true, audioOutput: false);
            SampleDataClass meta = SdlSoundSystem.SampleData;
            for (int i = 0; i < 2; i++)
            {
                Exception? error = Record.Exception(() => meta.CreateInstance(path));
                if (corrupt)
                {
                    _ = Assert.IsType<InvalidDataException>(error);
                    Assert.Equal("Expected RIFF WAVE data.", error.Message);
                }
                else
                {
                    _ = Assert.IsType<FileNotFoundException>(error);
                }

                Assert.Empty(AudioHost.SampleList);
            }
        }
        finally
        {
            if (corrupt)
            {
                File.Delete(path);
            }

            AudioHost.SampleList = oldSamples;
            AudioHost.SoundSystems = oldSystems;
            AudioHost.BaseSoundEnginePath = oldPath;
        }
    }
}
