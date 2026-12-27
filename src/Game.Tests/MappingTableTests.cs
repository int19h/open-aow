using Aow.Formats;
using Aow.Game.Catalog;
using Aow.Game.Combat;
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
        Assert.Equal(1_020, CatalogMaps.MapObjects.Rows.Count);
        Assert.Equal(89, CatalogMaps.Faces.Rows.Count);
        Assert.Equal(182, CatalogMaps.UnitGraphics.Rows.Count);
        Assert.Equal(123, CatalogMaps.ItemGraphics.Rows.Count);
        Assert.Equal(0, CatalogMaps.Units.OriginalIndexOf("Human.Archer"));
        Assert.Equal("Yeti", CatalogMaps.Units.NameOf(41));
        Assert.Equal("HighMen.Hero", CatalogMaps.Heroes.NameOf(7));
        Assert.Equal("Leader.Leader.Elf", CatalogMaps.Heroes.NameOf(22));
        Assert.Equal("Ham", CatalogMaps.HeroLibrary.NameOf(27));
        Assert.Equal("VenemousTrident", CatalogMaps.Items.NameOf(154, library: "SystemLibrary"));
        Assert.Equal("TributeG", CatalogMaps.Text.NameOf(118));
        Assert.Equal("HelpTheMagicManagmentFloater", CatalogMaps.Text.NameOf(506));
        Assert.Equal("Surface.Hex.Water.1", CatalogMaps.MapObjects.NameOf(37_864_491, library: "scenario"));
        Assert.Equal("Surface.Hex.Water.10", CatalogMaps.MapObjects.NameOf(601_072, library: "scenario"));
        Assert.Equal("Combat.Crypt.Wall.1", CatalogMaps.MapObjects.NameOf(63_300_780, library: "combat"));
        Assert.Equal("HumanLeader", CatalogMaps.Faces.NameOf(0));
        Assert.Equal("VnNih", CatalogMaps.Faces.NameOf(36));
        Assert.Equal("HoodedSilhouette", CatalogMaps.Faces.NameOf(360));
        Assert.Equal("YakaAvatar", CatalogMaps.UnitGraphics.NameOf(22));
        Assert.Equal("FrostlingHeroLeader", CatalogMaps.UnitGraphics.NameOf(49));
        Assert.Equal("Syron", CatalogMaps.UnitGraphics.NameOf(221));
        Assert.Equal("RedSword", CatalogMaps.ItemGraphics.NameOf(2));
        Assert.Equal("IvyRing", CatalogMaps.ItemGraphics.NameOf(259));
        Assert.Equal("SpellScroll3", CatalogMaps.ItemGraphics.NameOf(319));
        Assert.Equal("DarkElf", CatalogName.Slug("DARK ELF"));
        Assert.Equal("Ai", CatalogName.Slug("AI"));
        Assert.Equal("G", CatalogName.Slug("G"));
    }

    [Fact]
    public void MapObjectNamesUseReadableWordsWithoutEditorControlsOrInternalFieldNumbers()
    {
        Assert.Equal(439, CatalogMaps.MapObjects.Rows.Count(row => row.Library == "scenario"));
        Assert.Equal(581, CatalogMaps.MapObjects.Rows.Count(row => row.Library == "combat"));
        foreach (MappingTableRow row in CatalogMaps.MapObjects.Rows)
        {
            Assert.NotEmpty(row.Name);
            Assert.DoesNotMatch(
                @"(?:^|\.)(?:[A-Za-z]*MORu?|CTerrainu|EResourceGrid\d+|HiddenResourceGrid|DeveloperResourceGrid|Level\d+|DecorationType\d+|MapFieldResponse(?:Minus)?\d+|Reserved)(?:\.|$)",
                row.Name);
        }
    }

    [Fact]
    public void NoCommittedNameEndsInADerivedIdSuffix()
    {
        MappingTable[] tables =
        [
            CatalogMaps.Abilities, CatalogMaps.Spells, CatalogMaps.CityEnchantments, CatalogMaps.ProductionOrders,
            CatalogMaps.ConstructionControls, CatalogMaps.DiplomaticProposals, CatalogMaps.Units, CatalogMaps.Races,
            CatalogMaps.Items, CatalogMaps.Heroes, CatalogMaps.HeroLibrary, CatalogMaps.Text, CatalogMaps.Faces, CatalogMaps.UnitGraphics,
            CatalogMaps.ItemGraphics,
        ];
        foreach (MappingTable table in tables)
        {
            foreach (MappingTableRow row in table.Rows)
            {
                Assert.DoesNotMatch(@"\.\d+$", row.Name);
            }
        }

        Assert.DoesNotContain(CatalogMaps.MapObjects.Rows,
            row => System.Text.RegularExpressions.Regex.IsMatch(row.Name, pattern: @"^(?:Combat\.)?[A-Za-z]+\.\d+$"));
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
        string userDirectory = Path.Combine(Path.GetTempPath(), $"open-aow-k468-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(userDirectory);
        IFileSystem previousFiles = RtlHost.Files;
        string previousImages = ImageLibraries.BaseImageLibraryPath;
        GameEngine engine = Startup.CreateEngine(PlayerInput.Unattended);
        CombatClasses.Register(engine);
        GamePack loaded = engine.GamePack;
        try
        {
            LayeredFileSystem files = new(InstalledSave.Root, userDirectory: userDirectory);
            _ = files.SetCurrentDirectory(InstalledSave.Root);
            RtlHost.Files = files;
            ImageLibraries.BaseImageLibraryPath = InstalledSave.Root + Path.DirectorySeparatorChar;
            engine.LoadHss(
                Path.Combine(InstalledSave.Root, "Release", "Release.hss"),
                edit: false,
                progress: null,
                profile: GameProfile.ScenarioSet);
            AssertShippedRows(loaded);
        }
        finally
        {
            RtlHost.Files = previousFiles;
            ImageLibraries.BaseImageLibraryPath = previousImages;
            engine.Dispose();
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
        IReadOnlyList<string> unitNames = CatalogNameGenerator.ForUnits(units, findRace: pack.RaceResources.FindRaceResource);
        AssertInstalledRows(CatalogMaps.Units,
            expected: unitRows.Select((row, index) => (unitNames[index], row.Slot)).ToArray());
        for (int index = 0; index < units.Length; index++)
        {
            Assert.Equal(unitNames[index], units[index].StableKey.Name);
        }

        List<(HeroResource Resource, int Slot)> heroRows = NonNullRows(pack.HeroResources.Count,
            get: index => pack.HeroResources[index]);

        HeroResource[] heroes = [.. heroRows.Select(row => row.Resource)];
        IReadOnlyList<string> heroNames = CatalogNameGenerator.ForHeroResources(heroes, findRace: pack.RaceResources.FindRaceResource);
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

        AssertMapObjectKeys(pack.MapObjectResourceList, expectedCount: 439, list: "scenario");
        AssertMapObjectKeys(pack.CombatResources, expectedCount: 581, list: "combat");
        AssertFaceKeys(pack.FaceResources, expectedCount: 89);
        AssertUnitGraphicsKeys(pack.UnitGraphicsResources, expectedCount: 182);
        AssertItemGraphicsKeys(pack.ItemGraphicsResources, expectedCount: 123);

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

        MapObjectResource scenarioObject = pack.MapObjectResourceList[0];
        CatalogKey scenarioObjectKey = scenarioObject.StableKey;
        RenameStoredName(scenarioObject, value: "Localized map object");
        Assert.Equal(scenarioObjectKey, scenarioObject.StableKey);
        Assert.Same(scenarioObject, pack.MapObjectResourceList.Find(scenarioObjectKey));
        Assert.Null(pack.CombatResources.Find(scenarioObjectKey));

        FaceResource face = pack.FaceResources[0];
        Assert.Equal(CatalogMaps.Faces.NameOf(0), face.StableKey.Name);
        Assert.Same(face, pack.FaceResources.Find(face.StableKey));

        UnitGraphicsResource unitGraphics = pack.UnitGraphicsResources[0];
        CatalogKey unitGraphicsKey = unitGraphics.StableKey;
        unitGraphics.Name = "Localized unit graphic";
        Assert.Equal(unitGraphicsKey, unitGraphics.StableKey);
        Assert.Same(unitGraphics, pack.UnitGraphicsResources.Find(unitGraphicsKey));

        ItemGraphics itemGraphics = pack.ItemGraphicsResources[0];
        Assert.Equal(CatalogMaps.ItemGraphics.NameOf(0), itemGraphics.StableKey.Name);
        Assert.Same(itemGraphics, pack.ItemGraphicsResources.Find(itemGraphics.StableKey));
    }

    [Fact]
    public void LateListChangesAssignOnlyNewRowsAndResolveAUnitReferenceOnce()
    {
        using UnitResourceList catalog = new(null) { Holder = EngineFixture.Engine };
        using UnitResource baseResource = new(null) { Holder = EngineFixture.Engine };
        baseResource.SetArrayOwner(catalog, index: 0);
        catalog.RefreshKeys();
        CatalogKey baseKey = baseResource.StableKey;
        Assert.Equal("Human.Archer", baseKey.Name);

        using UnitResource customResource = new(null) { Holder = EngineFixture.Engine };
        RenameStoredName(customResource, value: "Custom Unit");
        customResource.SetArrayOwner(catalog, index: 262);
        CatalogKey customKey = customResource.StableKey;
        Assert.Equal("CustomUnit.262", customKey.Name);
        Assert.Same(customResource, catalog.Find(customKey));
        Assert.Null(catalog.Find(new CatalogKey("other", Name: customKey.Name)));
        Assert.Equal(baseKey, baseResource.StableKey);

        UnitReference reference = new(customKey, resource: null);
        Assert.Same(reference, reference.Resolve(catalog));
        Assert.Same(customResource, reference.Resource);
        Assert.Same(reference, reference.Resolve(catalog));
        Assert.Same(customResource, reference.Resource);

        using UnitResource secondCustom = new(null) { Holder = EngineFixture.Engine };
        RenameStoredName(secondCustom, value: "Custom Unit");
        secondCustom.SetArrayOwner(catalog, index: 263);
        Assert.Equal("CustomUnit.263", secondCustom.StableKey.Name);
        Assert.Equal("CustomUnit.262", customResource.StableKey.Name);

        using UnitResource tableCollision = new(null) { Holder = EngineFixture.Engine };
        RenameStoredName(tableCollision, value: "Human");
        typeof(UnitResource).GetProperty("Nickname")!.SetValue(tableCollision, value: "Archer");
        tableCollision.SetArrayOwner(catalog, index: 264);
        Assert.Equal("Human.Archer.264", tableCollision.StableKey.Name);

        catalog.ExchangeChildren(262, second: 263);
        Assert.Equal("CustomUnit.263", customResource.StableKey.Name);
        Assert.Equal("CustomUnit.262", secondCustom.StableKey.Name);
    }

    [Fact]
    public void UnitLookupTracksAddInsertSetAndRemove()
    {
        WithUnitRows((catalog, first, second) =>
        {
            Assert.Same(first, catalog.Find(BaseKey("Human.Archer")));
            Assert.Same(second, catalog.Find(BaseKey("Human.Priest")));

            using UnitResource inserted = new(null) { Holder = EngineFixture.Engine };
            catalog.InsertChild(1, child: inserted);
            inserted.SetOwnerWithoutNotify(catalog);
            Assert.Equal("Human.Priest", inserted.StableKey.Name);
            Assert.Same(inserted, catalog.Find(BaseKey("Human.Priest")));
            Assert.Same(second, catalog.Find(BaseKey("Human.MediumCavalry")));

            _ = catalog.RemoveChild(second);
            Assert.Null(catalog.Find(BaseKey("Human.MediumCavalry")));
        });
    }

    [Fact]
    public void UnitLookupTracksMoveExchangeSortClearAndRowDisposal()
    {
        WithUnitRows((catalog, first, second) =>
        {
            catalog.MoveChild(0, target: 1);
            Assert.Equal("Human.Priest", first.StableKey.Name);
            Assert.Equal("Human.Archer", second.StableKey.Name);

            catalog.ExchangeChildren(0, second: 1);
            Assert.Same(first, catalog.Find(BaseKey("Human.Archer")));
            Assert.Same(second, catalog.Find(BaseKey("Human.Priest")));

            catalog.SortChildren<UnitResource>((left, right) => ReferenceEquals(left, first) ? 1 : ReferenceEquals(right, first) ? -1 : 0);
            Assert.Equal("Human.Priest", first.StableKey.Name);
            Assert.Equal("Human.Archer", second.StableKey.Name);
        });

        WithUnitRows((catalog, first, second) =>
        {
            second.Dispose();
            Assert.Null(catalog.Find(BaseKey("Human.Priest")));
            catalog.ClearChildren();
            Assert.Equal(0, catalog.Count);
            Assert.Null(catalog.Find(BaseKey("Human.Archer")));
        });

        WithUnitRows((catalog, first, second) =>
        {
            catalog.Clear();
            Assert.Equal(0, catalog.Count);
            Assert.Null(catalog.Find(BaseKey("Human.Archer")));
        });
    }

    [Fact]
    public void UnitReferenceReacquiresAResourceFromTheAskedList()
    {
        WithUnitRows((catalog, first, second) =>
        {
            UnitReference reference = new(BaseKey("Human.Priest"), resource: null);
            Assert.Same(second, reference.Resolve(catalog).Resource);
            WithUnitRows((otherCatalog, otherFirst, otherSecond) =>
            {
                Assert.Same(otherSecond, reference.Resolve(otherCatalog).Resource);
                otherSecond.Dispose();
                using UnitResource replacement = new(null) { Holder = EngineFixture.Engine };
                replacement.SetArrayOwner(otherCatalog, index: 1);
                Assert.Same(replacement, reference.Resolve(otherCatalog).Resource);
                Assert.Same(reference, reference.Resolve(otherCatalog));
            });
        });
    }

    [Fact]
    public void ResolveReturnsNullWhenTheAskedListLacksTheKindOrTheRowIsGone()
    {
        WithUnitRows((catalog, first, second) =>
        {
            UnitReference reference = new(BaseKey("Human.Priest"), resource: null);
            Assert.Same(second, reference.Resolve(catalog).Resource);
            using UnitResourceList empty = new(null) { Holder = EngineFixture.Engine };
            Assert.Null(reference.Resolve(empty).Resource);
            Assert.Null(reference.Resource);

            Assert.Same(second, reference.Resolve(catalog).Resource);
            _ = catalog.RemoveChild(second);
            Assert.Null(reference.Resolve(catalog).Resource);
            Assert.Null(reference.Resource);

            WithUnitRows((otherCatalog, otherFirst, otherSecond) =>
            {
                Assert.Same(otherSecond, reference.Resolve(otherCatalog).Resource);
                otherSecond.Dispose();
                Assert.Null(reference.Resolve(otherCatalog).Resource);
                Assert.Null(reference.Resource);
            });
        });
    }

    [Fact]
    public void MapObjectKeysUseTheListAndResourceIdOutsideTheTable()
    {
        using MapObjectResourceList scenario = new(null) { Holder = EngineFixture.Engine };
        using MapObjectResource published = new(null) { Holder = EngineFixture.Engine };
        published.SetArrayOwner(scenario, index: 0);
        CatalogKey publishedKey = published.StableKey;
        Assert.Equal("Surface.Hex.Desert.1", publishedKey.Name);
        Assert.Same(published, scenario.Find(publishedKey));

        using MapObjectResource custom = new(null) { Holder = EngineFixture.Engine, ResourceId = 123 };
        RenameStoredName(custom, value: "Custom Hex");
        custom.SetArrayOwner(scenario, index: 439);
        CatalogKey customKey = custom.StableKey;
        Assert.Equal("CustomHex.123", customKey.Name);
        Assert.Same(custom, scenario.Find(customKey));
        Assert.Null(scenario.Find(new CatalogKey("other", Name: customKey.Name)));

        using GamePack pack = GamePack.Create(null, holder: EngineFixture.Engine);
        using MapObjectResource combat = new(null) { Holder = EngineFixture.Engine, ResourceId = 456 };
        RenameStoredName(combat, value: "Custom Wall");
        combat.SetArrayOwner(pack.CombatResources, index: 581);
        Assert.Equal("Combat.CustomWall.456", combat.StableKey.Name);
        Assert.Same(combat, pack.CombatResources.Find(combat.StableKey));
        Assert.Null(scenario.Find(combat.StableKey));
    }

    [Fact]
    public void MapObjectNamesFollowResourceIdsWhenRowsCloseAndOpenGaps()
    {
        using MapObjectResourceList scenario = new(null) { Holder = EngineFixture.Engine };
        using MapObjectResource first = new(scenario) { Holder = EngineFixture.Engine, ResourceId = 0 };
        using MapObjectResource second = new(scenario) { Holder = EngineFixture.Engine, ResourceId = 8_423_488 };
        using MapObjectResource third = new(scenario) { Holder = EngineFixture.Engine, ResourceId = 231_135_937 };
        CatalogKey firstKey = first.StableKey;
        CatalogKey thirdKey = third.StableKey;
        Assert.Equal("Surface.Hex.Desert.1", firstKey.Name);
        Assert.Equal("Surface.Hex.Desert.3", thirdKey.Name);

        _ = scenario.RemoveChild(second);
        Assert.Equal(firstKey, first.StableKey);
        Assert.Equal(thirdKey, third.StableKey);
        Assert.Same(third, scenario.Find(thirdKey));

        using MapObjectResource inserted = new(null) { Holder = EngineFixture.Engine, ResourceId = 999 };
        RenameStoredName(inserted, value: "Inserted Hex");
        scenario.InsertChild(1, child: inserted);
        inserted.SetOwnerWithoutNotify(scenario);
        Assert.Equal("InsertedHex.999", inserted.StableKey.Name);
        Assert.Equal(firstKey, first.StableKey);
        Assert.Equal(thirdKey, third.StableKey);
    }

    [Fact]
    public void MapObjectFindResolvesCommittedAndOutsideNames()
    {
        using MapObjectResourceList scenario = new(null) { Holder = EngineFixture.Engine };
        using MapObjectResource published = new(scenario) { Holder = EngineFixture.Engine, ResourceId = 0 };
        CatalogKey publishedKey = published.StableKey;
        Assert.Same(published, scenario.Find(publishedKey));

        using MapObjectResource custom = new(scenario) { Holder = EngineFixture.Engine, ResourceId = 123 };
        RenameStoredName(custom, value: "Custom Hex");
        CatalogKey customKey = custom.StableKey;
        Assert.Same(custom, scenario.Find(customKey));
    }

    [Fact]
    public void MapObjectTableRejectsRepeatedResourceIdsWithinOneList()
    {
        const string header = "list,name,resourceId\n";
        _ = Assert.Throws<InvalidDataException>(() => new MappingTable("duplicate-resource.csv",
            contents: header + "scenario,One,1\nscenario,Two,1\n"));
        MappingTable shared = new("shared-resource.csv",
            contents: header + "scenario,One,1\ncombat,Combat.One,1\n");
        Assert.Equal(2, shared.Rows.Count);
    }

    [Fact]
    public void ItemGraphicKeysUseFixedSlotsAndResolveCommittedAndOutsideNames()
    {
        using ItemGFXList catalog = new(null) { Holder = EngineFixture.Engine };
        using ItemGraphics first = new(catalog) { Holder = EngineFixture.Engine };
        using ItemGraphics second = new(catalog) { Holder = EngineFixture.Engine };
        using ItemGraphics third = new(catalog) { Holder = EngineFixture.Engine };
        Assert.Equal("EnchantedSword", first.StableKey.Name);
        CatalogKey thirdKey = third.StableKey;
        Assert.Equal("RedSword", thirdKey.Name);
        Assert.Same(first, catalog.Find(first.StableKey));

        _ = catalog.RemoveChild(second);
        Assert.Equal(thirdKey, third.StableKey);
        Assert.Same(third, catalog.Find(thirdKey));

        using ItemGraphics custom = new(null) { Holder = EngineFixture.Engine, ItemType = ItemType.Scroll };
        custom.SetArrayOwner(catalog, index: 320);
        Assert.Equal("Scroll.320", custom.StableKey.Name);
        Assert.Same(custom, catalog.Find(custom.StableKey));
        Assert.Null(catalog.Find(new CatalogKey("other", Name: custom.StableKey.Name)));
    }

    [Fact]
    public void UnitGraphicKeysUseFixedSlotsAndResolveCommittedAndOutsideNames()
    {
        using UnitGFXResourceList catalog = new(null) { Holder = EngineFixture.Engine };
        using UnitGraphicsResource first = new(catalog) { Holder = EngineFixture.Engine };
        using UnitGraphicsResource second = new(catalog) { Holder = EngineFixture.Engine };
        using UnitGraphicsResource third = new(catalog) { Holder = EngineFixture.Engine };
        Assert.Equal("HumanArcher", first.StableKey.Name);
        CatalogKey thirdKey = third.StableKey;
        Assert.Equal("HumanRider", thirdKey.Name);
        Assert.Same(first, catalog.Find(first.StableKey));

        _ = catalog.RemoveChild(second);
        Assert.Equal(thirdKey, third.StableKey);
        Assert.Same(third, catalog.Find(thirdKey));

        using UnitGraphicsResource custom = new(null) { Holder = EngineFixture.Engine, Name = "Custom Figure" };
        custom.SetArrayOwner(catalog, index: 262);
        Assert.Equal("CustomFigure.262", custom.StableKey.Name);
        Assert.Same(custom, catalog.Find(custom.StableKey));
        Assert.Null(catalog.Find(new CatalogKey("other", Name: custom.StableKey.Name)));
    }

    [Fact]
    public void FaceKeysUseFixedSlotsAndResolveCommittedAndOutsideNames()
    {
        using FaceResourceList catalog = new(null) { Holder = EngineFixture.Engine };
        using FaceResource first = new(catalog) { Holder = EngineFixture.Engine };
        using FaceResource second = new(catalog) { Holder = EngineFixture.Engine };
        using FaceResource third = new(catalog) { Holder = EngineFixture.Engine };
        Assert.Equal("HumanLeader", first.StableKey.Name);
        CatalogKey thirdKey = third.StableKey;
        Assert.Equal("CrownedHumanLeader", thirdKey.Name);
        Assert.Same(first, catalog.Find(first.StableKey));

        _ = catalog.RemoveChild(second);
        Assert.Equal(thirdKey, third.StableKey);
        Assert.Same(third, catalog.Find(thirdKey));

        using FaceResource custom = new(null) { Holder = EngineFixture.Engine };
        custom.SetArrayOwner(catalog, index: 89);
        Assert.Equal("Face.89", custom.StableKey.Name);
        Assert.Same(custom, catalog.Find(custom.StableKey));
        Assert.Null(catalog.Find(new CatalogKey("other", Name: custom.StableKey.Name)));
    }

    [Fact]
    public void AssetTableRejectsRepeatedOriginalIndices()
    {
        _ = Assert.Throws<InvalidDataException>(() => new MappingTable("duplicate-asset.csv",
            contents: "original_index,name\n0,One\n0,Two\n"));
    }

    [Fact]
    public void DerivedHeroResourceNamesUseTheirSlotsOnCollisions()
    {
        using HeroResourceList catalog = new(null) { Holder = EngineFixture.Engine };
        using HeroResource first = new(catalog) { Holder = EngineFixture.Engine, Name = "Custom hero" };
        first.SetArrayOwner(catalog, index: 48);
        using HeroResource second = new(catalog) { Holder = EngineFixture.Engine, Name = "Custom hero" };
        second.SetArrayOwner(catalog, index: 49);
        Assert.Equal("CustomHero.48", first.StableKey.Name);
        Assert.Equal("CustomHero.49", second.StableKey.Name);

        Assert.Equal("Human.Hero.50", CatalogName.ForRow(CatalogMaps.Heroes, position: 50, derivedName: "Human.Hero"));
    }

    [Fact]
    public void DetachedResourceKeysFailWithAClearError()
    {
        using UnitResource unit = new(null) { Holder = EngineFixture.Engine };
        using RaceResource race = new(null) { Holder = EngineFixture.Engine };
        using HeroResource hero = new(null) { Holder = EngineFixture.Engine };
        using TextControlItem text = new(null) { Holder = EngineFixture.Engine };
        using MapObjectResource mapObject = new(null) { Holder = EngineFixture.Engine };
        using FaceResource face = new(null) { Holder = EngineFixture.Engine };
        using UnitGraphicsResource unitGraphics = new(null) { Holder = EngineFixture.Engine };
        using ItemGraphics itemGraphics = new(null) { Holder = EngineFixture.Engine };
        Assert.Contains("place", Assert.Throws<InvalidOperationException>(() => unit.StableKey).Message);
        Assert.Contains("place", Assert.Throws<InvalidOperationException>(() => race.StableKey).Message);
        Assert.Contains("place", Assert.Throws<InvalidOperationException>(() => hero.StableKey).Message);
        Assert.Contains("place", Assert.Throws<InvalidOperationException>(() => text.StableKey).Message);
        Assert.Contains("place", Assert.Throws<InvalidOperationException>(() => mapObject.StableKey).Message);
        Assert.Contains("place", Assert.Throws<InvalidOperationException>(() => face.StableKey).Message);
        Assert.Contains("place", Assert.Throws<InvalidOperationException>(() => unitGraphics.StableKey).Message);
        Assert.Contains("place", Assert.Throws<InvalidOperationException>(() => itemGraphics.StableKey).Message);
    }

    private static CatalogKey BaseKey(string name) => new(CatalogKey.BaseModId, Name: name);

    private static void WithUnitRows(Action<UnitResourceList, UnitResource, UnitResource> check)
    {
        UnitResourceList catalog = new(null) { Holder = EngineFixture.Engine };
        UnitResource first = new(catalog) { Holder = EngineFixture.Engine };
        UnitResource second = new(catalog) { Holder = EngineFixture.Engine };
        try
        {
            catalog.RefreshKeys();
            check(catalog, first, second);
        }
        finally
        {
            catalog.Dispose();
            first.Dispose();
            second.Dispose();
        }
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

    private static void AssertMapObjectKeys(MapObjectResourceList resources, int expectedCount, string list)
    {
        Assert.Equal(expectedCount, resources.Count);
        for (int slot = 0; slot < expectedCount; slot++)
        {
            MapObjectResource resource = resources[slot];
            string committedName = CatalogMaps.MapObjects.NameOf(resource.ResourceId, library: list)!;
            CatalogKey key = new(CatalogKey.BaseModId, Name: committedName);
            Assert.Equal(key, resource.StableKey);
            Assert.Same(resource, resources.Find(key));
            Assert.Equal(committedName, CatalogMaps.MapObjects.NameOf(resource.ResourceId, library: list));
        }
    }

    private static void AssertItemGraphicsKeys(ItemGFXList resources, int expectedCount)
    {
        Assert.Equal(expectedCount, CatalogMaps.ItemGraphics.Rows.Count);
        int actualCount = 0;
        for (int slot = 0; slot < resources.Count; slot++)
        {
            if (resources[slot] is not { } resource)
            {
                continue;
            }

            actualCount++;
            string committedName = CatalogMaps.ItemGraphics.NameOf(slot)!;
            CatalogKey key = new(CatalogKey.BaseModId, Name: committedName);
            Assert.Equal(key, resource.StableKey);
            Assert.Same(resource, resources.Find(key));
        }

        Assert.Equal(expectedCount, actualCount);
    }

    private static void AssertUnitGraphicsKeys(UnitGFXResourceList resources, int expectedCount)
    {
        Assert.Equal(expectedCount, CatalogMaps.UnitGraphics.Rows.Count);
        int actualCount = 0;
        for (int slot = 0; slot < resources.Count; slot++)
        {
            if (resources[slot] is not { } resource)
            {
                continue;
            }

            actualCount++;
            string committedName = CatalogMaps.UnitGraphics.NameOf(slot)!;
            CatalogKey key = new(CatalogKey.BaseModId, Name: committedName);
            Assert.Equal(key, resource.StableKey);
            Assert.Same(resource, resources.Find(key));
        }

        Assert.Equal(expectedCount, actualCount);
    }

    private static void AssertFaceKeys(FaceResourceList resources, int expectedCount)
    {
        Assert.Equal(expectedCount, CatalogMaps.Faces.Rows.Count);
        int actualCount = 0;
        for (int slot = 0; slot < resources.Count; slot++)
        {
            if (resources[slot] is not { } resource)
            {
                continue;
            }

            actualCount++;
            string committedName = CatalogMaps.Faces.NameOf(slot)!;
            CatalogKey key = new(CatalogKey.BaseModId, Name: committedName);
            Assert.Equal(key, resource.StableKey);
            Assert.Same(resource, resources.Find(key));
        }

        Assert.Equal(expectedCount, actualCount);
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
