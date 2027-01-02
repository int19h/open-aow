using System.Buffers.Binary;
using Aow.Formats;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 790. A repeated opening of a city checks the tactical template once and builds the map again.</summary>
public sealed class CheckedTemplate790Tests
{
    private const int Openings = 30;

    // The generators after 30 open-draw-hide cycles of the seated city, with the game seed set to
    // 4321 and the picture seed set to 8000. Measured before the template was kept.
    private const int GameSeedAfterThirtyOpenings = 4_321;
    private const int PictureSeedAfterThirtyOpenings = -1_502_821_764;
    private const int DefendersSeedAfterThirtyOpenings = 2_141_721_213;

    [InstalledFact]
    public void ThirtyOpeningsOfOneCityCheckTheTemplateOnce()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            City city = SeatedCity(Prepare(form));
            List<FileLogRecord> log = [];
            WithLog(log, () =>
            {
                for (int i = 0; i < Openings; i++)
                {
                    form.UI.CityScreen.ShowCity(city);
                    form.UI.CityScreen.CloseCity();
                }
            });
            Assert.Equal(expected: 1, actual: TacticalChecks(log));
        });

    [InstalledFact]
    public void ACityAndAProductionPlaceCheckEachTemplateOnce()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            StrategicMap map = Prepare(form);
            City city = SeatedCity(map);
            ProductionPlace place = FirstProductionPlace(map);
            List<FileLogRecord> log = [];
            WithLog(log, () =>
            {
                for (int i = 0; i < Openings; i++)
                {
                    form.UI.CityScreen.ShowCity(city);
                    form.UI.CityScreen.CloseCity();
                }

                for (int i = 0; i < Openings; i++)
                {
                    form.UI.ProductionScreen.ShowPlace(place);
                    form.UI.ProductionScreen.Window.Visible = false;
                }
            });
            int distinct = log.Where(static record => record.Report.Profile.Name == GameProfile.TacticalMap.Name)
                .Select(static record => record.Path)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
            Assert.True(distinct >= 1);
            Assert.Equal(expected: distinct, actual: TacticalChecks(log));
        });

    [InstalledFact]
    public void AChangedTemplateIsReadAgain()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            City city = SeatedCity(Prepare(form));
            List<FileLogRecord> log = [];
            WithLog(log, () =>
            {
                OpenPreview(form, city);
                string template = RtlHost.Files.HostPath(Assert.Single(log).Path);
                string shadow = Shadow(template);
                File.WriteAllBytes(shadow, bytes: File.ReadAllBytes(template));
                OpenPreview(form, city);
                byte[] grown = File.ReadAllBytes(shadow);
                Array.Resize(ref grown, newSize: grown.Length + 1);
                File.WriteAllBytes(shadow, bytes: grown);
                OpenPreview(form, city);
            });
            Assert.Equal(expected: 3, actual: TacticalChecks(log));
        });

    [InstalledFact]
    public void TheThirtiethOpeningMatchesTheFirstPixelForPixel()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            City city = SeatedCity(Prepare(form));
            ushort[]? first = null;
            ushort[]? last = null;
            for (int i = 0; i < Openings; i++)
            {
                ushort[] pixels = SamePicture(form, city);
                first ??= pixels;
                last = pixels;
            }

            Assert.Equal(expected: first, actual: last);
        });

    [InstalledFact]
    public void AUnitThatArrivesIsInTheLaterPicture()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            StrategicMap map = Prepare(form);
            City city = SeatedCity(map);
            ushort[] before = SamePicture(form, city);
            AddWalker(map, city);
            ushort[] arrived = SamePicture(form, city);
            ushort[]? last = null;
            for (int i = 0; i < Openings - 2; i++)
            {
                last = SamePicture(form, city);
            }

            Assert.NotEqual(expected: before, actual: arrived);
            Assert.Equal(expected: arrived, actual: last);
        });

    [InstalledFact]
    public void ThirtyOpeningsLeaveTheRandomGeneratorsWhereTheyWere()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            City city = SeatedCity(Prepare(form));
            // One opening loads the combat pictures before the seeds are pinned, as the measurement did.
            DrawCity(form, city);
            form.UI.Engine.Random.Seed = 4_321;
            PresentationRandom.Seed = 8_000;
            for (int i = 0; i < Openings; i++)
            {
                DrawCity(form, city);
            }

            Assert.Equal(expected: GameSeedAfterThirtyOpenings, actual: form.UI.Engine.Random.Seed);
            Assert.Equal(expected: PictureSeedAfterThirtyOpenings, actual: PresentationRandom.Seed);
            Assert.Equal(expected: DefendersSeedAfterThirtyOpenings, actual: form.UI.Engine.StrategicMap.DefendersSeed);
        });

    [InstalledFact]
    public void ADamagedTemplateShowsTheSameMessageAndStaysOutOfTheCache()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            City city = SeatedCity(Prepare(form));
            List<FileLogRecord> log = [];
            List<string> messages = [];
            Action<string> previousMessage = LegacyApplication.MessageHandler;
            LegacyApplication.MessageHandler = messages.Add;
            try
            {
                WithLog(log, () =>
                {
                    OpenPreview(form, city);
                    string template = RtlHost.Files.HostPath(Assert.Single(log).Path);
                    File.WriteAllBytes(Shadow(template), bytes: [1, 2, 3, 4]);
                    log.Clear();
                    messages.Clear();
                    OpenPreview(form, city);
                    OpenPreview(form, city);
                });
            }
            finally
            {
                LegacyApplication.MessageHandler = previousMessage;
            }

            Assert.Equal(expected: 2, actual: messages.Count);
            Assert.Equal(messages[0], messages[1]);
            Assert.NotEqual(expected: "", actual: messages[0]);
            Assert.Equal(expected: 2, actual: TacticalChecks(log));
            Assert.All(log, static record => Assert.False(record.Succeeded));
            Assert.False(form.UI.Engine.HoldsCheckedTemplate);
        });

    private static StrategicMap Prepare(MainForm form)
    {
        StrategicMap map = SmallWindowTests.Map(form);
        form.UI.Engine.Hooks.SuppressAI = true;
        return map;
    }

    private static void OpenPreview(MainForm form, City city)
    {
        RandomBattleMapGenerator generator = new(form.UI.Engine);
        using CombatMap? preview = generator.BuildGuardedPreview(hexX: city.HexX, hexY: city.HexY, hexLevel: city.HexLevel);
    }

    private static void DrawCity(MainForm form, City city) => _ = DrawnCity(form, city);

    // One draw of the open city, without a strategic frame. The address sequence and the picture seed
    // start again, so the animation of the map is at the same place each time. The live map is built again.
    private static ushort[] SamePicture(MainForm form, City city)
    {
        ObjectAddress.Restart();
        form.UI.Engine.Random.Seed = 4_321;
        PresentationRandom.Seed = 8_000;
        form.UI.CityScreen.ShowCity(city);
        WindowManager manager = form.UI.General.Manager;
        manager.IsDrawn = false;
        manager.DrawSurface(form.Display.ActiveDisplayController!.GetSurface(1));
        ushort[] pixels = MapPixels(form);
        form.UI.CityScreen.Window.Visible = false;
        return pixels;
    }

    private static ushort[] DrawnCity(MainForm form, City city)
    {
        form.UI.CityScreen.ShowCity(city);
        TitleSceneSizeTests.Step(form);
        ushort[] pixels = MapPixels(form);
        form.UI.CityScreen.Window.Visible = false;
        TitleSceneSizeTests.Step(form);
        return pixels;
    }

    private static ushort[] MapPixels(MainForm form)
    {
        UserDrawBox view = form.UI.CityScreen.MapView;
        Surface back = form.Display.ActiveDisplayController!.GetSurface(1)!;
        SurfaceLock surfaceLock = back.Lock();
        Assert.True(surfaceLock.IsReady);
        try
        {
            LockedSurface surface = surfaceLock.Surface;
            int left = view.AbsoluteLeft;
            int top = view.AbsoluteTop;
            int width = view.WinWidth;
            int height = view.WinHeight;
            ushort[] pixels = new ushort[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = surface.DataIndex + ((top + y) * surface.Pitch) + ((left + x) * 2);
                    pixels[(y * width) + x] = BinaryPrimitives.ReadUInt16LittleEndian(surface.Data.AsSpan(index));
                }
            }

            return pixels;
        }
        finally
        {
            _ = back.Unlock();
        }
    }

    private static void AddWalker(StrategicMap map, City city)
    {
        ArmyHSList armies = new(null) { Holder = map.Engine };
        try
        {
            _ = city.ListArmies(armies);
            if (armies.Count > 0)
            {
                Army army = armies[0].Army;
                Assert.True(army.Units.AddUnit(NewWalker(map, player: army.Player ?? map.SeatedPlayer!.Value)));
                return;
            }
        }
        finally
        {
            armies.Dispose();
        }

        ArmyHexSprite sprite = new(null) { Holder = map };
        sprite.Army.SetPlayer(map.SeatedPlayer);
        Assert.True(sprite.Army.AddUnit(NewWalker(map, player: map.SeatedPlayer!.Value)));
        Assert.True(map.PlaceHex(sprite, city.HexX, city.HexY, mapLevel: city.HexLevel));
    }

    private static Unit NewWalker(StrategicMap map, PlayerId player)
    {
        UnitResourceList resources = map.Engine.GamePack.UnitResources;
        for (int i = 0; i < resources.Count; i++)
        {
            if (resources.GetUnitResourceOrNull(i) is { } resource)
            {
                Unit unit = new(null) { Holder = map, Player = player };
                unit.SetUnitResource(resource);
                if (unit.MoveTypes == MoveTypes.Walking)
                {
                    return unit;
                }

                unit.Dispose();
            }
        }

        throw new InvalidOperationException("No unit walks.");
    }

    private static string Shadow(string template)
    {
        LayeredFileSystem files = Assert.IsType<LayeredFileSystem>(RtlHost.Files);
        string relative = Path.GetRelativePath(relativeTo: InstalledSave.Root, path: template);
        Assert.False(relative.StartsWith("..", comparisonType: StringComparison.Ordinal));
        string shadow = Path.Combine(files.UserDirectory, relative);
        _ = Directory.CreateDirectory(Path.GetDirectoryName(shadow)!);
        return shadow;
    }

    private static City SeatedCity(StrategicMap map)
    {
        Player player = map.Players[map.SeatedPlayer];
        for (int i = 0; i < player.Structures.Count; i++)
        {
            if (player.Structures[i] is City city)
            {
                return city;
            }
        }

        throw new InvalidOperationException("The seated player has no city.");
    }

    private static ProductionPlace FirstProductionPlace(StrategicMap map)
    {
        for (int playerIndex = 0; playerIndex < map.Players.Count; playerIndex++)
        {
            Player player = map.Players[playerIndex];
            for (int i = 0; i < player.Structures.Count; i++)
            {
                if (player.Structures[i] is ProductionPlace place)
                {
                    return place;
                }
            }
        }

        throw new InvalidOperationException("The map has no production place.");
    }

    private static void WithLog(List<FileLogRecord> log, Action body)
    {
        Action<FileLogRecord>? previous = FileBoundary.Log;
        FileBoundary.Log = log.Add;
        try
        {
            body();
        }
        finally
        {
            FileBoundary.Log = previous;
        }
    }

    private static int TacticalChecks(List<FileLogRecord> log)
        => log.Count(static record => record.Report.Profile.Name == GameProfile.TacticalMap.Name);
}
