// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Events;
using Aow.Game.Magic;
using Aow.Game.Magic.Spells;
using Aow.Game.Net;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Rtl;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Session;

// (next ID, cheat, player, updates, external mana/power, external source, mana, spheres,
// research percentage, spells, research spell, points, enchantments, power sources, enchantment
// sets, changed events)
public sealed class PlayerMagicControl : EngineObject, ITurnCycle
{
    internal const int DefaultResearchPercentage = 50;
    internal const int UnavailableResearchTurns = 999;
    private const int SpellLevelCount = 4;
    private const double Cpu2ManaConversionFactor = 1.25;
    private const double Cpu3ManaConversionFactor = 1.5;
    private const double Cpu4ManaConversionFactor = 1.75;
    private const int Cpu5ManaConversionFactor = 2;

    // Spells.PAS:1908
    // next enchantment ID, cheat, player, update count, external mana, external power, external
    // source, mana, spheres, research percentage, spells, research spell, points, enchantments,
    // power sources, active/enemy enchantments, change events
    public PlayerMagicControl(CustomNode? owner) : base(owner)
    {
        Spells = [];
        Enchantments = new EnchantmentList(null) { Holder = CreationHolder() };
        PowerSources = new PowerSourceList(null) { Holder = CreationHolder() };
        ExternalPowerSource source = new(null) { Holder = CreationHolder() };
        _externalPowerSource = source;
        source.ExternalPowerControl = this;
        _ = PowerSources.AddChild(source);
        ResearchPointsLeft = 0;
        ResearchSpellId = null;
        ResearchPercentage = DefaultResearchPercentage;
        _nextEnchantmentId = 1;
    }

    private int _nextEnchantmentId;

    public bool CheatEnabled { get; set; }

    // The player sets itself in the initializer.
    public Player Player { get; init; } = null!;

    private int _updateCount;

    public int ExternalMana { get; set; }
    public int ExternalPower { get; private set; }

    private readonly ExternalPowerSource _externalPowerSource;

    public int Mana { get; private set; }

    public int ResearchPercentage { get; set; }

    /// <summary>The known spells, in the order in which the player learned them. A computer player draws from a walk over them.</summary>
    public List<SpellId> Spells { get; }

    /// <summary>The stored default of <see cref="Spells"/>, 0 from the constructor. A load keeps a different one.</summary>
    public int SpellsDefault { get; set; }

    public SpellId? ResearchSpellId { get; set; } = null;
    public int ResearchPointsLeft { get; set; }

    public EnchantmentList Enchantments { get; init; }

    // The stored enchantment order of a load. ApplyStoredLoad writes it after activation.
    private int[]? _pendingEnchantmentOrder;

    public PowerSourceList PowerSources { get; }

    public PlayerEnchantmentTypes ActiveEnchantments { get; private set; }

    public PlayerEnchantmentTypes EnemyEnchantments { get; private set; }

    public event EventHandler? Changed;

    // Spells.PAS:1927
    public override void Dispose()
    {
        try
        {
            Enchantments.Dispose();
            Changed = null;
            _ = PowerSources.RemoveChild(_externalPowerSource);
            // A control that reaches no map has no destroying map to report and still disposes its sources.
            if (PowerSources.Count != 0 && FindEngine()?.StrategicMapOrNull is { } strategicMap && strategicMap.Status.Contains(HexSpriteMapStatuses.Destroying))
            {
                try
                {
                    throw new InvalidOperationException("oohps");
                }
                catch (Exception error)
                {
                    HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                }
            }

            // { Original bug: the diagnostic exception is swallowed. }
            PowerSources.Dispose();
            _externalPowerSource.Dispose();
            base.Dispose();
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }
    }

