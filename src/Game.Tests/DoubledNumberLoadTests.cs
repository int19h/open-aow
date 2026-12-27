using Aow.Formats;
using Aow.Formats.Json;
using Aow.Game.AI.Groups;
using Aow.Game.Saves;
using Aow.Game.World.Map;
using Microsoft.Extensions.Logging;

namespace Aow.Game.Tests;

/// <summary>
/// A map in which two objects of a kind have one number loads (own-formats.md 2.3, objects and their
/// copies). A unit, an item and a structure get a free number. Two groups keep the number, and each
/// unit that names it joins the last one.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class DoubledNumberLoadTests
{
    [PlayedSaveFact]
    public void ALoadGivesTheSecondObjectAFreeNumber()
    {
        JsonObject document = GameFiles.Import(File.ReadAllBytes(InstalledSave.Save), GameProfile.WorldMap.Profile, kind: "save", fileName: InstalledSave.Save).Document;
        List<JsonObject> objects = [];
        Collect(document);
        Dictionary<string, string> doubled = [];
        foreach (string kind in new[] { "Unit", "Item", "Structure", "AIGroup" })
        {
            // Two groups with units show which one the units join.
            JsonObject[] found = [.. objects.Where(value => Id(value).StartsWith($"{kind}[", comparisonType: StringComparison.Ordinal) && (kind != "AIGroup" || objects.Any(unit => (unit["Group"] as JsonString)?.Value == Id(value)))).Take(2)];
            doubled.Add(kind, Id(found[0]));
            found[1].Members[found[1].Members.FindIndex(static member => member.Name == "Id")] = new JsonMember("Id", new JsonString(Id(found[0])));
        }

        List<string> warnings = [];
        using InvariantFlowTests.InstalledSession session = new();
        (int, int, int) counts = Counts(session.Map);
        string saved = Path.Combine(InstalledSave.Root, "Save", $"doubled{FileBoundary.WriteExtension(DocumentKind.Save)}");
        using (Stream stream = RtlHost.Files.Open(saved, mode: FileOpenMode.Create))
        {
            stream.Write(GameFiles.Write(document));
        }

        using (ILoggerFactory factory = LoggerFactory.Create(builder => builder.AddProvider(new WarningList(warnings))))
        using (RtlHost.IsolateLoggerFactory(factory))
        {
            _ = session.Engine.LoadHsm(saved, edit: false, progress: null!, profile: GameProfile.WorldMap);
        }

        Assert.All(doubled.Values, id => Assert.Single(warnings, warning => warning.Contains($"{id} stands twice, at ", comparisonType: StringComparison.Ordinal)));
        StrategicMap map = (StrategicMap)session.Engine.HexSpriteMap!;
        map.Activate();
        int[] units = [.. map.UnitControl.Units.Select(static unit => unit.UnitId)];
        int[] items = [.. Enumerable.Range(0, count: map.ItemControl.GetCount()).Select(index => map.ItemControl[index].ItemId)];
        int[] structures = [.. Enumerable.Range(0, count: map.StructureControl.GetCount()).Select(index => map.StructureControl[index]!.StructureId)];
        Assert.Equal((units.Distinct().Count(), items.Distinct().Count(), structures.Distinct().Count()), (units.Length, items.Length, structures.Length));
        Assert.Equal(counts, Counts(map));

        AIGroup[] groups = [.. map.AIGroupManager.Groups.Where(group => $"AIGroup[{group.GroupId}]" == doubled["AIGroup"])];
        Assert.Equal(2, groups.Length);
        Assert.Empty(groups[0].Units);
        Assert.NotEmpty(groups[1].Units);

        void Collect(JsonValue value)
        {
            if (value is JsonObject holder)
            {
                objects.Add(holder);
                holder.Members.ForEach(member => Collect(member.Value));
            }
            else if (value is JsonArray list)
            {
                list.Items.ForEach(Collect);
            }
        }
    }

    private static (int Units, int Items, int Structures) Counts(StrategicMap map) => (map.UnitControl.GetCount(), map.ItemControl.GetCount(), map.StructureControl.GetCount());

    private static string Id(JsonObject value) => (value["Id"] as JsonString)?.Value ?? "";

    private sealed class WarningList(List<string> warnings) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new Logger(warnings);

        public void Dispose()
        {
        }

        private sealed class Logger(List<string> warnings) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull
                => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (logLevel == LogLevel.Warning)
                {
                    warnings.Add(formatter(state, exception));
                }
            }
        }
    }
}
