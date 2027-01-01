using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Game.World.Terrain;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>Issue 676: Resource in the whole game.</summary>
public sealed class StormResource676Tests(ITestOutputHelper output) : StormFinish676TestBase(output)
{
    [InstalledCreateFact]
    public Task ASaveInATownQuakeLoadsWithTheCityAtRest() => RunAlone(static (form, report) =>
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        City city = map.Players[map.SeatedPlayer!.Value].Structures.OfType<City>().First(static city => city.Owner is not null);
        City.Modes modeAtRest = city.Mode;
        MapCoordinate place = new(city.HexX, city.HexY, city.HexLevel);
        EnginePersistableFactory factory = new(ui.Engine);
        city.Mode |= City.Modes.WarMode;
        ObjectNode tree = TreeWriter.WriteObject(city, factory: factory);
        city.Mode = modeAtRest;
        ObjectNode stored = new(tree.ClassName, slot: tree.Slot);
        foreach ((string name, TreeValue value) in tree.Members)
        {
            stored.Add(name, value: name == "Mode" && value is SetNode mode ? new SetNode(mode.TypeName, width: mode.Width, mask: mode.Mask | (ulong)City.Modes.TownQuake) : value);
        }

        Assert.Equal((ulong)(modeAtRest | City.Modes.WarMode | City.Modes.TownQuake), actual: Assert.IsType<SetNode>(stored.Find("Mode")).Mask);
        City older = new(null, holder: map);
        TreeReader.ReadObject(stored, persistable: older, factory: factory);
        _ = report.AppendLine($"mode of an older save: {older.Mode}");

        city.StartTownQuake();
        string name676 = SaveName(ui);
        ui.Engine.SaveHsm(name676, progress: null, profile: GameProfile.WorldMap);
        Assert.Equal(modeAtRest | City.Modes.TownQuake, actual: city.Mode);
        Load(ui, name: name676);
        City loaded = ui.Engine.StrategicMap.Players[ui.Engine.StrategicMap.SeatedPlayer!.Value].Structures.OfType<City>().Single(city => new MapCoordinate(city.HexX, city.HexY, city.HexLevel) == place);
        _ = report.AppendLine($"mode of a new save: {loaded.Mode}");
        Assert.Equal(modeAtRest | City.Modes.WarMode, actual: older.Mode);
        Assert.Equal(modeAtRest, actual: loaded.Mode);
    });

    // Tremors and the insect swarm play a looped sound until their event ends. A battle that closes before that ends
    // the event too.
    [InstalledCreateFact]
    public Task ABattleSpellThatIsClosedStopsItsLoopedSound() => RunAlone(static (form, report) =>
    {
        SampleData data = SampleData.Create("Storm676");
        Sample sound = Sample.Create(data);
        CombatAbilityRangedTokenEvent tokenEvent = new(null) { Holder = form.UI.Engine.StrategicMap };
        Sound(tokenEvent) = sound;
        Assert.Contains(sound, collection: AudioHost.SampleList);
        tokenEvent.Dispose();
        bool isPlaying = AudioHost.SampleList.Contains(sound);
        _ = report.AppendLine($"sound after the event: {isPlaying}");
        Assert.False(isPlaying);
    });

    [InstalledCreateFact]
    public Task ASpellThatIsDroppedTakesItsPicture() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        Hero caster = PlaceCaster(map);
        MapCoordinate location = caster.Location;
        (GlobalTargetSpellTokenEvent TokenEvent, SpellId SpellId)[] spells =
        [
            (new TornadoTokenEvent(null) { Holder = map }, SpellId.Tornado),
            (new VortexTokenEvent(null) { Holder = map }, SpellId.Vortex),
            (new HealingShowersTokenEvent(null) { Holder = map }, SpellId.HealingShowers),
        ];
        int countBefore = map.DynamicFixedVisibleHexSprite.Count;
        foreach ((GlobalTargetSpellTokenEvent tokenEvent, SpellId spellId) in spells)
        {
            tokenEvent.Initialize(spellId, playerIndex: caster.Player, sourceId: caster.UnitId, mana: 0);
            tokenEvent.Location = location;
            Assert.True(tokenEvent.Process(caster, executeCount: 0));
            Assert.True(map.DynamicFixedVisibleHexSprite.Count > countBefore);
            tokenEvent.Dispose();
            _ = report.AppendLine($"{spellId}: pictures {countBefore} before, {map.DynamicFixedVisibleHexSprite.Count} after");
        }

        Assert.Equal(countBefore, actual: map.DynamicFixedVisibleHexSprite.Count);
    });
}
