using System.Reflection;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 733. A refusal that has no text opens no window, and each refusal that the player can learn from has its text
/// (deviations.md section 342). A text shows on the line of the task bar, which the player reads. Every case runs with the
/// text and again with the switch that reproduces the original, where the empty line of the original stays.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class RefusalText733Tests
{
    // One case of a refusal that the player reaches through a window. The first text is what the port shows. The case
    // runs the click of the window and the host reads the line that the task bar shows.
    private sealed record WindowCase(string Name, string Text, Action<Host> Click);

    private static readonly WindowCase[] s_windowCases =
    [
        new("ArenaUnitThatLeft", Text: GameText.CannotTrainUnitText, Click: ArenaSelectsAUnitThatLeft),
        new("TowerWithoutASpell", Text: GameText.TowerHasNoSpellText, Click: TowerBuysNothing),
        new("OfferAnsweredAlreadyAccept", Text: GameText.OfferAnsweredAlreadyText, Click: AcceptsAnAnsweredOffer),
        new("OfferAnsweredAlreadyReject", Text: GameText.OfferAnsweredAlreadyText, Click: RejectsAnAnsweredOffer),
        new("NoticeSentAlready", Text: GameText.MessageSentAlreadyText, Click: SendsANoticeTwice),
        new("TradeAtAShipyard", Text: GameText.PlaceProducesNoMerchandiseText, Click: TradesAtAShipyard),
        new("WarpPartyWithoutAPlaceFromTheBook", Text: GameText.NoPlaceToWarpText, Click: CastsWarpPartyFromTheBook),
        new("RetryOfAMigrationToTheRaceOfTheCity", Text: GameText.CityHasRaceAlreadyText, Click: host => RetriesTheQueueHead(host, order: new Migrate(0))),
        new("RetryOfAMigrationToARaceNoCityHas", Text: GameText.NoCityHasRaceText, Click: host => RetriesTheQueueHead(host, order: new Migrate(1))),
        new("RetryOfAFortifyOfAFinishedWall", Text: City.MaxFortifyLevelReachedText, Click: host => RetriesTheQueueHead(host, order: new Fortify(), wall: WallType.Stone)),
    ];

    // One case of a refusal that the player reads on the label under the order that waits at the head of a queue.
    private sealed record LabelCase(string Name, string Text, Func<Host, string> Read);

    private static readonly LabelCase[] s_labelCases =
    [
        new("MigrationToTheRaceOfTheCity", Text: GameText.CityHasRaceAlreadyText, Read: host => QueueHeadLabel(host, order: new Migrate(0))),
        new("MigrationToARaceNoCityHas", Text: GameText.NoCityHasRaceText, Read: host => QueueHeadLabel(host, order: new Migrate(1))),
        new("FortifyOfAFinishedWall", Text: City.MaxFortifyLevelReachedText, Read: host => QueueHeadLabel(host, order: new Fortify(), wall: WallType.Stone)),
    ];

    public static TheoryData<string> LabelCaseNames()
    {
        TheoryData<string> names = [];
        foreach (LabelCase labelCase in s_labelCases)
        {
            names.Add(labelCase.Name);
        }

        return names;
    }

    [Theory]
    [MemberData(nameof(LabelCaseNames))]
    public void TheLabelUnderTheWaitingOrderShowsTheTextOfTheRefusal(string name)
    {
        LabelCase labelCase = s_labelCases.Single(candidate => candidate.Name == name);
        using EmulatedOriginalBugs emulation = new(isOn: false);
        using Host host = new();

        Assert.Equal(labelCase.Text, labelCase.Read(host));
    }

    [Theory]
    [MemberData(nameof(LabelCaseNames))]
    public void TheEmulatedLabelUnderTheWaitingOrderStaysEmpty(string name)
    {
        LabelCase labelCase = s_labelCases.Single(candidate => candidate.Name == name);
        using EmulatedOriginalBugs emulation = new(isOn: true);
        using Host host = new();

        Assert.Equal("", labelCase.Read(host));
    }

    public static TheoryData<string> WindowCaseNames()
    {
        TheoryData<string> names = [];
        foreach (WindowCase windowCase in s_windowCases)
        {
            names.Add(windowCase.Name);
        }

        return names;
    }

    [Theory]
    [MemberData(nameof(WindowCaseNames))]
    public void TheWindowShowsTheTextOfTheRefusal(string name)
    {
        WindowCase windowCase = s_windowCases.Single(candidate => candidate.Name == name);
        using EmulatedOriginalBugs emulation = new(isOn: false);
        using Host host = new();

        windowCase.Click(host);

        Assert.Equal([windowCase.Text], host.Lines);
        Assert.Equal(windowCase.Text, host.Bar.WorldMessageEdit.Text);
    }

    [Theory]
    [MemberData(nameof(WindowCaseNames))]
    public void TheEmulatedWindowShowsTheEmptyLineOfTheOriginal(string name)
    {
        WindowCase windowCase = s_windowCases.Single(candidate => candidate.Name == name);
        using EmulatedOriginalBugs emulation = new(isOn: true);
        using Host host = new();

        windowCase.Click(host);

        Assert.Equal([""], host.Lines);
        Assert.Equal("", host.Bar.WorldMessageEdit.Text);
    }

    // A refusal that is silent for the player: the order of a player who is busy, which the screen shows as it is.
    [Fact]
    public void AnOrderWhileThePlayerIsBusyOpensNoWindow()
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        using Host host = new();
        DiplomaticAction action = host.Action(DiplomaticActionReaction.None);
        RelationWindow window = host.Add(new RelationWindow(host.Ui));
        window.SetAction(action);
        Assert.True(host.Map.Players[PlayerId.Player1].IsBusy);

        window.MAcceptBtnClick();
        window.MRejectBtnClick();

        Assert.Empty(host.Lines);
        Assert.Equal("", host.Bar.WorldMessageEdit.Text);
    }

    [Fact]
    public void AnEmulatedOrderWhileThePlayerIsBusyShowsTheEmptyLine()
    {
        using EmulatedOriginalBugs emulation = new(isOn: true);
        using Host host = new();
        DiplomaticAction action = host.Action(DiplomaticActionReaction.None);
        RelationWindow window = host.Add(new RelationWindow(host.Ui));
        window.SetAction(action);

        window.MAcceptBtnClick();

        Assert.Equal([""], host.Lines);
    }

    [Fact]
    public void ARefusalWithATextShowsItEverywhereTheMapAsksForIt()
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        using Host host = new();
        Verdict silent = new Verdict.Refused();
        Verdict emptyReason = new Verdict.Refused("");
        Verdict worded = new Verdict.Refused("Not enough gold.");

        Assert.False(host.Map.WarnUnlessAllowed(silent));
        Assert.False(host.Map.WarnUnlessAllowed(emptyReason));
        host.Map.ShowRefusalMessage(silent);
        host.Map.ShowRefusalWarning(emptyReason);
        Assert.Empty(host.Lines);

        Assert.False(host.Map.WarnUnlessAllowed(worded));
        host.Map.ShowRefusalMessage(worded);
        Assert.True(host.Map.WarnUnlessAllowed(Verdict.Allow));
        Assert.True(host.Map.WarnUnlessAllowed(new Verdict.AllowedWithNote("(waiting)")));
        Assert.Equal(["Not enough gold.", "Not enough gold."], host.Lines);
    }

    [Fact]
    public void TheEmulatedMapShowsTheEmptyLineForASilentRefusal()
    {
        using EmulatedOriginalBugs emulation = new(isOn: true);
        using Host host = new();

        Assert.False(host.Map.WarnUnlessAllowed(new Verdict.Refused()));
        host.Map.ShowRefusalMessage(new Verdict.Refused(""));
        Assert.True(host.Map.WarnUnlessAllowed(Verdict.Allow));

        Assert.Equal(["", ""], host.Lines);
    }

    private static void ArenaSelectsAUnitThatLeft(Host host)
    {
        // The unit is listed and checked and no longer in the game, as after a kill while the window is open.
        Hero hero = host.UnlistedHero(unitId: 7);
        ArenaDialog dialog = host.Add(new ArenaDialog(host.Ui));
        Arena arena = new(null) { Holder = EngineFixture.Engine };
        EnterArenaEventLog log = new(null, holder: EngineFixture.Engine) { Arena = arena };
        List<Troop> listed = [hero];
        log.UnitIds.Add(hero.UnitId);
        log.TrainableUnits = TroopSelection.Of(listed, selected: listed);
        log.SelectedUnits = TroopSelection.Of(listed, selected: listed);
        SetPrivate(dialog, name: "Event", value: log);

        dialog.SelectBtnClick();
    }

    private static void TowerBuysNothing(Host host)
    {
        WizardsTowerDialog dialog = host.Add(new WizardsTowerDialog(host.Ui));
        WizardsTower tower = new(null) { Holder = EngineFixture.Engine };
        SetPrivate(dialog, name: "Event", value: new EnterWizardsTowerEventLog(null, holder: EngineFixture.Engine) { Tower = tower });

        dialog.BuyBtnClick();
    }

    private static void AcceptsAnAnsweredOffer(Host host)
    {
        RelationWindow window = host.Add(new RelationWindow(host.Ui));
        window.SetAction(host.Action(DiplomaticActionReaction.Accept));

        window.MAcceptBtnClick();
    }

    private static void RejectsAnAnsweredOffer(Host host)
    {
        RelationWindow window = host.Add(new RelationWindow(host.Ui));
        window.SetAction(host.Action(DiplomaticActionReaction.Reject));

        window.MRejectBtnClick();
    }

    // A notice goes out when its row is chosen. The same row chosen again after the token ran finds it sent.
    private static void SendsANoticeTwice(Host host)
    {
        RelationWindow window = host.Add(new RelationWindow(host.Ui));
        DiplomaticAction action = host.Action(DiplomaticActionReaction.None, proposal: new DeclareWar());
        typeof(DiplomaticAction).GetField("_sent", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(action, value: true);
        _ = window.ActionsList.Items.AddObject("Declare war", item: action);
        window.ActionsList.Selected = 0;

        window.ASelectClick();
    }

    // A hero prepares a spell of the map and a battle starts. The book of the battle offers that spell, and the spell has no place
    // in a battle: a global spell at the first check of the hero, a unit spell of the map only (Concealment, Cosmagic Surgery) at
    // the second check of the spell. The line of the battle map says so for both.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void TheBookOfABattleShowsWhyAPreparedSpellOfTheMapStays(bool emulatesOriginalBugs, bool unitSpell)
    {
        using EmulatedOriginalBugs emulation = new(emulatesOriginalBugs);
        using Host host = new();
        using RegisteredSpell registered = unitSpell
            ? new RegisteredSpell(SpellId.Concealment, create: () => new Concealment(null, holder: EngineFixture.Engine))
            : new RegisteredSpell(SpellId.BirdsView, create: () => new BirdsView(null, holder: EngineFixture.Engine));
        Hero hero = host.UnlistedHero(unitId: 7);
        typeof(Hero).GetField("_castingSpellId", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(hero, value: registered.Spell.SpellId);
        using CombatMap combat = new(owner: host.Map);
        using IDisposable slot = EngineFixture.UseCombatMap(combat);
        List<string> combatLines = [];
        combat.ShowingMessage += (_, e) => combatLines.Add(e.Info.Text);
        SpellBook book = host.Add(new SpellBook(host.Ui));
        SetPrivate(book, name: "Hero", value: hero);
        book.Mode = SpellBook.BookMode.CombatCasting;

        book.SelectSpell(registered.Spell);

        Assert.Equal([emulatesOriginalBugs ? "" : GameText.CannotCastSpellInCombatText], combatLines);
    }

    // A hero prepares Warp Party and the party stands where no hex takes it. The spell says so, the army stays selected, no mana
    // is taken and no order goes out. The mode that reproduces the original unselects the army and says nothing.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WarpPartyWithoutAPlaceSaysSoAndChangesNothing(bool emulatesOriginalBugs)
    {
        using EmulatedOriginalBugs emulation = new(emulatesOriginalBugs);
        using Host host = new();
        using RegisteredSpell registered = new(SpellId.WarpParty, create: () => new WarpParty(null, holder: EngineFixture.Engine));
        (Hero hero, ArmyHexSprite sprite) = host.HeroOnABlankMap();
        typeof(Hero).GetField("_castingSpellId", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(hero, value: registered.Spell.SpellId);
        host.Map.SelectedArmy.Select(sprite);
        int manaBefore = host.Map.Players[PlayerId.Player1].MagicControl.Mana;
        int ordersBefore = host.Map.TokenManager.GetTokenControl(PlayerId.Player1).Count;

        Verdict verdict = registered.Spell.ActivateWithVerdict(hero);

        Assert.False(verdict.IsAllowed);
        Assert.Equal(emulatesOriginalBugs ? null : GameText.NoPlaceToWarpText, verdict.Text);
        Assert.Equal(!emulatesOriginalBugs, actual: host.Map.Selection.LocationHexSprite.Contains(sprite));
        Assert.Equal(manaBefore, host.Map.Players[PlayerId.Player1].MagicControl.Mana);
        Assert.Equal(ordersBefore, host.Map.TokenManager.GetTokenControl(PlayerId.Player1).Count);
    }

    // Spells of the game that the test registers for its run only.
    private sealed class RegisteredSpell : IDisposable
    {
        private readonly Spell? _added;

        internal RegisteredSpell(SpellId id, Func<Spell> create)
        {
            SpellControl spells = EngineFixture.Engine.GamePack.SpellControl;
            if (spells[id] is null)
            {
                _added = create();
                spells.RegisterSpell(_added);
            }

            Spell = spells[id];
        }

        internal Spell Spell { get; }

        public void Dispose()
        {
            if (_added is not null)
            {
                EngineFixture.Engine.GamePack.SpellControl.UnregisterSpell(_added);
            }
        }
    }

    // A message can be empty for a reason other than a refusal without a text: a table entry that is empty or missing. The
    // texts of the game table are never empty, and a text of the port has no entry in a dictionary, so it comes back as it is.
    [Fact]
    public void NoTextOfTheGameTableIsEmptyAndATextOfThePortComesBackWithoutAnEntry()
    {
        List<string> empty = [];
        foreach (PropertyInfo property in typeof(GameText).GetProperties(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
        {
            if (property.PropertyType == typeof(string) && string.IsNullOrWhiteSpace((string?)property.GetValue(null)))
            {
                empty.Add(property.Name);
            }
        }

        Assert.Empty(empty);
        string[] portTexts =
        [
            GameText.CannotTrainUnitText, GameText.TowerHasNoSpellText, GameText.TransporterHasUnitsText, GameText.MessageSentAlreadyText,
            GameText.OfferAnsweredAlreadyText, GameText.CityHasRaceAlreadyText, GameText.NoCityHasRaceText,
            GameText.PlaceProducesNoMerchandiseText, GameText.NoPlaceToWarpText,
        ];
        using (new EmulatedOriginalBugs(isOn: false))
        {
            foreach (string text in portTexts)
            {
                Assert.Equal(text, AbilityRules.TranslatePortText(EngineFixture.Engine, text));
                Assert.EndsWith(".", text, comparisonType: StringComparison.Ordinal);
                Assert.DoesNotContain("!", text, comparisonType: StringComparison.Ordinal);
            }
        }

        using (new EmulatedOriginalBugs(isOn: true))
        {
            foreach (string text in portTexts)
            {
                Assert.Null(AbilityRules.TranslatePortText(EngineFixture.Engine, text));
            }
        }
    }

    private static string QueueHeadLabel(Host host, ProductionOrder order, WallType wall = WallType.None)
    {
        City city = host.NewCity(race: 0, wall: wall);
        _ = new ProductionItem(city.Production.Queue) { Order = order };
        CityScreen screen = host.CityScreenOf(city);

        screen.UpdateInfo();

        return screen.ActiveActionTurnsLabel.Text;
    }

    // The player opens the queue, chooses the first order that waits, and clicks Execute.
    private static void RetriesTheQueueHead(Host host, ProductionOrder order, WallType wall = WallType.None)
    {
        host.MakeIdle();
        City city = host.NewCity(race: 0, wall: wall);
        _ = new ProductionItem(city.Production.Queue) { Order = order };
        city.Production.Status = ProductionControlStatus.Waiting;
        CityScreen screen = host.CityScreenOf(city);
        Type page = typeof(CityScreen).GetNestedType("CityPage", bindingAttr: BindingFlags.NonPublic)!;
        typeof(CityScreen).GetField("_mode", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(screen, value: Enum.ToObject(page, value: 2));
        typeof(CityScreen).GetField("_queueIndex", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(screen, value: 0);

        screen.CityBtn2Click();
    }

    // The shipyard has no base income, and its production screen offers Produce Merchandise like every place.
    private static void TradesAtAShipyard(Host host)
    {
        Shipyard place = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        ProductionScreen screen = host.ProductionScreenOf(place);
        screen.SelectProduction(4);

        screen.MainBtn1Click();
    }

    // The readied Warp Party is cast from the casting panel of the world book, where no hex takes the party.
    private static void CastsWarpPartyFromTheBook(Host host)
    {
        // The spell stays registered while the case runs. The theories run one at a time (collection Engine).
        RegisteredSpell registered = new(SpellId.WarpParty, create: () => new WarpParty(null, holder: EngineFixture.Engine));
        try
        {
            (Hero hero, _) = host.HeroOnABlankMap();
            typeof(Hero).GetField("_castingSpellId", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(hero, value: registered.Spell.SpellId);
            SpellBook book = host.Add(new SpellBook(host.Ui));
            SetPrivate(book, name: "Hero", value: hero);
            book.Mode = SpellBook.BookMode.WorldCasting;

            book.CastingBtnClick();
        }
        finally
        {
            registered.Dispose();
        }
    }

    private static void SetPrivate(object target, string name, object value)
    {
        PropertyInfo property = target.GetType().GetProperty(name, bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            ?? throw new InvalidOperationException($"{target.GetType().Name} has no property {name}.");
        property.SetValue(target, value);
    }

    /// <summary>
    /// A bare strategic map with a seated human player, the windows that a click needs, and the task bar line that the
    /// player reads. Every line the map shows is kept in <see cref="Lines"/>.
    /// </summary>
    private sealed class Host : IDisposable
    {
        private readonly UnitMapScope _scope = new();
        private readonly MapEvents _events;
        private readonly List<(int Index, RaceResource Resource)> _addedRaces = [];
        private MapField? _armyField;

        internal Host()
        {
            _ = new Player(Map.Players) { PlayerIndex = PlayerId.Independent };
            _ = new Player(Map.Players) { PlayerIndex = PlayerId.Player1, PlayerType = PlayerType.Human };
            _ = new Player(Map.Players) { PlayerIndex = PlayerId.Player2, PlayerType = PlayerType.Cpu1 };
            for (int i = 0; i < 3; i++)
            {
                Race race = new(Map.Races) { Enabled = true };
                race.SetPlayerRelationValue(PlayerId.Player1, relationValue: 50);
                if (EngineFixture.Engine.GamePack.RaceResources.FindRaceResource(i) is null)
                {
                    RaceResource raceResource = new(null) { Holder = EngineFixture.Engine };
                    EngineFixture.Engine.GamePack.RaceResources.SetChild(i, child: raceResource);
                    _addedRaces.Add((i, raceResource));
                }
            }
            Map.SeatedPlayer = PlayerId.Player1;
            Ui = new UIContext(EngineFixture.Engine);
            Owner = new Component();
            General general = Ui.Add(new General(Ui));
            general.Manager = new WindowManager(Owner);
            Bar = Ui.Add(new TaskBar(Ui));
            DialogControls.Fill(Bar, Owner);
            _events = Ui.Add(new MapEvents(Ui));
            Map.ShowingMessage += OnShowing;
        }

        internal StrategicMap Map => _scope.Map;

        internal UIContext Ui { get; }

        internal Component Owner { get; }

        internal TaskBar Bar { get; }

        internal List<string> Lines { get; } = [];

        internal T Add<T>(T module) where T : UIModule
        {
            _ = Ui.Add(module);
            DialogControls.Fill(module, Owner);
            return module;
        }

        internal Hero UnlistedHero(int unitId)
            => new(null)
            {
                Holder = EngineFixture.Engine,
                UnitId = unitId,
                Player = PlayerId.Player1,
                HeroName = "hero",
                HeroResource = new HeroResource(null) { Holder = EngineFixture.Engine },
            };

        internal DiplomaticAction Action(DiplomaticActionReaction reaction, DiplomaticProposal? proposal = null)
            => new(null)
            {
                Holder = EngineFixture.Engine,
                Source = PlayerId.Player2,
                Target = PlayerId.Player1,
                Day = 1,
                Proposal = proposal ?? new SendMessage { Message = ["The border is quiet."] },
                Reaction = reaction,
            };

        public void Dispose()
        {
            Map.ShowingMessage -= OnShowing;
            Owner.Dispose();
            // An army needs the map of the test as the map of the engine while it goes, and the scope gives that back first.
            if (_armyField is not null)
            {
                Map.Selection.UnselectLocation();
                _armyField.DestroyHexSprite();
            }

            _scope.Dispose();
            for (int i = _addedRaces.Count - 1; i >= 0; i--)
            {
                (int index, RaceResource raceResource) = _addedRaces[i];
                EngineFixture.Engine.GamePack.RaceResources.SetChild(index, child: null);
                raceResource.Dispose();
            }
        }

        // The player of the seat is the current player and no order runs, so a click is not refused as busy.
        internal void MakeIdle()
        {
            Map.TurnOrder.Clear();
            Map.TurnOrder.Add(PlayerId.Independent);
            Map.TurnOrder.Add(PlayerId.Player1);
            Map.TurnOrder.Add(PlayerId.Player2);
            PlayerCommunicationControl communication = new(EngineFixture.Engine);
            _ = communication.Setup(Map.Players.Count);
            _ = Map.PlayerCommunicator.ActivatePlayerCommunicationControl(communication);
            Map.TokenManager.Initialize(Map.PlayerCommunicator);
            Map.SetupPlayerControl(PlayMode.Turn, connection: PlayerConnectionType.Local);
            Map.Players.Update();
            Map.CurrentPlayer = PlayerId.Player1;
            Map.TokenManager.TokenExecutor.ActivateTokenControl(1);
        }

        internal City NewCity(int race, WallType wall)
        {
            if (Map.MapContainer is null)
            {
                AddGrid();
            }

            Resource resource = new(null) { Holder = EngineFixture.Engine };
            resource.TerrainList.SetTerrain(0, terrain: TerrainType.Grass);
            resource.TerrainList.SetTerrain(1, terrain: TerrainType.Grass);
            IEngineAttachment.WalkAttachToEngine(resource, engine: EngineFixture.Engine);
            City city = new(null, holder: EngineFixture.Engine) { WallType = (int)wall };
            city.SetResource(resource);
            MapField field = Map.MapContainer!.GetField(1, 1, level: 0);
            city.SetOwnerWithoutNotify(field);
            _ = field.AddHexSprite(city, hexNumber: 0);
            field.UpdateMapField();
            typeof(City).GetField("<Race>k__BackingField", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(city, value: race);
            city.SetPlayer(PlayerId.Player1);
            _ = Map.Players[PlayerId.Player1].Structures.AddChild(city);
            return city;
        }

        private void AddGrid(int size = 4, bool isGrass = true)
        {
            MapContainer container = new(Map) { Holder = EngineFixture.Engine, Map = Map };
            Map.MapContainer = container;
            EngineFixture.Engine.ActivateEngineObject(container);
            MapLevel level = new(container) { Holder = EngineFixture.Engine, HexLevel = 0 };
            level.CreateMapFieldList(size, size);
            container.Width = size;
            container.Height = size;
            container.LevelCount = 1;
            EngineFixture.Engine.ActivateEngineObject(level);
            for (int x = 0; x < size && isGrass; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    container.GetField(x, y, level: 0).SetTerrain(TerrainType.Grass);
                }
            }
        }

        // A hero in an army on a map whose hexes have no terrain, so that no hex takes a warped party.
        internal (Hero Hero, ArmyHexSprite Sprite) HeroOnABlankMap()
        {
            MakeIdle();
            AddGrid(size: 30, isGrass: false);
            MapField field = Map.MapContainer.GetField(15, 15, level: 0);
            _armyField = field;
            ArmyHexSprite sprite = new(null) { Holder = EngineFixture.Engine };
            sprite.SetOwnerWithoutNotify(field);
            _ = field.AddHexSprite(sprite, hexNumber: 0);
            sprite.Army.SetPlayer(PlayerId.Player1);
            Hero hero = UnlistedHero(unitId: 7);
            Assert.True(sprite.Army.AddUnit(hero));
            // The spell finds the sprite of its caster by the place of the army, which an army knows once it is activated. The
            // full activation reads abilities that the fixture does not register.
            sprite.Army.Location = new MapCoordinate(15, 15, 0);
            sprite.Army.Status |= ArmyStatuses.Activated;
            return (hero, sprite);
        }

        internal ProductionScreen ProductionScreenOf(ProductionPlace place)
        {
            ProductionScreen screen = Add(new ProductionScreen(Ui));
            typeof(ProductionScreen).GetProperty("Place", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(screen, value: place);
            screen.Window.Visible = true;
            return screen;
        }

        internal CityScreen CityScreenOf(City city)
        {
            CityScreen screen = Add(new CityScreen(Ui));
            typeof(CityScreen).GetProperty("City", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(screen, value: city);
            screen.Window.Visible = true;
            return screen;
        }

        private void OnShowing(object? sender, ShowMessageEventArgs e)
        {
            Lines.Add(e.Info.Text);
            ShowMessageInfo info = e.Info;
            _events.TheMapShowMessage(in info);
        }
    }
}