    // Spells.PAS:1947
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Mana = persister.Int32("Mana", value: Mana);
        ResearchPercentage = persister.Int32("ResearchPercentage", value: ResearchPercentage, fallback: DefaultResearchPercentage);
        SpellsDefault = persister.IdList(name: "Spells", list: Spells, defaultValue: SpellsDefault);
        ResearchSpellId = persister.OptionalId("ResearchSpellId", value: ResearchSpellId, width: IdWidth.Int32, fallback: 0);
        ResearchPointsLeft = persister.Int32("ResearchPointsLeft", value: ResearchPointsLeft);
        persister.Object("Enchantments", objectValue: Enchantments);
        ActiveEnchantments = persister.Set("ActiveEnchantments", value: ActiveEnchantments);
        ExternalMana = persister.Int32("ExternalMana", value: ExternalMana);
        ExternalPower = persister.Int32("ExternalPower", value: ExternalPower);
        CheatEnabled = persister.Boolean("CheatEnabled", value: CheatEnabled);
        _nextEnchantmentId = persister.Int32("NextEnchantmentId", value: _nextEnchantmentId);
        int[] enchantmentIds = new int[Enchantments.Count];
        for (int index = 0; index < enchantmentIds.Length; index++)
        {
            enchantmentIds[index] = Enchantments[index].EnchantmentId;
        }

