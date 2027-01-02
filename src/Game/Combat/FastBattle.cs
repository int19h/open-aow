// Translated from AoWE.pas.
using System.Globalization;
using Aow.Engine.Nodes;

using Aow.Game.Combat.Actions;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.Combat;

// wall siege object count
public sealed class FastBattle(CustomNode? owner) : Battle(owner)
{
    // AIGroup.pas:7128
    public new const int ClassId = 131_760;

    public int WallSiegeObjectCount { get; set; }

    // Which enemies are held decides whether a holder strikes, so a battle can stay without a hit for a long time and
    // still be decided. Three Spider Queens won all of 160 battles against seven Battering Rams, one of them damaged,
    // and the longest run without a hit was 179 rounds. Against eight rams it was 428 rounds in 40 battles. The
    // lengths fall off so fast that this limit cuts fewer than 1 in 1,000 battles of either kind by estimate. More
    // machines for each holder make longer runs, and those were not measured.
    private const int StalledRoundsMaximum = 1_000;

    // A damage command hits with a chance of 10% or more, and a touch that kills or takes over succeeds with 1% or
    // more. 2,000 rounds without any change have a chance below 1 in 100 million then, so this limit ends only a
    // battle that no command can change.
    private const int UnchangedRoundsMaximum = 2_000;

    // The rounds that the log keeps from each end of the rounds that a stalled battle ended with.
    private const int LoggedStalledRounds = 5;

    // The rounds in a row that changed nothing, and those of them in which no command was able to change anything.
    private int _unchangedRounds;
    private int _stalledRounds;
    private bool _hasDecidingCommand;

    // What a quick battle is decided by. The states of the units, such as a web, are not part of it.
    private readonly record struct BattleTally(int AttackerCount, int DefenderCount, int HitPoints, int Mana);

    // AIGroup.pas:7175
    public override CombatUnit CreateCombatUnit() => new FastBattleUnit(null) { Holder = CreationHolder() };

    // AIGroup.pas:7310
    public override CombatResult Execute()
    {
        _ = base.Execute();
        CombatResult = CombatResult.Busy;
        string header;
        if (ValidateWallBreaching())
        {
            if (Sides[(int)CombatSideIndex.Defender].GetUndestroyedConquerObjects() != 0)
            {
                CombatSide side = Sides[(int)CombatSideIndex.Defender];
                if (side.Count > side.ConquerCount)
                {
                    while (!Terminated)
                    {
                        if (ValidateWallBreaching())
                        {
                            ExecuteCombatRound();
                        }
                        else
                        {
                            Terminate();
                        }

                        CheckTerminate();
                    }

                    UpdateStatus();
                    header = GetCombatResultText();
                    SetLogbookHeader(header);
                }
                else
                {
                    CombatResult = CombatResult.CannotInflictDamage;
                    header = AbilityRules.TranslateResourceString(Engine, text: GameText.CannotInflictDamageText);
                    SetLogbookHeader(header);
                }
            }
            else
            {
                CombatResult = CombatResult.NoDefenders;
            }
        }
        else
        {
            header = AbilityRules.TranslateResourceString(Engine, text: GameText.CannotBreachWallText);
            SetLogbookHeader(header);
            CombatResult = CombatResult.CannotBreachWall;
        }

        return CombatResult;
    }

    // AIGroup.pas:7144
    public int GetRoundDistanceMax()
    {
        int result = 0;
        int index = CombatData.Count;
        while (index != 0)
        {
            index -= 1;
            CombatObject combatObject = CombatData[index];
            if (combatObject.IsEnabled)
            {
                if (result < combatObject.FastBattleRoundDistance())
                {
                    result = combatObject.FastBattleRoundDistance();
                }
            }
        }

        return result;
    }

    // AIGroup.pas:7208
    public bool AttackerCanCrushWall()
    {
        CombatSide side = Sides[(int)CombatSideIndex.Attacker];
        return side.FindLastIndex(static combatObject => !combatObject.Status.Contains(CombatObjectStatuses.Destroyed) && combatObject.WallCombatFeatures().Contains(WallCombatFeatures.WallBreaching)) != -1;
    }

    // AIGroup.pas:7226
    public int GetAttackerBallisticCombatValue()
    {
        CombatSide side = Sides[(int)CombatSideIndex.Attacker];
        return side.Sum(static combatObject => !combatObject.Status.Contains(CombatObjectStatuses.Destroyed) && combatObject.SupportCombatMode(CombatModes.MediumRange | CombatModes.LongRange) ? combatObject.CombatValue : 0);
    }

