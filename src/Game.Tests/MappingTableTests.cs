using Aow.Engine;
using Aow.Formats;
using Aow.Game.Catalog;
using Aow.Game.Draw.Images;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class MappingTableTests
{
    [Fact]
    public void AbilityAndSpellTablesMatchTheGeneratedNames()
    {
        Assert.Equal(147, CatalogMaps.Abilities.Rows.Count);
        for (int slot = 0; slot <= 169; slot++)
        {
            string? generatedName = AbilityId.ToName(slot);
            Assert.Equal(generatedName, CatalogMaps.Abilities.NameOf(slot));
            if (generatedName is not null)
            {
                Assert.Equal(slot, CatalogMaps.Abilities.OriginalIndexOf(generatedName));
            }
        }

        Assert.Equal(108, CatalogMaps.Spells.Rows.Count);
        for (int slot = 0; slot <= 130; slot++)
        {
            string? generatedName = SpellId.ToName(slot);
            Assert.Equal(generatedName, CatalogMaps.Spells.NameOf(slot));
            if (generatedName is not null)
            {
                Assert.Equal(slot, CatalogMaps.Spells.OriginalIndexOf(generatedName));
            }
        }
    }

    [Fact]
    public void KindTablesMatchTheirConstantsIncludingConstructionControlZero()
    {
        AssertRows(CatalogMaps.CityEnchantments,
            ("FountainOfLife", (int)CityEnchantmentId.FountainOfLife),
            ("GoldRush", (int)CityEnchantmentId.GoldRush),
            ("AntiMagicShell", (int)CityEnchantmentId.AntiMagicShell),
            ("Warmonger", (int)CityEnchantmentId.Warmonger));
        AssertRows(CatalogMaps.ProductionOrders,
            ("ProduceUnit", ProduceUnit.Kind),
            ("ResearchSpell", ResearchSpell.Kind),
            ("Trade", Trade.Kind),
            ("Upgrade", Upgrade.Kind),
            ("Fortify", Fortify.Kind),
            ("Migrate", Migrate.Kind),
            ("Loot", Loot.Kind));
        AssertRows(CatalogMaps.ConstructionControls,
            ("ConstructionControl", 0),
            ("RebuildConstructionControl", 1),
            ("BuildRoadsControl", 2),
            ("TowerConstructionControl", 3),
            ("ShipyardConstructionControl", 4));
        AssertRows(CatalogMaps.DiplomaticProposals,
            ("DeclareWar", DeclareWar.Kind),
            ("OfferPeace", OfferPeace.Kind),
            ("ProposeAlliance", ProposeAlliance.Kind),
            ("SendMessage", SendMessage.Kind),
            ("ThreatenToAttack", ThreatenToAttack.Kind),
            ("MakeTribute", MakeTribute.Kind),
            ("BreakAlliance", BreakAlliance.Kind),
            ("ImpersonatedMessage", ImpersonatedMessage.Kind),
            ("SuggestAllianceBreak", SuggestAllianceBreak.Kind),
            ("SuggestWarDeclaration", SuggestWarDeclaration.Kind));
    }

    [Fact]
    public void ConstructionControlIdsResolveThroughTheSameOriginalValues()
    {
        ConstructionControlList controls = new(null);
        try
        {
            _ = controls.AddChild(new ConstructionControl(null) { Holder = EngineFixture.Engine });
            _ = controls.AddChild(new RebuildConstructionControl(null) { Holder = EngineFixture.Engine });
            foreach (MappingTableRow row in CatalogMaps.ConstructionControls.Rows.Take(2))
            {
                ConstructionControl? control = controls.FindId(row.OriginalIndex);
                Assert.NotNull(control);
                Assert.Equal(row.Name, control.GetType().Name);
            }
        }
        finally
        {
            controls.Dispose();
        }
    }

    [Fact]
    public void DataTablesLockEveryBaseGameRowCountAndRepresentativeNames()
    {
        Assert.Equal(142, CatalogMaps.Units.Rows.Count);
        Assert.Equal(12, CatalogMaps.Races.Rows.Count);
        Assert.Equal(83, CatalogMaps.Items.Rows.Count);
        Assert.Equal(36, CatalogMaps.Heroes.Rows.Count);
        Assert.Equal(50, CatalogMaps.HeroLibrary.Rows.Count);
        Assert.Equal(91, CatalogMaps.Text.Rows.Count);
        Assert.Equal(0, CatalogMaps.Units.OriginalIndexOf("Human.Archer"));
        Assert.Equal("Yeti", CatalogMaps.Units.NameOf(41));
        Assert.Equal("HighMen.Hero", CatalogMaps.Heroes.NameOf(7));
        Assert.Equal("Leader.Leader.Elf", CatalogMaps.Heroes.NameOf(22));
        Assert.Equal("Ham", CatalogMaps.HeroLibrary.NameOf(27));
        Assert.Equal("VenemousTrident", CatalogMaps.Items.NameOf(154, library: "SystemLibrary"));
        Assert.Equal("TributeG", CatalogMaps.Text.NameOf(118));
        Assert.Equal("HelpTheMagicManagmentFloater", CatalogMaps.Text.NameOf(506));
        Assert.Equal("DarkElf", CatalogName.Slug("DARK ELF"));
        Assert.Equal("Ai", CatalogName.Slug("AI"));
        Assert.Equal("G", CatalogName.Slug("G"));
    }

    [InstalledFact(
        "Release/Release.hss",
        "Release/Ability.pfs",
        "Release/Unitres.pfs",
        "Release/Unitgfx.pfs",
        "Release/HERORES.PFS",
        "Release/HEROES.PFS",
        "Release/ITEMGFX.PFS",
        "Release/ITEMS.PFS",
        "Release/FACERES.PFS",
        "Release/comb_res.pfs",
        "Release/Spells.pfs",
        "Release/TEXT.pfs")]
    public void ShippedRowsMatchEveryDataDerivedName()
    {
        EngineClass[] enlisted = EnlistGameClasses();
        string userDirectory = Path.Combine(Path.GetTempPath(), $"open-aow-k468-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(userDirectory);
        IFileSystem previousFiles = RtlHost.Files;
        string previousImages = ImageLibraries.BaseImageLibraryPath;
        GamePack original = EngineFixture.Engine.GamePack;
        GamePack loaded = GamePack.Create(EngineFixture.Engine, holder: EngineFixture.Engine);
        try
        {
            LayeredFileSystem files = new(InstalledSave.Root, userDirectory: userDirectory);
            _ = files.SetCurrentDirectory(InstalledSave.Root);
            RtlHost.Files = files;
            ImageLibraries.BaseImageLibraryPath = InstalledSave.Root + Path.DirectorySeparatorChar;
            EngineFixture.Engine.GamePack = loaded;
            EngineFixture.Engine.LoadHss(
                Path.Combine(InstalledSave.Root, "Release", "Release.hss"),
                edit: false,
                progress: null,
                profile: GameProfile.ScenarioSet);
            AssertShippedRows(loaded);
        }
        finally
        {
            EngineFixture.Engine.GamePack = original;
            RtlHost.Files = previousFiles;
            ImageLibraries.BaseImageLibraryPath = previousImages;
            loaded.Dispose();
            EngineFixture.Engine.UnregisterEngineClasses(enlisted);
            Directory.Delete(userDirectory, recursive: true);
        }
    }

    private static void AssertShippedRows(GamePack pack)
    {
        List<(RaceResource Resource, int Slot)> raceRows = NonNullRows(pack.RaceResources.Count,
            get: index => pack.RaceResources[index]);
        RaceResource[] races = [.. raceRows.Select(row => row.Resource)];
        AssertInstalledRows(CatalogMaps.Races,
            expected: raceRows.Select(row => (CatalogName.ForRace(row.Resource), row.Slot)).ToArray());
        for (int index = 0; index < races.Length; index++)
        {
            Assert.Equal(CatalogMaps.Races.NameOf(raceRows[index].Slot), races[index].StableKey.Name);
        }

        List<(UnitResource Resource, int Slot)> unitRows = NonNullRows(pack.UnitResources.Count,
            get: index => pack.UnitResources[index]);
        UnitResource[] units = [.. unitRows.Select(row => row.Resource)];
        IReadOnlyList<string> unitNames = CatalogName.ForUnits(units, findRace: pack.RaceResources.FindRaceResource);
        AssertInstalledRows(CatalogMaps.Units,
            expected: unitRows.Select((row, index) => (unitNames[index], row.Slot)).ToArray());
        for (int index = 0; index < units.Length; index++)
        {
            Assert.Equal(unitNames[index], units[index].StableKey.Name);
        }

        List<(HeroResource Resource, int Slot)> heroRows = NonNullRows(pack.HeroResources.Count,
            get: index => pack.HeroResources[index]);

        HeroResource[] heroes = [.. heroRows.Select(row => row.Resource)];
        IReadOnlyList<string> heroNames = CatalogName.ForHeroResources(heroes, findRace: pack.RaceResources.FindRaceResource);
        AssertInstalledRows(CatalogMaps.Heroes,
            expected: heroRows.Select((row, index) => (heroNames[index], row.Slot)).ToArray());
        for (int index = 0; index < heroes.Length; index++)
        {
            Assert.Equal(heroNames[index], heroes[index].StableKey.Name);
        }

        Hero[] libraryHeroes = [.. pack.HeroLibraries.SystemLibrary.Heroes];
        AssertInstalledRows(CatalogMaps.HeroLibrary,
            expected: libraryHeroes.Select(hero => (CatalogName.ForLibraryHero(hero), hero.LibraryId)).ToArray());
        foreach (Hero hero in libraryHeroes)
        {
            Assert.Equal(CatalogMaps.HeroLibrary.NameOf(hero.LibraryId), hero.LibraryKindKey?.Name);
        }

        Item[] items = [.. pack.ItemLibraries.SystemLibrary.Items];
        AssertInstalledRows(CatalogMaps.Items,
            expected: items.Select(item => (CatalogName.ForItem(item), item.LibraryId)).ToArray(),
            library: "SystemLibrary");
        foreach (Item item in items)
        {
            Assert.Equal(CatalogMaps.Items.NameOf(item.LibraryId, library: "SystemLibrary"), item.KindKey?.Name);
        }

        TextControlItem[] texts = [.. Enumerable.Range(0, pack.TextControl.Count).Select(pack.TextControl.GetItem).Select(item => item!)];
        AssertInstalledRows(CatalogMaps.Text,
            expected: texts.Select(item => (CatalogName.ForText(item), item.Id)).ToArray());
        foreach (TextControlItem item in texts)
        {
            Assert.Equal(CatalogMaps.Text.NameOf(item.Id), item.StableKey.Name);
        }

        CatalogKey raceKey = races[0].StableKey;
        RenameStoredName(races[0], value: "Localized race");
        Assert.Equal(raceKey, races[0].StableKey);

        CatalogKey unitKey = units[0].StableKey;
        RenameStoredName(units[0], value: "Localized unit");
        Assert.Equal(unitKey, units[0].StableKey);
        Assert.Same(units[0], pack.UnitResources.Find(unitKey));
        Assert.Null(pack.UnitResources.Find(new CatalogKey("other", Name: unitKey.Name)));

        CatalogKey heroResourceKey = heroes[0].StableKey;
        RenameStoredName(heroes[0], value: "Localized hero resource");
        Assert.Equal(heroResourceKey, heroes[0].StableKey);

        CatalogKey? itemKey = items[0].KindKey;
        items[0].OwnerName = "Localized item";
        Assert.Equal(itemKey, items[0].KindKey);

        CatalogKey? libraryHeroKey = libraryHeroes[0].LibraryKindKey;
        libraryHeroes[0].HeroName = "Localized library hero";
        Assert.Equal(libraryHeroKey, libraryHeroes[0].LibraryKindKey);

        CatalogKey textKey = texts[0].StableKey;
        texts[0].Name = "Localized text";
        Assert.Equal(textKey, texts[0].StableKey);
    }

    [Fact]
    public void LateListChangesAssignOnlyNewRowsAndResolveAUnitReferenceOnce()
    {
        using UnitResourceList catalog = new(null) { Holder = EngineFixture.Engine };
        using UnitResource baseResource = new(null) { Holder = EngineFixture.Engine };
        catalog.SetChild(0, child: baseResource);
        catalog.RefreshKeys();
        CatalogKey baseKey = baseResource.StableKey;
        Assert.Equal("Human.Archer", baseKey.Name);

        using UnitResource customResource = new(null) { Holder = EngineFixture.Engine };
        RenameStoredName(customResource, value: "Custom Unit");
        catalog.SetChild(237, child: customResource);
        CatalogKey customKey = customResource.StableKey;
        Assert.Equal("CustomUnit", customKey.Name);
        Assert.Same(customResource, catalog.Find(customKey));
        Assert.Null(catalog.Find(new CatalogKey("other", Name: customKey.Name)));
        Assert.Equal(baseKey, baseResource.StableKey);

        UnitReference reference = new(customKey, resource: null);
        Assert.Same(reference, reference.Resolve(catalog));
        Assert.Same(customResource, reference.Resource);
        Assert.Same(reference, reference.Resolve(catalog));
        Assert.Same(customResource, reference.Resource);
    }

    private static void RenameStoredName<T>(T instance, string value) where T : class
        => typeof(T).GetProperty("Name")!.SetValue(instance, value);

    private static List<(T Resource, int Slot)> NonNullRows<T>(int count, Func<int, T?> get) where T : class
    {
        List<(T Resource, int Slot)> rows = [];
        for (int slot = 0; slot < count; slot++)
        {
            if (get(slot) is { } resource)
            {
                rows.Add((resource, slot));
            }
        }

        return rows;
    }

    private static EngineClass[] EnlistGameClasses()
    {
        Dictionary<int, EngineClass?> table = EngineFixture.Engine.ClassTable;
        Dictionary<int, EngineClass> added = [];
        foreach (EngineClass engineClass in EngineClass.All)
        {
            if (engineClass.Type.Assembly != typeof(MapObjectResource).Assembly)
            {
                continue;
            }

            if (table.ContainsKey(engineClass.ClassId) || added.ContainsKey(engineClass.ClassId))
            {
                continue;
            }

            added[engineClass.ClassId] = engineClass;
        }

        EngineClass[] classes = [.. added.Values];
        EngineFixture.Engine.RegisterEngineClasses(classes);
        return classes;
    }

    private static void AssertInstalledRows(
        MappingTable table,
        IReadOnlyList<(string Name, int OriginalIndex)> expected,
        string? library = null)
    {
        Assert.Equal(expected.Count, table.Rows.Count);
        foreach ((string name, int originalIndex) in expected)
        {
            Assert.Equal(name, table.NameOf(originalIndex, library));
            Assert.Equal(originalIndex, table.OriginalIndexOf(name, library));
        }
    }

    private static void AssertRows(MappingTable table, params (string Name, int Slot)[] expected)
    {
        Assert.Equal(expected.Length, table.Rows.Count);
        foreach ((string name, int slot) in expected)
        {
            Assert.Equal(name, table.NameOf(slot));
            Assert.Equal(slot, table.OriginalIndexOf(name));
        }
    }
}