        _pendingEnchantmentOrder = persister.PortIdList("EnchantmentOrder", liveIds: enchantmentIds);
    }

    /// <summary>Moves the stored enchantment ids to the front. An absent list leaves the live order.</summary>
    internal void ApplyStoredLoad()
    {
        int[]? order = _pendingEnchantmentOrder;
        _pendingEnchantmentOrder = null;
        if (order is null)
        {
            return;
        }

        StoredOrder.MoveToFront(
            count: Enchantments.Count,
            idAt: index => Enchantments[index].EnchantmentId,
            move: Enchantments.MoveChild,
            storedIds: order);
    }

    /// <summary>Stages a stored enchantment order for a reorder test.</summary>
    internal void StageStoredLoad(int[] enchantmentOrder) => _pendingEnchantmentOrder = enchantmentOrder;

    // Spells.PAS:2243
    public void StartTurnAfterChildren(PlayerId? player)
    {
        if (PlayerIdExtensions.ToOriginal(player) == PlayerIdExtensions.ToOriginal(Player.PlayerIndex))
        {
            NewTurn();
        }
    }

    // Spells.PAS:2243. The enchantments come after this control's own handling.
    protected internal override void ForEachForward(EngineNotice notice, Action<EngineObject> visit, Action runAfterChildren)
    {
        runAfterChildren();
        visit(Enchantments);
    }

    // Spells.PAS:1962
    public bool CanCheat => Player.PlayerType == PlayerType.Human && CheatEnabled;

    // Spells.PAS:1967
    public void SetActiveEnchantments(PlayerEnchantmentTypes enchantments)
    {
        ActiveEnchantments = enchantments;
        StrategicMap strategicMap = Engine.StrategicMap;
        for (int playerNumber = strategicMap.Players.Count - 1; playerNumber >= 1; playerNumber--)
        {
            if (playerNumber != PlayerIdExtensions.ToOriginal(Player.PlayerIndex))
            {
                strategicMap.Players[playerNumber].MagicControl.UpdateEnemyEnchantments();
            }
        }
    }

    // Spells.PAS:1976
    public void UpdateEnemyEnchantments()
    {
        EnemyEnchantments = PlayerEnchantmentTypes.None;
        StrategicMap strategicMap = Engine.StrategicMap;
        for (int playerNumber = strategicMap.Players.Count - 1; playerNumber >= 1; playerNumber--)
        {
            if (playerNumber != PlayerIdExtensions.ToOriginal(Player.PlayerIndex))
            {
                if (strategicMap.Players[playerNumber].DiplomaticRelations.GetDiplomaticRelation(Player.PlayerIndex) == DiplomaticRelation.War)
                {
                    PlayerMagicControl magic = strategicMap.Players[playerNumber].MagicControl;
                    if (magic.ActiveEnchantments.Contains(PlayerEnchantmentTypes.WaterMastery))
                    {
                        EnemyEnchantments |= PlayerEnchantmentTypes.WaterMastery;
                    }

                    if (magic.ActiveEnchantments.Contains(PlayerEnchantmentTypes.LifeMastery))
                    {
                        EnemyEnchantments |= PlayerEnchantmentTypes.LifeMastery;
                    }

                    if (magic.ActiveEnchantments.Contains(PlayerEnchantmentTypes.DeathMastery))
                    {
                        EnemyEnchantments |= PlayerEnchantmentTypes.DeathMastery;
                    }

                    if (magic.ActiveEnchantments.Contains(PlayerEnchantmentTypes.AirMastery))
                    {
                        EnemyEnchantments |= PlayerEnchantmentTypes.AirMastery;
                    }
                }
            }
        }
    }

    // Spells.PAS:1993
    public int GetManaIncome() => GetNetPowerToMana();

    // Spells.PAS:1995
    public int GetManaUpkeep()
        => Enchantments.Sum(static enchantment => enchantment.Upkeep) + Engine.StrategicMap.GlobalMagicControl.GetEnchantmentUpkeep(Player.PlayerIndex);

    // Spells.PAS:2004
    public void SetMana(int mana)
    {
        if (mana < 0)
        {
            mana = 0;
        }

        if (mana != Mana)
        {
            Mana = mana;
            CheckManaVictory();
            Update();
        }
    }

    /// <summary>Ends the game with a victory when it is won by mana and the player has enough of it.</summary>
    public void CheckManaVictory()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.VictoryCondition == StrategicMapVictoryCondition.AccumulateMana && strategicMap.VictoryMana <= Mana)
        {
            strategicMap.GameOver(Player.PlayerIndex, status: GameOverStatus.Won);
        }
    }

    // Spells.PAS:2015
    public int GetPower() => PowerSources.Sum(static source => source.Power());

    // Spells.PAS:2023
    public void OutOfMana(int mana)
    {
        while (mana > 0 && Enchantments.Count != 0)
        {
            int candidateIndex = Enchantments.Count;
            int cheapestIndex = candidateIndex - 1;
            while (candidateIndex != 0)
            {
                candidateIndex -= 1;
                Enchantment candidate = Enchantments[candidateIndex];
                Enchantment cheapest = Enchantments[cheapestIndex];
                if (candidate.Upkeep < cheapest.Upkeep)
                {
                    cheapestIndex = candidateIndex;
                }
            }

            if (cheapestIndex != -1)
            {
                mana -= Enchantments[cheapestIndex].Upkeep;
                PlayerMagicEventLog log = new(null, holder: CreationHolder())
                {
                    Player = Player.PlayerIndex,
                    Mode = PlayerMagicEventLog.EventMode.OutOfMana,
                };
                MapCoordinate location = Enchantments[cheapestIndex].Location;
                int locationX = location.X;
                int locationY = location.Y;
                int locationMapLevel = location.MapLevel;
                log.Location = new MapCoordinate((sbyte)locationX, (sbyte)locationY, (sbyte)locationMapLevel);
                log.EnchantmentName = Enchantments[cheapestIndex].GetName();
                EventLogbook logbook = Engine.StrategicMap.Players[Player.PlayerIndex].EventLogbook;
                logbook.AddEvent(log);
                _ = ExecuteDispelEnchantment(cheapestIndex);
            }
        }

        if (mana > 0)
        {
            Engine.StrategicMap.GlobalMagicControl.OutOfMana(PlayerId.FromOriginal((sbyte)(byte)PlayerIdExtensions.ToOriginal(Player.PlayerIndex)), mana);
        }
    }

    // Spells.PAS:2052
    public void RemoveEnchantments()
    {
        while (Enchantments.Count != 0)
        {
            _ = ExecuteDispelEnchantment(Enchantments.Count - 1);
        }
    }

    // Spells.PAS:2064
    public bool ExecuteSpellResearched(SpellId spellId)
    {
        if (Spells.IndexOf(spellId) == -1)
        {
            Spells.Add(spellId);
        }

        if (spellId == ResearchSpellId)
        {
            ResearchPointsLeft = 0;
            ResearchSpellId = null;
        }

        return true;
    }

    // Spells.PAS:2074
    public void NewTurn()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Day == 1 && Player.PlayerIndex != PlayerId.Independent && (strategicMap.GameType != GameType.Campaign || Spells.Count == 0))
        {
            List<SpellId> candidates = [];
            for (int kindOrdinal = (int)SpellType.Combat; kindOrdinal <= (int)SpellType.Global; kindOrdinal++)
            {
                SpellType kind = (SpellType)kindOrdinal;
                candidates.Clear();
                foreach (CatalogSlot<Spell?> spellRow in CatalogSequence.Forward(Engine.GamePack.SpellControl.RegisteredSpells))
                {
                    SpellId spellId = SpellId.FromInt32(spellRow.Slot);
                    Spell? spell = Engine.GamePack.SpellControl[spellId];
                    // On day 1 the player has the leader that ValidateLeader gave him.
                    if (spell is not null && Spells.IndexOf(spellId) == -1 && spell.SpellType == kind && (spell.MagicSphere == MagicSphere.Cosmos || Player.Leader!.GetSpherePicks(spell.MagicSphere) > 0) && spell.SpellLevel == 1)
                    {
                        candidates.Add(spellId);
                    }
                }

                if (candidates.Count > 0)
                {
                    int index = Engine.StrategicMap.Random(candidates.Count);
                    Spells.Add(candidates[index]);
                }
            }
        }

        if (ResearchSpellId is { } researchSpellId)
        {
            if (Spells.IndexOf(researchSpellId) == -1)
            {
                int netPowerToResearch = GetNetPowerToResearch();
                ResearchPointsLeft -= netPowerToResearch;
                if (ResearchPointsLeft <= 0)
                {
                    if (ResearchPointsLeft < 0)
                    {
                        Mana += unchecked(-ResearchPointsLeft);
                    }

                    PlayerMagicEventLog log = new(null, holder: CreationHolder())
                    {
                        Player = Player.PlayerIndex,
                        Mode = PlayerMagicEventLog.EventMode.SpellResearched,
                        SpellId = ResearchSpellId,
                    };
                    Player.EventLogbook.AddEvent(log);
                    _ = ExecuteSpellResearched(researchSpellId);
                    if (Player.PlayerIndex == Engine.StrategicMap.SeatedPlayer && Player.PlayerType == PlayerType.Human)
                    {
                        _ = log.Execute(false, trigger: ExecuteTrigger.Event, done: null);
                    }
                }
            }
            else
            {
                ResearchSpellId = null;
                int netPowerToResearch = GetNetPowerToResearch();
                Mana += netPowerToResearch;
            }
        }
        else
        {
            int netPowerToResearch = GetNetPowerToResearch();
            Mana += netPowerToResearch;
        }

        int manaIncome = GetManaIncome();
        int manaUpkeep = GetManaUpkeep();
        Mana = Mana + manaIncome - manaUpkeep;
        if (Mana < 0)
        {
            OutOfMana(-Mana);
            Mana = 0;
        }

        // The original calls SetMana here with the value that is already stored, which does nothing (Spells.PAS:2198).
        // PlayerControl.NewTurn counts the income for the victory (deviations.md section 144).
        Update();
    }

    // Spells.PAS:2146
    public int GetNetPower()
    {
        int result = GetPower();
        return Engine.StrategicMap.GlobalMagicControl.ActiveEnchantments.Contains(GlobalEnchantmentTypes.PowerLeak)
            ? (result + 1) / 2
            : result;
    }

    // Spells.PAS:2151
    public int GetNetPowerToMana()
    {
        int result = GetNetPower() - GetNetPowerToResearch();
        switch (Player.PlayerType)
        {
            case PlayerType.Cpu2:
                return Round(result * Cpu2ManaConversionFactor);
            case PlayerType.Cpu3:
                return Round(result * Cpu3ManaConversionFactor);
            case PlayerType.Cpu4:
                return Round(result * Cpu4ManaConversionFactor);
            case PlayerType.Cpu5:
                return Round((double)result * Cpu5ManaConversionFactor);
            case PlayerType.Human:
            case PlayerType.Cpu1:
            case PlayerType.Independent:
            case PlayerType.Free:
            default:
                break;
        }

        return result;
    }

    // Spells.PAS:2161
    public int GetNetPowerToResearch() => Round(GetNetPower() * ResearchPercentage * Percent.Factor);

    // Spells.PAS:2163
    public int ResearchTurns(int power, int points)
    {
        int result;
        if (power > 0)
        {
            result = points / power;
            if (points % power != 0)
            {
                result += 1;
            }
        }
        else
        {
            return UnavailableResearchTurns;
        }

        return result;
    }

    // Spells.PAS:2172
    public int GetResearchTurnsLeft() => ResearchTurns(GetNetPowerToResearch(), points: ResearchPointsLeft);

    // Spells.PAS:2176
    public bool ValidResearchSpell(Spell spell)
    {
        Span<int> counts = stackalloc int[SpellLevelCount];
        // ValidateLeader gives the player a leader, and a player whose leader dies is out of the game.
        if (Player.Leader!.GetSpherePicks(spell.MagicSphere) >= spell.SpellLevel && Spells.IndexOf(spell.SpellId) == -1)
        {
            counts.Clear();
            for (int i = Spells.Count - 1; i >= 0; i--)
            {
                Spell? knownSpell = Engine.GamePack.SpellControl[Spells[i]];
                if (knownSpell.SpellLevel > 0 && knownSpell.IsEnabled && spell.MagicSphere == knownSpell.MagicSphere)
                {
                    counts[knownSpell.SpellLevel - 1] += 1;
                }
            }

            int level = 1;
            while (counts[level - 1] >= 2 && level < counts.Length)
            {
                level += 1;
            }

            if (Engine.Demo)
            {
                level = 2;
            }

            return level >= spell.SpellLevel;
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:2199
    public void ListResearchSpells(SpellList list, SpellTypes spellTypes)
    {
        foreach (CatalogSlot<Spell?> spellRow in CatalogSequence.Forward(Engine.GamePack.SpellControl.RegisteredSpells))
        {
            int spellId = spellRow.Slot;
            Spell? spell = Engine.GamePack.SpellControl[SpellId.FromInt32(spellId)];
            if (spell is not null && spellTypes.Contains(spell.SpellType.ToFlag()) && ValidResearchSpell(spell))
            {
                list.Add(spell);
            }
        }
    }

    // Spells.PAS:2211
    public void ListSpells(SpellList list, SpellTypes spellTypes)
    {
        Spell? spell;
        if (CheatEnabled && Player.PlayerType == PlayerType.Human)
        {
            GamePack gamePack = Engine.GamePack;
            foreach (CatalogSlot<Spell?> spellRow in CatalogSequence.Forward(gamePack.SpellControl.RegisteredSpells))
            {
                int spellId = spellRow.Slot;
                spell = gamePack.SpellControl[SpellId.FromInt32(spellId)];
                if (spell is not null && spell.IsEnabled && spellTypes.Contains(spell.SpellType.ToFlag()))
                {
                    list.Add(spell);
                }
            }
        }
        else
        {
            for (int i = 0, last = Spells.Count - 1; i <= last; i++)
            {
                spell = Engine.GamePack.SpellControl[Spells[i]];
                if (spell is not null && spell.IsEnabled && spellTypes.Contains(spell.SpellType.ToFlag()))
                {
                    list.Add(spell);
                }
            }
        }
    }

    // Spells.PAS:2231
    public HeldLock BeginUpdate()
    {
        _updateCount += 1;
        return new HeldLock("magic control update", release: EndUpdate);
    }

    // Spells.PAS:2233
    public void EndUpdate()
    {
        _updateCount -= 1;
        if (_updateCount == 0)
        {
            Update();
        }
    }

    // Spells.PAS:2235
    public void Update()
    {
        if (_updateCount == 0)
        {
            UpdateEnemyEnchantments();
            EventHandler? handlers = Changed;
            EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(Changed));
            handlers?.Invoke(this, e: EventArgs.Empty);
        }
    }

    // The low 20 bits. The player index is stored above them.
    private const int EnchantmentCounterMask = 0x000F_FFFF;

    // Spells.PAS:2249
    public void ValidateEnchantmentId(Enchantment enchantment)
    {
        int id;
        // { Preserve a valid unused ID before allocating a new one. }
        if (enchantment.EnchantmentId != 0 && enchantment.EnchantmentId >>> 24 == PlayerIdExtensions.ToOriginal(Player.PlayerIndex))
        {
            id = enchantment.EnchantmentId;
            enchantment.EnchantmentId = 0;
            if (Enchantments.IndexOfId(id) == -1)
            {
                enchantment.EnchantmentId = id;
            }
        }
        else
        {
            enchantment.EnchantmentId = 0;
        }

        if (enchantment.EnchantmentId == 0)
        {
            if (_nextEnchantmentId == 0)
            {
                _nextEnchantmentId = 1;
            }

            id = (PlayerIdExtensions.ToOriginal(Player.PlayerIndex) << 24) + _nextEnchantmentId;
            _nextEnchantmentId += 1;
            if (_nextEnchantmentId > EnchantmentCounterMask)
            {
                _nextEnchantmentId = 1;
            }

            while (Enchantments.IndexOfId(id) != -1)
            {
                id = (PlayerIdExtensions.ToOriginal(Player.PlayerIndex) << 24) + _nextEnchantmentId;
                _nextEnchantmentId += 1;
                if (_nextEnchantmentId > EnchantmentCounterMask)
                {
                    _nextEnchantmentId = 1;
                }
            }

            enchantment.EnchantmentId = id;
        }
    }

    // Spells.PAS:2275
    public bool RegisterEnchantment(Enchantment enchantment)
    {
        if (Enchantments.IndexOfChild(enchantment) == -1)
        {
            _ = Enchantments.AddChild(enchantment);
            ValidateEnchantmentId(enchantment);
            Update();
            if (FindEngine()?.Hooks.LoadProbe is { } registerProbe)
            {
                System.Reflection.MethodBase? caller = new System.Diagnostics.StackFrame(1).GetMethod();
                int seat = PlayerIdExtensions.ToOriginal(Player.PlayerIndex);
                registerProbe($"enchant-register day={Engine.StrategicMap.Day} seat={seat} id={enchantment.EnchantmentId} unit={(enchantment as UnitEnchantment)?.UnitId ?? -1} source={enchantment.Source} caller={caller?.DeclaringType?.FullName}.{caller?.Name}");
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:2286
    public bool UnregisterEnchantment(Enchantment enchantment)
    {
        bool result = Enchantments.DropChild(enchantment) != -1;
        if (result)
        {
            Update();
            if (FindEngine()?.Hooks.LoadProbe is { } unregisterProbe)
            {
                System.Reflection.MethodBase? caller = new System.Diagnostics.StackFrame(1).GetMethod();
                int seat = PlayerIdExtensions.ToOriginal(Player.PlayerIndex);
                unregisterProbe($"enchant-unregister day={Engine.StrategicMap.Day} seat={seat} id={enchantment.EnchantmentId} unit={(enchantment as UnitEnchantment)?.UnitId ?? -1} source={enchantment.Source} caller={caller?.DeclaringType?.FullName}.{caller?.Name}");
            }
        }

        return result;
    }

    // Spells.PAS:2291
    public bool RegisterPowerSource(PowerSource source)
    {
        if (PowerSources.FindChildIndex(source) == -1)
        {
            _ = PowerSources.AddChild(source);
            Update();
            return true;
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:2301
    public bool UnregisterPowerSource(PowerSource source)
    {
        bool result = PowerSources.RemoveChild(source) != -1;
        if (result)
        {
            Update();
        }

        return result;
    }

    // Spells.PAS:2306
    public ChangePlayerMagicTokenEvent CreateChangeMagicTokenEvent()
        => new(null)
        {
            Holder = CreationHolder(),
            PlayerIndex = PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(Player.PlayerIndex)),
        };

    // Spells.PAS:2311
    public bool ExecuteDispelEnchantment(int index) => index < Enchantments.Count && Enchantments[index].Dispel();

    // Spells.PAS:2316
    public bool DispelEnchantment(Enchantment? enchantment)
    {
        int index = Enchantments.IndexOfChild(enchantment);
        if (!Player.IsBusy && index != -1)
        {
            ChangePlayerMagicTokenEvent tokenEvent = CreateChangeMagicTokenEvent();
            tokenEvent.Mode = ChangePlayerMagicTokenEventMode.DispelEnchantment;
            tokenEvent.Value = index;
            TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(Player.PlayerIndex);
            tokenControl.AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:2333
    public bool ExecuteChangePowerSettings(int percentage)
    {
        ResearchPercentage = percentage;
        Update();
        return true;
    }

    // Spells.PAS:2339
    public bool ChangePowerSettings(int percentage)
    {
        if (!Player.IsBusy)
        {
            if (percentage != ResearchPercentage)
            {
                ChangePlayerMagicTokenEvent tokenEvent = CreateChangeMagicTokenEvent();
                tokenEvent.Mode = ChangePlayerMagicTokenEventMode.ChangePowerSettings;
                tokenEvent.Value = percentage;
                TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(Player.PlayerIndex);
                tokenControl.AddEvent(tokenEvent);
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:2357
    public bool ExecuteResearchSpell(SpellId? spellId)
    {
        if ((spellId is not { } knownSpellId || Spells.IndexOf(knownSpellId) == -1) && spellId != ResearchSpellId)
        {
            ResearchSpellId = spellId;
            ResearchPointsLeft = spellId is not null ? Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(spellId))].ResearchCost : 0;

            Update();
            return true;
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:2369
    public bool ResearchSpell(SpellId? spellId)
    {
        if (!Player.IsBusy)
        {
            ChangePlayerMagicTokenEvent tokenEvent = CreateChangeMagicTokenEvent();
            tokenEvent.Mode = ChangePlayerMagicTokenEventMode.ResearchSpell;
            tokenEvent.Value = SpellIdExtensions.ToOriginal(spellId);
            TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(Player.PlayerIndex);
            tokenControl.AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:2384
    public int AIRequestOverrideUpkeep(int priority)
    {
        int result = Enchantments.Sum(enchantment => priority >= enchantment.AIUpkeepPriority ? enchantment.Upkeep : 0);

        // { Original bug: this estimate also counts global enchantments owned by other players. }
        GlobalMagicControl? globalControl = Engine.StrategicMap.GlobalMagicControl;
        result += globalControl.Enchantments.Sum(enchantment => priority >= enchantment.GetAIUpkeepPriority() ? enchantment.Upkeep : 0);

        return result;
    }

    // Spells.PAS:2400. The original list held the order and upkeep with the enchantment address in
    // column C for a player enchantment or D for a global one. An entry holds the enchantment itself.
    private readonly struct UpkeepCandidate
    {
        public int Order { get; init; }
        public int Upkeep { get; init; }
        public Enchantment Enchantment { get; init; }
        public GlobalEnchantment GlobalEnchantment { get; init; }

        // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
        public override bool Equals(object? obj)
            => throw new NotSupportedException("UpkeepCandidate does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("UpkeepCandidate does not support identity hashing on the game thread (issue 417).");
    }

    public int AIOverrideUpkeep(int priority, int amount)
    {
        List<UpkeepCandidate> candidates = [];
        for (int i = 0; i < Enchantments.Count; i++)
        {
            Enchantment enchantment = Enchantments[i];
            int upkeepPriority = enchantment.AIUpkeepPriority;
            if (upkeepPriority <= priority)
            {
                candidates.Add(new UpkeepCandidate { Order = upkeepPriority, Upkeep = enchantment.Upkeep, Enchantment = enchantment });
            }
        }
        StrategicMap strategicMap = Engine.StrategicMap;
        GlobalMagicControl? global = strategicMap.GlobalMagicControl;
        for (int i = global.Enchantments.Count - 1; i >= 0; i--)
        {
            GlobalEnchantment enchantment = strategicMap.GlobalMagicControl.Enchantments[i];
            if (enchantment.PlayerIndex != Player.PlayerIndex)
            {
                continue;
            }

            int upkeepPriority = enchantment.GetAIUpkeepPriority();
            if (upkeepPriority <= priority)
            {
                candidates.Add(new UpkeepCandidate { Order = upkeepPriority, Upkeep = enchantment.Upkeep, GlobalEnchantment = enchantment });
            }
        }
        if (candidates.Count != 0)
        {
            int dispelledUpkeep = 0;
            candidates.SortDelphiAscending(candidate => candidate.Order);
            while (dispelledUpkeep < amount && candidates.Count != 0 && Player.GameOverStatus != GameOverStatus.Lost)
            {
                UpkeepCandidate candidate = candidates[0];
                dispelledUpkeep += candidate.Upkeep;
                if (candidate.Enchantment is not null)
                {
                    _ = ExecuteDispelEnchantment(Enchantments.IndexOfChild(candidate.Enchantment));
                }
                else
                {
                    GlobalEnchantment enchantment = candidate.GlobalEnchantment;
                    _ = enchantment.Remove(PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(Player.PlayerIndex)));
                }
                candidates.RemoveAt(0);
            }
        }
        return 0;
    }
}