    // AIGroup.pas:7241
    public int GetDefenderBallisticCombatValue()
    {
        CombatSide side = Sides[(int)CombatSideIndex.Defender];
        return side.Sum(static combatObject => !combatObject.Status.Contains(CombatObjectStatuses.Destroyed) && combatObject.SupportCombatMode(CombatModes.MediumRange | CombatModes.LongRange) ? combatObject.CombatValue : 0);
    }

    // AIGroup.pas:7256
    public bool ValidateWallBreaching()
    {
        CombatWall? wall = CombatData.Wall;
        // The original refuses as soon as no siege object is left (AIGroup.pas:7256-7265). Issue 415 item 4
        // (owner's ruling of 2026-12-02, docs/specs/deviations.md section 7): the battle also goes on while
        // an attacker can damage a defender behind the wall. The gate's emulation keeps the original's rule.
        if (wall is not null && !wall.Status.Contains(CombatObjectStatuses.Destroyed) && WallSiegeObjectCount == 0 && (GateSwitches.EmulateOriginalBugs || !AttackerReachesBehindWall()))
        {
            CombatResult = CombatResult.CannotBreachWall;
            return false;
        }
        else
        {
            return true;
        }
    }

    // Whether an enabled attacking unit has a combat ability, or a spell it can cast, that damages an
    // enabled defending unit across the wall situation between them: a ranged attack of medium or long
    // range, a flier, or a spell. A melee or touch attack does not reach over a wall (the wall situation
    // in StrikeAbility.FastBattleGetDamageValues, and TouchAbility.CanTouch).
    private bool AttackerReachesBehindWall()
    {
        foreach (CombatObject source in Sides[(int)CombatSideIndex.Attacker])
        {
            foreach (CombatObject target in Sides[(int)CombatSideIndex.Defender])
            {
                if (source is CombatUnit sourceUnit && target is CombatUnit { IsEnabled: true } && ReachesBehindWall(sourceUnit, target: target, situation: GetWallSituation(source, target), canTouch: true))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // A touch asks the parties of the battle where its target stands. Without them canTouch is false, because nobody touches
    // a target behind a standing wall.
    private bool ReachesBehindWall(CombatUnit source, CombatObject target, WallSituation situation, bool canTouch)
    {
        // A locked unit takes no command in the round (ExecuteCombatRound).
        if (!source.IsEnabled || source.IsLocked())
        {
            return false;
        }

        List<Ability> abilities = Engine.GamePack.AbilityControl.AbilitiesByType[(int)AbilityType.Combat];
        for (int i = abilities.Count - 1; i >= 0; i--)
        {
            Ability ability = abilities[i];
            if ((canTouch || ability is not TouchAbility) && source.GetAbilityEnabled(ability.AbilityId) && Hurts(ability.FastBattleGetDamageValues(source, defender: target, wallSituation: situation, damageValues: default), target: target))
            {
                return true;
            }
        }

        // Spell casting is an enhancement, outside the combat list. A spell counts when the fast
        // battle can cast it now, by the tests of its own spell commands
        // (SpellCastingAbility.FastBattlePrefetchCombatCommands, AoWAb.PAS:4588).
        return source.GetAbilityEnabled(AbilityId.SpellCasting) && CanCastSpellBehindWall(source, target, situation);
    }

    /// <summary>
    /// What these attackers can do at a standing wall around the field, by the tests of a battle there
    /// (<see cref="ValidateWallBreaching"/>). Nobody fights, and the troops stay where they are.
    /// </summary>
    /// <param name="defenders">The troops behind the wall. Null stands for somebody of whom nothing is known.</param>
    public static WallOutlook ReadWallOutlook(StrategicMap map, IReadOnlyList<Troop> attackers, IReadOnlyList<Troop>? defenders, MapCoordinate place)
    {
        using FastBattle battle = new(null) { Holder = map };
        _ = battle.Setup(attackers[0].Player, attackerRelation: 0, attackerX: place.X, attackerY: place.Y, attackerMapLevel: place.MapLevel, defenderPlayer: PlayerId.Independent, defenderRelation: 0, x: place.X, y: place.Y, mapLevel: place.MapLevel, logActions: false);
        CombatData data = battle.CombatData;
        CombatObject[] targets = defenders is null ? [new CombatObject(null) { Holder = battle.CreationHolder() }] : [.. defenders.Select(troop => battle.AddProbe(troop, side: CombatSideIndex.Defender, combatPlayer: data.DefenderPlayer))];
        int breakerCount = 0, crosserCount = 0, reacherCount = 0, heldUpCount = 0;
        foreach (Troop troop in attackers)
        {
            CombatUnit unit = battle.AddProbe(troop, side: CombatSideIndex.Attacker, combatPlayer: data.AttackerPlayer);
            WallCombatFeatures features = unit.WallCombatFeatures();
            if (features.Contains(WallCombatFeatures.WallBreaching))
            {
                breakerCount++;
            }
            else if (FastBattleUnit.IsWallSiegeUnit(troop, features: features))
            {
                crosserCount++;
            }
            else if (Array.Exists(targets, target => battle.ReachesBehindWall(unit, target: target, situation: WallSituation.Target, canTouch: false)))
            {
                reacherCount++;
            }
            else
            {
                heldUpCount++;
            }
        }

        return new WallOutlook(breakerCount, CrosserCount: crosserCount, ReacherCount: reacherCount, HeldUpCount: heldUpCount);
    }

    // A unit that takes no part in a battle and only answers what it can do in this one.
    private CombatUnit AddProbe(Troop troop, CombatSideIndex side, CombatPlayerId combatPlayer)
    {
        CombatUnit unit = CreateCombatUnit();
        byte id = CreateUniqueCombatObjectId();
        unit.Setup(id, side: (int)side, troop: troop, position: id, combatPlayerIndex: combatPlayer);
        CombatData.AddObject(unit);
        unit.Initialize(this);
        unit.UpdateWallCombatFeatures();
        return unit;
    }

    // Whether an attack takes hit points of the target. A bare combat object stands for somebody of whom nothing is known, and
    // it has no hit points that limit the expected damage, so the full damage of the attack answers there.
    private static bool Hurts(AbilityDamageValues values, CombatObject target)
        => (target is CombatUnit ? values.SourceDamage : values.SourceCost) > 0;

    // Whether the unit has a combat spell it can cast in this battle that damages the target across the
    // wall situation. The tests are the spell command's: a human caster with a strategic cast in progress
    // casts nothing, the spell cheat opens every combat spell, and otherwise the caster casts a known combat
    // spell now (CanCastSpellInstantly, the hero's casting points and the player's mana). The prefetch's
    // strength test changes from round to round and stays out.
    private bool CanCastSpellBehindWall(CombatUnit source, CombatObject target, WallSituation situation)
    {
        Troop troop = source.Troop;
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Players[troop.Player].PlayerType == PlayerType.Human && troop.CastingSpellId is not null)
        {
            return false;
        }

        PlayerMagicControl magic = strategicMap.Players[troop.Player].MagicControl;
        SpellControl spells = Engine.GamePack.SpellControl;
        if (magic.CanCheat)
        {
            foreach (CatalogSlot<Spell?> spellRow in CatalogSequence.Forward(spells.RegisteredSpells))
            {
                Spell? spell = spellRow.Entry;
                if (spell is not null && spell.SpellControlTypes.Contains(SpellControlTypes.Combat))
                {
                    AbilityDamageValues values = spell.FastBattleGetDamageValues(source, target: target, wallSituation: situation, values: default);
                    if (Hurts(values, target: target))
                    {
                        return true;
                    }
                }
            }
        }
        else
        {
            for (int i = 0; i < magic.Spells.Count; i++)
            {
                Spell? spell = spells[magic.Spells[i]];
                if (spell is not null && spell.SpellControlTypes.Contains(SpellControlTypes.Combat)
                    && troop.CanCastSpellInstantly(spell.SpellId, mana: spell.CastingManaWithOriginalSlip).IsAllowed)
                {
                    AbilityDamageValues values = spell.FastBattleGetDamageValues(source, target: target, wallSituation: situation, values: default);
                    if (Hurts(values, target: target))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Notes a command that a unit is about to run. A command decides something when it can take hit points or a
    /// unit, or when its target can still fight, because a held enemy that gets free strikes back.
    /// </summary>
    internal void CommandStarted(FastBattleCommand command)
        => _hasDecidingCommand |= command.Target is { CombatValue: not 0 }
            || Engine.GamePack.AbilityControl[command.AbilityId].FastBattleCanDecide(command);

    private BattleTally CountTally()
    {
        CombatData data = CombatData;
        int hitPoints = 0;
        for (int i = data.Count - 1; i >= 0; i--)
        {
            CombatObject combatObject = data[i];
            if (combatObject.IsEnabled)
            {
                hitPoints += combatObject.HitPoints;
            }
        }

        return new BattleTally(
            AttackerCount: Sides[(int)CombatSideIndex.Attacker].Count(static combatObject => combatObject.IsEnabled),
            DefenderCount: Sides[(int)CombatSideIndex.Defender].Count(static combatObject => combatObject.IsEnabled),
            HitPoints: hitPoints,
            Mana: Engine.StrategicMap.Players.Sum(static player => player.MagicControl.Mana));
    }

    // The original goes on for as long as a unit does something, so a Spider Queen that webs one Battering Ram
    // after another never ends its battle. The port ends it like a round in which nobody does anything
    // (deviations.md section 143).
    private void EndStalledBattle(BattleTally before)
    {
        // Until this round a unit can be on its way to the enemy.
        if (Round <= GetRoundDistanceMax() || before != CountTally())
        {
            _unchangedRounds = 0;
            _stalledRounds = 0;
            return;
        }

        _unchangedRounds += 1;
        _stalledRounds = _hasDecidingCommand ? 0 : _stalledRounds + 1;
        if (_stalledRounds >= StalledRoundsMaximum || _unchangedRounds >= UnchangedRoundsMaximum)
        {
            Terminate();
            ShortenLogbook();
        }
    }

    // Every player who sees the battle keeps its log for three days, and a save writes each of the logs. The log of
    // the rounds that changed nothing holds thousands of actions, so one header stands for most of them. Nothing in
    // these rounds took a unit or a hit point, and the replay ends with the stored final data.
    private void ShortenLogbook()
    {
        CombatActionList actions = Logbook.Actions;
        List<int> roundStarts = [];
        for (int i = 0; i < actions.Count; i++)
        {
            if (actions[i] is NewCombatRoundCombatAction)
            {
                roundStarts.Add(i);
            }
        }

        // The log has no actions when the caller did not ask for them.
        int firstRound = roundStarts.Count - _unchangedRounds + LoggedStalledRounds;
        int endRound = roundStarts.Count - LoggedStalledRounds;
        if (firstRound < LoggedStalledRounds || firstRound >= endRound)
        {
            return;
        }

        string rounds = string.Create(CultureInfo.InvariantCulture, handler: $"{firstRound + 1} - {endRound}");
        UpdateHeaderCombatAction header = new(null) { Holder = CreationHolder(), Header = FormatRound(rounds) };
        actions.Replace(roundStarts[firstRound], count: roundStarts[endRound] - roundStarts[firstRound], replacement: header);
    }

    private string FormatRound(string round) => AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_roundFormat), arguments: [round]);

    // AIGroup.pas:7268
    public void ExecuteCombatRound()
    {
        BattleTally before = CountTally();
        _hasDecidingCommand = false;
        NewRound();
        bool idle = true;
        List<CombatObject> objects = [];
        int round = Round;
        SetLogbookHeader(FormatRound(round.ToString(CultureInfo.InvariantCulture)));
        for (int playerIndex = 0, last = CombatData.TurnOrder.Count - 1; playerIndex <= last; playerIndex++)
        {
            NewTurn(CombatData.TurnOrder[playerIndex]);
            objects.Clear();
            int index = CombatData.Count - 1;
            for (; index >= 0; index -= 1)
            {
                CombatObject combatObject = CombatData[index];
                if (combatObject.CombatPlayer == CombatData.CurrentPlayer && combatObject.IsEnabled && !combatObject.IsLocked() && !combatObject.Status.Contains(CombatObjectStatuses.TurnDone))
                {
                    objects.Add(combatObject);
                }
            }

            int moveCost = 0;
            do
            {
                index = objects.Count;
                while (index != 0)
                {
                    index -= 1;
                    if (objects[index].IsEnabled)
                    {
                        if (objects[index].FastBattleExecute(moveCost))
                        {
                            idle = false;
                            objects.RemoveAt(index);
                        }
                    }
                }

                moveCost += 1;
            }
            while (!(moveCost >= 3));
        }

        if (idle)
        {
            if (Round > GetRoundDistanceMax())
            {
                Terminate();
            }
        }
        else if (!GateSwitches.EmulateOriginalBugs)
        {
            EndStalledBattle(before);
        }
    }

    private static readonly string s_roundFormat = "Round: %s";
}
