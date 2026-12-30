// Translated from AoWTC.pas.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Terrain;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.PCharStrings;

namespace Aow.Game.Combat;

// Side. Units. Allies. Enemies. Moves. Walls. CurrentMove. UnitIndex. UnitLimit. MinMoves.
// HeroMoves. NormalUnits. IgnoreWalls. Flee. Status
public sealed class BattleAI(EngineObject creator)
{
    private const int DamageEvaluationLimit = 1_000_000;
    private const int GroupBonusLimit = 1_000_000;
    private const int ClearShotProbeValue = 1_000;
    private const int PercentBase = 100;
    private const int SafetyDistanceLimit = 15;
    private const int ZeroStrengthPenalty = 10_000;
    private const int BattleMoveValueLimit = 100_000_000;
    private const int FleeMoveValueBase = 110_000_000;

    private enum TurnStep
    {
        CreateUnitList = 0,
        CreateMoveList = 1,
        CreateWallCrushList = 2,
        BuildGroupBonuses = 3,
        AddGroupBonuses = 4,
        PickMove = 5,
    }

    private CombatSideIndex _side;

    // The collect step admits only tactical battle units, so the element casts never fail.
    private readonly List<TacticalBattleUnit> _units = [];
    private readonly List<TacticalBattleUnit> _allies = [];
    private readonly List<TacticalBattleUnit> _enemies = [];
    private readonly List<BattleAIMove> _moves = [];
    private readonly List<CityWall> _walls = [];

    // The units that stay in a siege although the flee flag stands (issue 415). A list, not a set keyed
    // by a live object (issue 417).
    private readonly List<TacticalBattleUnit> _siegeShooters = [];
    private TurnStep _currentMove;
    private int _unitIndex;
    private int _unitLimit;
    private int _minMoves;
    private int _heroMoves;
    private int _normalUnits;
    private bool _ignoreWalls;
    private bool _flee;

    // The first failure of a turn shows its message. The later failures of the turn are in the log only.
    private bool _isFailureReported;

    public AIStatus Status { get; set; }

    // The node that created this battle AI. It and the nodes it creates reach the engine through it.
    public EngineObject Creator { get; } = creator;

    // AoWTC.pas:774
    public void Reset()
    {
        Status = AIStatus.Idle;
        _currentMove = TurnStep.CreateUnitList;
    }

    private TurnStep NextTurnStep() => _currentMove switch
    {
        TurnStep.CreateUnitList => TurnStep.CreateMoveList,
        TurnStep.CreateMoveList => TurnStep.CreateWallCrushList,
        TurnStep.CreateWallCrushList => TurnStep.BuildGroupBonuses,
        TurnStep.BuildGroupBonuses => TurnStep.AddGroupBonuses,
        TurnStep.AddGroupBonuses => TurnStep.PickMove,
        TurnStep.PickMove => throw new InvalidOperationException("No battle AI turn step follows PickMove."),
        _ => throw new InvalidOperationException($"Unknown battle AI turn step {_currentMove}."),
    };

    // AoWTC.pas:780
    public void BeginTurn()
    {
        _isFailureReported = false;
        EvalBattle();
    }

    // AoWTC.pas:785
    public void ContinueTurn() => EvalBattle();

    // AoWTC.pas:790
    public void CreateMove(BattleAIMoveType moveType, int x, int y, int evaluation, AbilityId ability, SpellId? spell, TacticalBattleUnit unit, CombatObject? target)
    {
        BattleAIMove move = new()
        {
            UnitHexSprite = unit.UnitHexSprite,
            Target = target,
            MoveType = moveType,
            Ability = ability,
            Spell = spell,
            X = x.TruncateToUInt16(),
            Y = y.TruncateToUInt16(),
            Value = evaluation
        };
        _moves.Add(move);
    }

    // The rounds in which an attacker facing a standing wall stays to walk into shooting range.
    private const int SiegeApproachRounds = 3;

    // Issue 415 (docs/specs/deviations.md section 7). The original sets the flee flag for an
    // attacker facing a standing wall (AoWTC.pas:1689-1690) and clears it only for a unit that
    // passes or crushes the wall or damages it (AoWTC.pas:1750, 1859, 1868, 1877, 1186, 1242, 1464,
    // 1515). While the flag stands, phase 4 sends every attacking unit to a flee location, also an
    // archer that can shoot the defenders over the wall. The port keeps the flee move from a unit
    // that plans a shot or a spell at a defending unit with a positive value after EvalPath: from
    // where it stands in any round, or after a walk into range in the first rounds. Every other
    // unit keeps the original's flee move.
    internal void NoteSiegeShooter(TacticalBattleUnit unit, CombatObject? target, int shotValue, bool isApproach)
    {
        if (!GateSwitches.EmulateOriginalBugs
            && _siegeIdleRounds < SiegeIdleRoundLimit
            && shotValue > 0
            && target is TacticalBattleUnit targetUnit
            && targetUnit.Side != unit.Side
            && (!isApproach || Creator.Engine.CombatMap.Combat.CombatData.Round <= SiegeApproachRounds)
            && !_siegeShooters.Contains(unit))
        {
            _siegeShooters.Add(unit);
        }
    }

    // Whether the unit stays in this turn's siege although the flee flag stands (issue 415).
    internal bool IsSiegeShooter(TacticalBattleUnit unit) => _siegeShooters.Contains(unit);

    // The consecutive rounds after the approach rounds without damage to the defending side that end every
    // stay (issue 415). The number is the approach window's: the original ends a fast battle after an idle
    // round (FastBattle.ExecuteCombatRound), and a tactical battle has no such end.
    private const int SiegeIdleRoundLimit = SiegeApproachRounds;

    // A defending combat unit and its hit points at the start of an attacker round (issue 415).
    private readonly record struct SiegeDefender(CombatUnit Unit, int HitPoints)
    {
        // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
        public bool Equals(SiegeDefender other)
            => throw new NotSupportedException("SiegeDefender does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("SiegeDefender does not support identity hashing on the game thread (issue 417).");
    }

    // The round of the last siege count, the defending units then, and the rounds since the last
    // damage. A list, not a map keyed by a live object (issue 417).
    private int _siegeRound;
    private readonly List<SiegeDefender> _siegeDefenders = [];
    private int _siegeIdleRounds;

    // Counts the attacker's rounds without damage to a defending unit. Phase 0 runs once per attacker
    // move, so a round counts once. Round 1 starts a new battle.
    internal void CountSiegeRound(int round)
    {
        if (round == _siegeRound && round > 1)
        {
            return;
        }

        if (round <= 1 || round < _siegeRound)
        {
            _siegeIdleRounds = 0;
        }
        else
        {
            // The approach rounds walk into range and count no idle round.
            _siegeIdleRounds = IsSiegeDefenderDamaged() || round <= SiegeApproachRounds ? 0 : _siegeIdleRounds + 1;
        }

        _siegeRound = round;
        _siegeDefenders.Clear();
        CombatData data = Creator.Engine.CombatMap.Combat.CombatData;
        for (int i = 0; i < data.Count; i++)
        {
            if (data[i] is CombatUnit unit && IsSiegeDefender(unit))
            {
                _siegeDefenders.Add(new SiegeDefender(unit, HitPoints: unit.HitPoints));
            }
        }
    }

    // Whether a defending unit of the last count lost hit points or left the battle since then. The
    // count looks at each unit, not at the side's sum, so a heal on one defender (Remedy, Healing
    // Water, High Prayer, Life Stealing) does not hide the damage on another. It reads the battle
    // data, not the visible enemies of phase 0, so a unit that steps out of the explored fields is no
    // damage.
    private bool IsSiegeDefenderDamaged()
    {
        CombatData data = Creator.Engine.CombatMap.Combat.CombatData;
        foreach ((CombatUnit unit, int hitPoints) in _siegeDefenders)
        {
            bool isPresent = false;
            for (int i = 0; i < data.Count && !isPresent; i++)
            {
                isPresent = ReferenceEquals(data[i], unit);
            }

            if (!isPresent || !IsSiegeDefender(unit) || unit.HitPoints < hitPoints)
            {
                return true;
            }
        }

        return false;
    }

    // An enabled combat unit on the side the battle AI fights.
    private bool IsSiegeDefender(CombatUnit unit)
        => unit.IsEnabled && unit.Side != _side && unit.Side != CombatSideIndex.Neutral;

    // Issue 409: a unit that crosses a standing wall of this terrain in the battle AI's path checks. The
    // gate's emulation keeps the original's names (AoWTC.pas:926-928, 1382, 1546).
    private static bool CrossesWall(TacticalBattleUnit? unit, int terrain)
    {
        return GateSwitches.EmulateOriginalBugs
            ? unit is not null && (unit.GetAbilityEnabled(AbilityId.Flying) || unit.GetAbilityEnabled(AbilityId.WallClimbing) || unit.GetAbilityEnabled(AbilityId.PassWall))
            : CityWall.CanCross(unit?.Troop, terrainNumber: terrain);
    }

    // AoWTC.pas:805
    public int TacticalBattleDamageValueToDamageEvaluation(int sourceDamageValue, int targetDamageValue, CombatObject source, CombatObject target)
    {
        int strength = target.GetTargetStrength();
        if (target is TacticalBattleUnit targetUnit)
        {
            if (targetUnit.Troop is Hero)
            {
                strength = TacticalArithmetic.Multiply(strength, right: 2, procedure: "TCAI.tcDVtoDEV");
            }

            if (targetUnit.Troop is Leader)
            {
                strength = TacticalArithmetic.Multiply(strength, right: 2, procedure: "TCAI.tcDVtoDEV");
            }
        }

        int result = TacticalArithmetic.Multiply(strength, right: sourceDamageValue, procedure: "TCAI.tcDVtoDEV");
        strength = source.GetTargetStrength();
        if (source is TacticalBattleUnit sourceUnit)
        {
            if (sourceUnit.Troop is Hero)
            {
                strength = TacticalArithmetic.Multiply(strength, right: 2, procedure: "TCAI.tcDVtoDEV");
            }

            if (sourceUnit.Troop is Leader)
            {
                strength = TacticalArithmetic.Multiply(strength, right: 2, procedure: "TCAI.tcDVtoDEV");
            }
        }

        int sourceProduct = TacticalArithmetic.Multiply(strength, right: targetDamageValue, procedure: "TCAI.tcDVtoDEV");
        TacticalArithmetic.SubtractFrom(ref result, amount: sourceProduct, procedure: "TCAI.tcDVtoDEV");
        return result / PercentBase;
    }

    // AoWTC.pas:823
    public bool ChargeFromPosition(int position)
    {
        bool result;
        if (position == 0)
        {
            result = false;
            if (_side == CombatSideIndex.Defender && Creator.Engine.CombatMap.Combat.CombatData.WallType != 0 && !Creator.Engine.CombatMap.Combat.CombatData.WallBreached)
            {
                return true;
            }
            else
            {
                int emptyCount = 0;
                for (int partyPosition = 1; partyPosition <= HexGeometry.NeighborCount; partyPosition++)
                {
                    CombatMap combatMap = Creator.Engine.CombatMap;
                    if (combatMap.PositionStatus[partyPosition] == (byte)CombatSideIndex.Defender)
                    {
                        int neighborPosition = partyPosition - 1;
                        if (neighborPosition == 0)
                        {
                            neighborPosition = HexGeometry.NeighborCount;
                        }

                        if (combatMap.PositionStatus[neighborPosition] == (byte)CombatSideIndex.Attacker)
                        {
                            result = true;
                        }

                        neighborPosition = partyPosition + 1;
                        if (neighborPosition == HexGeometry.NeighborCount + 1)
                        {
                            neighborPosition = 1;
                        }

                        if (combatMap.PositionStatus[neighborPosition] == (byte)CombatSideIndex.Attacker)
                        {
                            result = true;
                        }
                    }
                    else
                    {
                        if (combatMap.PositionStatus[partyPosition] == (byte)CombatSideIndex.Attacker)
                        {
                            emptyCount += 1;
                        }
                    }
                }

                if (emptyCount > 1)
                {
                    return true;
                }
            }
        }
        else
        {
            return true;
        }

        return result;
    }

    // AoWTC.pas:849
    public int UnitSafe(TacticalBattleUnit unit, int x, int y)
    {
        int result;
        if (unit.Troop is not Hero || (_units.Count == 1 && _side == CombatSideIndex.Defender))
        {
            return 0;
        }
        else
        {
            int scaledStrength = TacticalArithmetic.Multiply(unit.GetTargetStrength(), right: 20, procedure: "TCAI.UnitSafe");
            result = TacticalArithmetic.Multiply(scaledStrength, right: unit.HitPoints, procedure: "TCAI.UnitSafe") / unit.Hits;
            if (unit.Troop is Leader)
            {
                result /= 2;
            }

            int distance;
            for (int i = 0, last = _enemies.Count - 1; i <= last; i++)
            {
                int hexY = _enemies[i].UnitHexSprite.HexY;
                distance = HexGeometry.DeltaHexToRadius(x, y, _enemies[i].UnitHexSprite.HexX, hexY);
                if (distance < SafetyDistanceLimit && _enemies[i].GetTargetStrength() > 0)
                {
                    int penalty = TacticalArithmetic.Multiply(_enemies[i].GetTargetStrength(), right: SafetyDistanceLimit - distance, procedure: "TCAI.UnitSafe");
                    TacticalArithmetic.SubtractFrom(ref result, amount: penalty, procedure: "TCAI.UnitSafe");
                }
            }

            for (int i = 0, last = _units.Count - 1; i <= last; i++)
            {
                if (_units[i] != unit)
                {
                    int hexY = _units[i].UnitHexSprite.HexY;
                    distance = HexGeometry.DeltaHexToRadius(x, y, _units[i].UnitHexSprite.HexX, hexY);
                    if (distance < SafetyDistanceLimit && _units[i].GetTargetStrength() > 0)
                    {
                        int bonus = TacticalArithmetic.Multiply(_units[i].GetTargetStrength(), right: SafetyDistanceLimit - distance, procedure: "TCAI.UnitSafe");
                        TacticalArithmetic.AddTo(ref result, amount: bonus, procedure: "TCAI.UnitSafe");
                    }
                }
            }

            for (int i = 0, last = _allies.Count - 1; i <= last; i++)
            {
                int hexY = _allies[i].UnitHexSprite.HexY;
                distance = HexGeometry.DeltaHexToRadius(x, y, _allies[i].UnitHexSprite.HexX, hexY);
                if (distance < SafetyDistanceLimit && _allies[i].GetTargetStrength() > 0)
                {
                    int bonus = TacticalArithmetic.Multiply(_allies[i].GetTargetStrength(), right: SafetyDistanceLimit - distance, procedure: "TCAI.UnitSafe");
                    TacticalArithmetic.AddTo(ref result, amount: bonus, procedure: "TCAI.UnitSafe");
                }
            }
        }

        return result;
    }

    // AoWTC.pas:880
    // The tactical AI passes the wall as Ignore. The original casts that object to TTacticalCombatUnit
    // without a check and compares the reference with the sprite's unit. Ignore is a combat object so the
    // wall reaches the same comparison.
    // Sets the cost of each step of the path and returns the cost of the whole path, -1 for no path, with the value
    // of the terrain and of the free strikes on the way.
    public (int PathCost, int TerrainValue) MakeTerrainPath(CombatMoveControlSettings moveControlSettings, MovePath path, TacticalBattleUnit unit, CombatObject? ignore, bool freeStrikes, bool findWalls, int cost)
    {
        int result = path.Count < 2 ? -1 : 0;
        int terrainValue = 0;

        try
        {
            if (result != -1)
            {
                for (int i = 0, last = path.Count - 1; i <= last; i++)
                {
                    CombatMap combatMap = Creator.Engine.CombatMap;
                    TacticalBattleUnitHexSprite? hexSprite = combatMap.MapContainer.MapLevels[0].Field[path.List[i].Location.X, path.List[i].Location.Y].FindOwnedChild<TacticalBattleUnitHexSprite>(TacticalBattleUnitHexSprite.ClassId);
                    int j;
                    if (freeStrikes && (hexSprite is null || (hexSprite == unit.UnitHexSprite && i - 1 >= 0 && combatMap.MapContainer.MapLevels[0].Field[path.List[i - 1].Location.X, path.List[i - 1].Location.Y].FindOwnedChild(TacticalBattleUnitHexSprite.ClassId) is null)))
                    {
                        j = 1;
                        for (; j <= HexGeometry.NeighborCount; j += 1)
                        {
                            (int x, int y) = HexGeometry.CenterHexNumberToHex(path.List[i].Location.X, path.List[i].Location.Y, hexNumber: j);
                            hexSprite = combatMap.MapContainer.MapLevels[0].Field[x, y].FindOwnedChild<TacticalBattleUnitHexSprite>(TacticalBattleUnitHexSprite.ClassId);
                            if (hexSprite is not null && hexSprite.Unit != ignore && hexSprite.Unit.Side != unit.Side && CombatObject.MeleeDamageTypes(hexSprite.Unit) != DamageTypes.None && !hexSprite.Unit.IsLocked() && hexSprite.Unit.GetAbilityEnabled(AbilityId.Flying) == unit.GetAbilityEnabled(AbilityId.Flying))
                            {
                                int evaluation = TacticalBattleDamageValueToDamageEvaluation(CombatObject.StrikeDamageValue(hexSprite.Unit, target: unit), targetDamageValue: 0, source: hexSprite.Unit, target: unit);
                                int scaledEvaluation = evaluation * 10;
                                TacticalArithmetic.SubtractFrom(ref terrainValue, amount: scaledEvaluation, procedure: "TCAI.MakeTerrainPath");
                            }
                        }
                    }

                    if (i < path.Count - 1)
                    {
                        CityWall? wall;
                        if (combatMap.Combat.CombatData.WallType != 0)
                        {
                            PathStep stepForY = path[i];
                            PathStep stepForX = path[i];
                            wall = combatMap.MapContainer.MapLevels[0].Field[stepForX.Location.X, stepForY.Location.Y].FindOwnedChild<CityWall>(CityWall.ClassId);
                            if (wall is null)
                            {
                                PathStep otherWallStepForY = path[i];
                                PathStep otherWallStepForX = path[i];
                                wall = combatMap.MapContainer.MapLevels[0].Field[otherWallStepForX.Location.X, otherWallStepForY.Location.Y].FindOwnedChild(2_229_510) as CityWall;
                            }
                        }
                        else
                        {
                            wall = null;
                        }

                        PathStep overlayStepForY = path[i];
                        PathStep overlayStepForX = path[i];
                        MapField overlayField = combatMap.MapContainer.MapLevels[0].Field[overlayStepForX.Location.X, overlayStepForY.Location.Y];
                        PathStep terrainStepForY = path[i];
                        PathStep terrainStepForX = path[i];
                        MapField terrainField = combatMap.MapContainer.MapLevels[0].Field[terrainStepForX.Location.X, terrainStepForY.Location.Y];
                        path.List[i] = path.List[i] with { MoveCost = moveControlSettings.MovePointTable.CostOf(terrainField.TerrainNumber, overlayIndex: overlayField.OverlayType.ToOriginal() - MovementTables.FirstOverlay) };
                        if (wall is not null)
                        {
                            // { The wall lookup uses the current path point and the no-overlay column. }
                            if (_side == CombatSideIndex.Attacker && (unit.GetAbilityEnabled(AbilityId.SelfDestruct) || unit.GetAbilityEnabled(AbilityId.WallCrushing)) && i == 0)
                            {
                                PathStep stepForY = path[i];
                                PathStep stepForX = path[i];
                                MapField wallField = combatMap.MapContainer.MapLevels[0].Field[stepForX.Location.X, stepForY.Location.Y];
                                path.List[i] = path.List[i] with { MoveCost = moveControlSettings.MovePointTable.CostOf(wallField.TerrainNumber, overlayIndex: -1 - MovementTables.FirstOverlay) };
                            }
                            else
                            {
                                if ((_side == CombatSideIndex.Attacker || combatMap.Combat.CombatData.WallBreached || _ignoreWalls) && (wall.HitPoints == 0 || (_side == CombatSideIndex.Defender && wall is CityWallDoor) || CrossesWall(combatMap.MoveControl.UnitHexSprite.Unit, terrain: overlayField.TerrainNumber)))
                                {
                                    PathStep stepForY = path[i];
                                    PathStep stepForX = path[i];
                                    MapField crossedField = combatMap.MapContainer.MapLevels[0].Field[stepForX.Location.X, stepForY.Location.Y];
                                    path.List[i] = path.List[i] with { MoveCost = moveControlSettings.MovePointTable.CostOf(crossedField.TerrainNumber, overlayIndex: -1 - MovementTables.FirstOverlay) };
                                }
                                else
                                {
                                    path.List[i] = path.List[i] with { MoveCost = 100 };
                                }
                            }

                            if (findWalls && wall.HitPoints > 0)
                            {
                                bool isNewWall = true;
                                j = 0;
                                while (isNewWall && j < _walls.Count)
                                {
                                    if (_walls[j] == wall)
                                    {
                                        isNewWall = false;
                                    }
                                    else
                                    {
                                        j += 1;
                                    }
                                }

                                if (isNewWall)
                                {
                                    _walls.Add(wall);
                                }
                            }
                        }

                        PathStep unitStepForY = path[i];
                        PathStep unitStepForX = path[i];
                        if (combatMap.MapContainer.MapLevels[0].Field[unitStepForX.Location.X, unitStepForY.Location.Y].FindOwnedChild(TacticalBattleUnitHexSprite.ClassId) is not null)
                        {
                            PathStep stepForY = path[i];
                            PathStep stepForX = path[i];
                            MapField occupiedField = combatMap.MapContainer.MapLevels[0].Field[stepForX.Location.X, stepForY.Location.Y];
                            path.List[i] = path.List[i] with { MoveCost = moveControlSettings.MovePointTable.CostOf(occupiedField.TerrainNumber, overlayIndex: -1 - MovementTables.FirstOverlay) };
                        }
                    }

                    result += path.List[i].MoveCost;
                }
            }
        }
        catch (Exception exception)
        {
            TacticalArithmetic.HandleMessageOnlyCatch(exception, dialogText: () => "Error during Eval Movepath", caption: () => NullTerminatedText($"Error - TCAI {unit.Troop.GetName()}"));
        }

        return (result, terrainValue);
    }

    // AoWTC.pas:952. AoWTCPCK.dpl 0x00414418 calls @IntOver after each imul, so a product
    // that does not fit in 32 bits enters the handler and swaps the order.
    public int ScaleDamageEvaluation(int evaluation, int multiplier, int divider)
    {
        int result = evaluation;
        if (evaluation >= 0)
        {
            try
            {
                if (multiplier != 1)
                {
                    result = TacticalArithmetic.Multiply(result, right: multiplier, procedure: "TCAI.MultDEV");
                }

                if (divider is not 1 and not 0)
                {
                    result /= divider;
                }
            }
            catch
            {
                try
                {
                    if (divider is not 1 and not 0)
                    {
                        result /= divider;
                    }

                    if (multiplier != 1)
                    {
                        result = TacticalArithmetic.Multiply(result, right: multiplier, procedure: "TCAI.MultDEV");
                    }
                }
                catch
                {
                    result = DamageEvaluationLimit;
                }
            }
        }
        else
        {
            try
            {
                if (divider != 1)
                {
                    result = TacticalArithmetic.Multiply(result, right: divider, procedure: "TCAI.MultDEV");
                }

                if (multiplier is not 1 and not 0)
                {
                    result /= multiplier;
                }
            }
            catch
            {
                try
                {
                    if (multiplier is not 1 and not 0)
                    {
                        result /= multiplier;
                    }

                    if (divider != 1)
                    {
                        result = TacticalArithmetic.Multiply(result, right: divider, procedure: "TCAI.MultDEV");
                    }
                }
                catch
                {
                    result = -DamageEvaluationLimit;
                }
            }
        }

        if (result > DamageEvaluationLimit)
        {
            result = DamageEvaluationLimit;
        }

        return result < -DamageEvaluationLimit ? -DamageEvaluationLimit : result;
    }

    // AoWTC.pas:980
    // This evaluation and the ones below take the value of the move so far and return it with their part.
    public int EvalAll(int moveValue, List<TacticalBattleUnit> units, CombatObject ignore, SpellId? spell, TacticalBattleUnit unit)
    {
        for (int i = 0, last = units.Count - 1; i <= last; i++)
        {
            if (units[i] != ignore)
            {
                CombatObject target = units[i];
                Spell combatSpell = Creator.Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(spell))];
                AbilityDamageValues damageValue = combatSpell.GetCombatDamageValues(unit, target);
                if (damageValue.SourceDamage > 0)
                {
                    int evaluation = TacticalBattleDamageValueToDamageEvaluation(damageValue.SourceDamage, targetDamageValue: 0, source: unit, target);
                    if (!combatSpell.ReverseAllTargetDamage)
                    {
                        int hitPoints = target.HitPoints;
                        int hits = target.Hits;
                        evaluation = ScaleDamageEvaluation(evaluation, multiplier: hits, divider: hitPoints);
                    }

                    if (target.Side != _side != combatSpell.ReverseAllTargetDamage)
                    {
                        TacticalArithmetic.AddTo(ref moveValue, amount: evaluation, procedure: "TCAI.EvalAll");
                    }
                    else
                    {
                        TacticalArithmetic.SubtractFrom(ref moveValue, amount: evaluation, procedure: "TCAI.EvalAll");
                    }
                }
            }
        }

        return moveValue;
    }

    // AoWTC.pas:1007
    public int EvalHex(CombatObject? ignore, AbilityId ability, SpellId? spell, int x, int y, int moveValue, bool hitWalls, bool friendly, TacticalBattleUnit unit, object? ignoreWall)
    {
        CombatKind combatKind = CombatKind.Resolve(ability, spell: spell, engine: Creator.Engine);
        AbilityDamageValues damageValue = default;
        TacticalBattleUnitHexSprite? hexSprite = Creator.Engine.CombatMap.MapContainer.MapLevels[0].Field[x, y].FindOwnedChild<TacticalBattleUnitHexSprite>(TacticalBattleUnitHexSprite.ClassId);
        if (hexSprite is not null && hexSprite.Unit != ignore && (friendly || hexSprite.Unit.Side != unit.Side))
        {
            damageValue = ability == AbilityId.SpellCasting
                ? Creator.Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(spell))].GetCombatDamageValues(unit, target: hexSprite.Unit)
                : Creator.Engine.GamePack.AbilityControl[ability].TacticalBattleGetDamageValues(unit, defender: hexSprite.Unit, damageValues: damageValue);

            if (combatKind.IgnoreOwnDamage)
            {
                damageValue = damageValue with { TargetDamage = 0 };
            }

            if (damageValue.SourceDamage > 0)
            {
                bool scaleDamage = combatKind.ScaleCombatHexDamage;
                int evaluation = TacticalBattleDamageValueToDamageEvaluation(damageValue.SourceDamage, targetDamageValue: 0, source: unit, target: hexSprite.Unit);
                if (scaleDamage)
                {
                    int hitPoints = hexSprite.Unit.HitPoints;
                    int hits = hexSprite.Unit.Hits;
                    evaluation = ScaleDamageEvaluation(evaluation, multiplier: hits, divider: hitPoints);
                }

                if (hexSprite.Unit.Side != unit.Side)
                {
                    TacticalArithmetic.AddTo(ref moveValue, amount: evaluation, procedure: "TCAI.EvalHex");
                }
                else
                {
                    TacticalArithmetic.SubtractFrom(ref moveValue, amount: evaluation, procedure: "TCAI.EvalHex");
                }
            }
        }

        if (hitWalls && Creator.Engine.CombatMap.Combat.CombatData.WallType != 0)
        {
            CombatMap combatMap = Creator.Engine.CombatMap;
            CityWall? wall = combatMap.MapContainer.MapLevels[0].Field[x, y].FindOwnedChild<CityWall>(CityWall.ClassId) ?? combatMap.MapContainer.MapLevels[0].Field[x, y].FindOwnedChild(2_229_510) as CityWall;
            if (!combatMap.Combat.CombatData.WallBreached && ignoreWall is not null && wall is not null && (ignore is null or not CombatWall || (ignore is CombatWall && ignoreWall != wall)))
            {
                // The values of the unit on this hex go on into the wall's: an ability keeps the part that it does not set.
                damageValue = ability == AbilityId.SpellCasting
                    ? Creator.Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(spell))].GetCombatDamageValues(unit, target: combatMap.Combat.CombatData.Wall!)
                    : Creator.Engine.GamePack.AbilityControl[ability].TacticalBattleGetDamageValues(unit, defender: combatMap.Combat.CombatData.Wall!, damageValues: damageValue);

                if (combatKind.IgnoreOwnDamage)
                {
                    damageValue = damageValue with { TargetDamage = 0 };
                }

                if (damageValue.SourceDamage > 0)
                {
                    if (unit.Side == CombatSideIndex.Attacker)
                    {
                        int scaledEvaluation = ScaleDamageEvaluation(TacticalBattleDamageValueToDamageEvaluation(damageValue.SourceDamage, targetDamageValue: 0, source: unit, target: Creator.Engine.CombatMap.Combat.CombatData.Wall!), multiplier: TacticalTables.WallMaxHitPoints[wall.WallType - 1], divider: wall.HitPoints);
                        TacticalArithmetic.AddTo(ref moveValue, amount: scaledEvaluation, procedure: "TCAI.EvalHex");
                    }
                    else
                    {
                        int scaledEvaluation = ScaleDamageEvaluation(TacticalBattleDamageValueToDamageEvaluation(damageValue.SourceDamage, targetDamageValue: 0, source: unit, target: Creator.Engine.CombatMap.Combat.CombatData.Wall!), multiplier: TacticalTables.WallMaxHitPoints[wall.WallType - 1], divider: wall.HitPoints);
                        TacticalArithmetic.SubtractFrom(ref moveValue, amount: scaledEvaluation, procedure: "TCAI.EvalHex");
                    }
                }
            }
        }

        return moveValue;
    }

    // AoWTC.pas:1072
    public int EvalArea(int moveValue, CombatObject ignore, AbilityId ability, SpellId? spell, int x, int y, bool hitWalls, bool includeCenter, bool friendly, TacticalBattleUnit unit, object? ignoreWall)
    {
        // Hex number 0 is the centre, and the neighbours run from 1 through HexGeometry.NeighborCount.
        for (int hexNumber = 0; hexNumber <= HexGeometry.NeighborCount; hexNumber++)
        {
            (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(x, y, hexNumber: hexNumber);
            if (includeCenter || unit.UnitHexSprite.HexX != hexX || unit.UnitHexSprite.HexY != hexY)
            {
                moveValue = EvalHex(ignore, ability, spell, hexX, hexY, moveValue, hitWalls, friendly, unit: unit, ignoreWall);
            }
        }

        return moveValue;
    }

    // AoWTC.pas:1084. AoWTCPCK.dpl 0x00414da8. Each checked operation is the arithmetic
    // instruction, then jno, then call @IntOver.
    // Obstacle try: imul 0x00414f88, jno 0x00414f8b, call 0x00414f8d.
    // imul 0x00414f9a, jno 0x00414f9d, call 0x00414f9f.
    // add 0x00414fae, jno 0x00414fb1, call 0x00414fb3. The add writes Total before the call.
    // Obstacle handler: imul 0x00414fe0, jno 0x00414fe3, call 0x00414fe5.
    // imul 0x00414ff2, jno 0x00414ff5, call 0x00414ff7.
    // add 0x00414ffc, jno 0x00414fff, call 0x00415001.
    // Value try: imul 0x0041505c, jno 0x0041505f, call 0x00415061.
    // Value handler: imul 0x0041508f, jno 0x00415092, call 0x00415094.
    // The divides by 100 are plain idiv.
    // PathValue is what the obstacles on the path take away from the value of the move.
    public (int PathValue, int MoveValue) EvalPath(int moveValue, CombatObject ignore, AbilityId ability, SpellId? spell, int sourceX, int sourceY, int targetX, int targetY, bool hitWalls, TacticalBattleUnit unit, object? ignoreWall)
    {
        BattleEffectType effect = CombatKind.Resolve(ability, spell: spell, engine: Creator.Engine).BattleEffect;
        switch (effect)
        {
            case BattleEffectType.Arrow:
            case BattleEffectType.Rock:
            case BattleEffectType.Comet:
            case BattleEffectType.Breath:
            case BattleEffectType.CometBall:
            case BattleEffectType.Ray:
            case BattleEffectType.AltArrow:
                Point3DList path = new();
                List<RangedObstacle> obstacles = [];
                if (effect == BattleEffectType.Breath)
                {
                    TacticalTables.MakeRangedPath(unit.Side, speed: 50, arc: 20, unusedHeight: 50, sourceX.TruncateToInt16(), sourceY.TruncateToInt16(), targetX.TruncateToInt16(), targetY.TruncateToInt16(), 0, 0, includeUnits: false, path: path, obstacles, engine: Creator.Engine);
                }
                else
                {
                    TacticalTables.MakeAbilityPath(unit.Side, ability: ability, spell: spell, sourceX.TruncateToInt16(), sourceY.TruncateToInt16(), targetX.TruncateToInt16(), targetY.TruncateToInt16(), path: path, obstacles, engine: Creator.Engine);
                }

                int total = 0;
                int originalValue = moveValue;
                int chance = PercentBase;
                {
                    for (int i = 0, last = obstacles.Count - 1; i <= last; i++)
                    {
                        // The list of obstacles has no empty slot below its count.
                        RangedObstacle obstacleForY = obstacles[i];
                        Point3D? pointForY = path[obstacleForY.PathIndex];
                        RangedObstacle obstacleForX = obstacles[i];
                        (int x, int y) = HexGeometry.PixelToHex(path[obstacleForX.PathIndex].X, vertical: pointForY.Y);
                        int hexValue = EvalHex(ignore, ability, spell, x, y, moveValue: 0, hitWalls, friendly: true, unit, ignoreWall);
                        try
                        {
                            RangedObstacle chanceObstacle = obstacles[i];
                            int weighted = TacticalArithmetic.Multiply(hexValue, right: chance, procedure: "TCAI.EvalPath") / PercentBase;
                            int term = TacticalArithmetic.Multiply(weighted, right: chanceObstacle.Chance, procedure: "TCAI.EvalPath") / PercentBase;
                            // 0x00414fae stores the wrapped sum in Total, then jno and @IntOver.
                            TacticalArithmetic.AddTo(ref total, amount: term, procedure: "TCAI.EvalPath");
                        }
                        catch
                        {
                            int obstacleChance = obstacles[i].Chance;
                            int weighted = TacticalArithmetic.Multiply(hexValue / PercentBase, right: chance, procedure: "TCAI.EvalPath") / PercentBase;
                            int term = TacticalArithmetic.Multiply(obstacleChance, right: weighted, procedure: "TCAI.EvalPath");
                            TacticalArithmetic.AddTo(ref total, amount: term, procedure: "TCAI.EvalPath");
                        }

                        chance = (PercentBase - obstacles[i].Chance) * chance / PercentBase;
                    }
                }

                try
                {
                    moveValue = TacticalArithmetic.Multiply(moveValue, right: chance, procedure: "TCAI.EvalPath") / PercentBase;
                }
                catch
                {
                    moveValue = TacticalArithmetic.Multiply(moveValue / PercentBase, right: chance, procedure: "TCAI.EvalPath");
                }

                TacticalArithmetic.AddTo(ref moveValue, amount: total, procedure: "TCAI.EvalPath");
                return (TacticalArithmetic.Subtract(originalValue, right: moveValue, procedure: "TCAI.EvalPath"), moveValue);
            case BattleEffectType.None:
            case BattleEffectType.Touch:
            case BattleEffectType.Effect:
            case BattleEffectType.FBExplosion:
            case BattleEffectType.ScreenNESW:
            case BattleEffectType.ScreenNS:
            case BattleEffectType.Chain:
            case BattleEffectType.Swarm:
            case BattleEffectType.ScreenSwarm:
            case BattleEffectType.SFOverlay:
            case BattleEffectType.DamLightning:
            case BattleEffectType.DamFire:
            case BattleEffectType.DamPoison:
            case BattleEffectType.DamMagic:
            case BattleEffectType.DamHoly:
            case BattleEffectType.DamDeath:
            case BattleEffectType.DamCold:
            case BattleEffectType.SacredWrath:
            case BattleEffectType.SWComet:
            case BattleEffectType.Dispel:
            case BattleEffectType.WallSmoke:
            case BattleEffectType.Blood:
            case BattleEffectType.Tremors:
            case BattleEffectType.Geyser:
            case BattleEffectType.GeyserWater:
            case BattleEffectType.HailImpact:
            case BattleEffectType.Cloud:
            case BattleEffectType.CloudPuff:
            case BattleEffectType.HitGround:
            case BattleEffectType.HitWater:
            case BattleEffectType.HighPrayer:
            case BattleEffectType.PrayerGlow:
            case BattleEffectType.Resurrect:
            case BattleEffectType.FrostBeam:
            case BattleEffectType.Frost:
            case BattleEffectType.MindDecay:
            case BattleEffectType.DecayLeg:
            case BattleEffectType.ShockWave:
            case BattleEffectType.DecayComet:
            case BattleEffectType.SacFlame:
            case BattleEffectType.Winds:
            case BattleEffectType.SacFire:
            case BattleEffectType.BreathDam:
            default:
                return (0, moveValue);
        }
    }

    // AoWTC.pas:1130. A failed aim returns 0 before the path score. The original indexed the
    // direction table and faulted, so no compared result depends on that score.
    public (int PathValue, int MoveValue) EvalBreath(int moveValue, CombatObject ignore, AbilityId ability, SpellId? spell, int sourceX, int sourceY, int targetX, int targetY, TacticalBattleUnit unit)
    {
        int hexNumber = HexGeometry.DeltaHexToHexNumber(sourceX, sourceY, targetX, targetY);
        if (TacticalTables.BreathAim(hexNumber) is not int aim)
        {
            return (0, moveValue);
        }

        int hexX = unit.UnitHexSprite.HexX;
        int hexY = unit.UnitHexSprite.HexY;
        (int result, moveValue) = EvalPath(moveValue, ignore, ability, spell, hexX, hexY, targetX, targetY, hitWalls: false, unit, ignoreWall: null);

        for (int i = 0; i < TacticalTables.BreathDirectionEntryCount; i++)
        {
            (int x, int y) = HexGeometry.CenterHexNumberToHex(sourceX, sourceY, hexNumber: TacticalTables.BreathHexNumber[(aim * TacticalTables.BreathDirectionEntryCount) + i - TacticalTables.BreathDirectionEntryCount]);
            int hexValue = EvalHex(ignore, ability, spell, x, y, moveValue: 0, hitWalls: true, friendly: true, unit, ignoreWall: null);
            if (hexValue != 0)
            {
                int unitHexXForPath = unit.UnitHexSprite.HexX;
                int unitHexYForPath = unit.UnitHexSprite.HexY;
                (_, hexValue) = EvalPath(hexValue, ignore, ability, spell, unitHexXForPath, unitHexYForPath, x, y, hitWalls: false, unit, ignoreWall: null);
            }

            TacticalArithmetic.AddTo(ref moveValue, amount: hexValue, procedure: "TCAI.EvalBreath");
            TacticalArithmetic.SubtractFrom(ref result, amount: hexValue, procedure: "TCAI.EvalBreath");
        }

        return (result, moveValue);
    }

    // AoWTC.pas:1149
    public void CheckUnit(int targetX, int targetY, int hits, int hitPoints, CombatMoveControlSettings settings, TacticalBattleUnit unit, CombatObject target, List<CombatAbilityRef> abilities, object? wall)
    {
        MovePath movePath = [];
        MovePath basePath = [];
        MovePath detourPath = [];
        int terrainValue = 0;
        int originalX = targetX;
        int originalY = targetY;
        int unitHexY = unit.UnitHexSprite.HexY;
        int distance = HexGeometry.DeltaHexToRadius(unit.UnitHexSprite.HexX, unitHexY, targetX, targetY);
        int i;
        int pathCost;
        if (unit.MovePoints > 0)
        {
            Creator.Engine.CombatMap.MoveControl.CalculatePath(settings, path: basePath, targetX.TruncateToSByte(), targetY.TruncateToSByte(), mapLevel: 0);
            (pathCost, terrainValue) = MakeTerrainPath(settings, path: basePath, unit, ignore: target, freeStrikes: true, findWalls: target is TacticalBattleUnit && _side == CombatSideIndex.Attacker, cost: 1);
            i = 0;
            int last = basePath.Count - 1;
            for (; i <= last; i += 1)
            {
                _ = movePath.Add(basePath[i]);
            }
        }
        else
        {
            pathCost = distance * 4;
        }

        if (pathCost != -1)
        {
            int safeValue;
            int v;
            int cost = default;
            int bestIndex;
            AbilityId ability;
            SpellId? spell;
            int value;
            bool isAdjacent;
            try
            {
                if (target is CombatUnit && target.Side != unit.Side && CombatObject.MeleeDamageTypes(unit) != DamageTypes.None && (unit.GetAbilityEnabled(AbilityId.Flying) || !target.GetAbilityEnabled(AbilityId.Flying)))
                {
                    ability = AbilityId.Walking;
                    spell = null;
                    MeleeRound round = new(Creator);
                    round.Calculate(unit, defender: target);
                    if (round.GetAttackerDamageValue() > 0)
                    {
                        isAdjacent = movePath.MovePointsToPosition(unit.MovePoints) == 0;
                        unit.CanFlee = false;
                        if (target is CombatWall)
                        {
                            _flee = false;
                        }
                        int scaled = ScaleDamageEvaluation(TacticalBattleDamageValueToDamageEvaluation(targetDamageValue: round.GetDefenderDamageValue(), sourceDamageValue: round.GetAttackerDamageValue(), source: unit, target: target), multiplier: hitPoints, divider: hits);
                        value = TacticalArithmetic.Add(scaled, right: terrainValue, procedure: "TCAI.CheckUnit");
                        if (target.GetTargetStrength() <= 0 && _enemies.Count > 1)
                        {
                            TacticalArithmetic.SubtractFrom(ref value, amount: ZeroStrengthPenalty, procedure: "TCAI.CheckUnit");
                        }

                        cost = (pathCost - unit.MovePoints) * 10;
                        if (cost < 1)
                        {
                            cost = 1;
                        }

                        if (unit.Troop is not Hero)
                        {
                            safeValue = 0;
                        }
                        else
                        {
                            i = -1;
                            bestIndex = movePath.MovePointsToPosition(unit.MovePoints);
                            PathStep stepForY = movePath[bestIndex];
                            safeValue = UnitSafe(unit, movePath[bestIndex].Location.X, stepForY.Location.Y);
                            while (bestIndex < movePath.Count - 1 && safeValue < 0)
                            {
                                PathStep safeStepForY = movePath[bestIndex];
                                safeValue = UnitSafe(unit, movePath[bestIndex].Location.X, safeStepForY.Location.Y);
                                if (safeValue >= 0)
                                {
                                    i = bestIndex;
                                }

                                bestIndex += 1;
                            }

                            if (i > -1)
                            {
                                v = 0;
                                for (; v <= i - 1; v += 1)
                                {
                                    movePath.Delete(0);
                                }
                            }
                        }

                        if (movePath.Count > 1)
                        {
                            if ((safeValue >= 0 || _normalUnits == 0) && isAdjacent)
                            {
                                if (value > 0 || _normalUnits == 0 || unit.Troop is not Hero || _units.Count <= 1)
                                {
                                    TacticalArithmetic.AddTo(ref _heroMoves, amount: 1, procedure: "TCAI.CheckUnit");
                                    int meleeScale = unit.Troop is Hero ? 50 : 100;

                                    CreateMove(BattleAIMoveType.Melee, targetX, targetY, evaluation: ScaleDamageEvaluation(value, multiplier: meleeScale, divider: 1), ability, spell, unit, target);
                                }
                            }
                            else
                            {
                                if (_ignoreWalls || ChargeFromPosition(unit.Position >>> 4))
                                {
                                    if (!((safeValue < 0 && _normalUnits != 0) || unit.MovePoints <= 0 || (movePath.List[movePath.Count - 2].MoveCost > unit.MovePoints && movePath.List[movePath.Count - 2].MoveCost <= 15)))
                                    {
                                        TacticalArithmetic.AddTo(ref _heroMoves, amount: 1, procedure: "TCAI.CheckUnit");
                                        int scaledEvaluation = ScaleDamageEvaluation(multiplier: unit.Moves, evaluation: value, divider: cost);
                                        PathStep stepForY = movePath[0];
                                        CreateMove(BattleAIMoveType.Move, movePath[0].Location.X, stepForY.Location.Y, evaluation: scaledEvaluation, ability, spell, unit, target);
                                    }
                                    else
                                    {
                                        CreateMove(BattleAIMoveType.Fake, targetX, targetY, evaluation: ScaleDamageEvaluation(multiplier: unit.Moves, evaluation: value, divider: cost), ability, spell, unit, target);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                TacticalArithmetic.HandleMessageOnlyCatch(exception, dialogText: () => "Error during Melee Check", caption: () => "Error - TCAI ");
            }

            AbilityDamageValues values = default;
            for (int abilityIndex = 0, last = abilities.Count - 1; abilityIndex <= last; abilityIndex++)
            {
                movePath.Clear();
                i = 0;
                int limit = basePath.Count - 1;
                for (; i <= limit; i += 1)
                {
                    _ = movePath.Add(basePath[i]);
                }

                // Both reads of the list take the reference that the loop counts to.
                ability = abilities[abilityIndex].Ability;
                spell = null;
                targetX = originalX;
                targetY = originalY;
                GamePack gamePack = Creator.Engine.GamePack;
                int range;
                int bestValue;
                int moveValue;
                int pathValue;
                CityWall? cityWall;
                CombatKind combatKind = default;
                if (ability == AbilityId.SpellCasting)
                {
                    try
                    {
                        if (target is not CombatWall || !Creator.Engine.CombatMap.Combat.CombatData.WallBreached)
                        {
                            spell = abilities[abilityIndex].Spell;
                            combatKind = CombatKind.Resolve(ability, spell: spell, engine: Creator.Engine);
                            // AoWTC.pas:1234-1237 (int19h/aow#1). The AoWTCPCK.dpl jump table at 0x00415A09 includes Geyser and Cloud, not Blood and HailImpact.
                            switch (combatKind.BattleEffect)
                            {
                                case BattleEffectType.Arrow:
                                case BattleEffectType.Rock:
                                case BattleEffectType.Comet:
                                case BattleEffectType.Breath:
                                case BattleEffectType.CometBall:
                                case BattleEffectType.Effect:
                                case BattleEffectType.ScreenNESW:
                                case BattleEffectType.ScreenNS:
                                case BattleEffectType.Ray:
                                case BattleEffectType.Chain:
                                case BattleEffectType.Swarm:
                                case BattleEffectType.ScreenSwarm:
                                case BattleEffectType.SacredWrath:
                                case BattleEffectType.SWComet:
                                case BattleEffectType.Dispel:
                                case BattleEffectType.AltArrow:
                                case BattleEffectType.Tremors:
                                case BattleEffectType.Geyser:
                                case BattleEffectType.Cloud:
                                case BattleEffectType.HighPrayer:
                                case BattleEffectType.MindDecay:
                                case BattleEffectType.ShockWave:
                                case BattleEffectType.SacFlame:
                                case BattleEffectType.Winds:
                                    SpellCombatInfo spellInfo = gamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(spell))].GetCombatInfo(unit.Troop);
                                    values = gamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(spell))].GetCombatDamageValues(unit, target);
                                    if (values.SourceDamage > 0)
                                    {
                                        unit.CanFlee = false;
                                        if (target is CombatWall)
                                        {
                                            _flee = false;
                                        }

                                        pathValue = 0;
                                        range = combatKind.AICombatRange ?? spellInfo.Range;

                                        if (range == -1)
                                        {
                                            range = 100;
                                        }

                                        value = combatKind.ScaleCombatDamage
                                            ? ScaleDamageEvaluation(TacticalBattleDamageValueToDamageEvaluation(values.SourceDamage, targetDamageValue: 0, source: unit, target), multiplier: hitPoints, divider: hits)
                                            : TacticalBattleDamageValueToDamageEvaluation(values.SourceDamage, targetDamageValue: 0, source: unit, target);
                                        if (target.GetTargetStrength() <= 0 && _enemies.Count > 1)
                                        {
                                            value -= ZeroStrengthPenalty;
                                        }

                                        if (unit.MovePoints > 0)
                                        {
                                            i = movePath.MovePointsToPosition(unit.MovePoints);
                                            PathStep reachedStepForY = movePath[i];
                                            int reachedDistance = HexGeometry.DeltaHexToRadius(movePath[i].Location.X, reachedStepForY.Location.Y, targetX, targetY);
                                            moveValue = reachedDistance;
                                            if (reachedDistance <= range || distance <= range)
                                            {
                                                cost = value;
                                                if (distance <= range)
                                                {
                                                    int hexX;
                                                    int hexY;
                                                    switch (combatKind.CombatTargetEvaluation)
                                                    {
                                                        case CombatTargetEvaluation.Fireball:
                                                            int unitHexXForPath = unit.UnitHexSprite.HexX;
                                                            int unitHexYForPath = unit.UnitHexSprite.HexY;
                                                            (pathValue, value) = EvalPath(value, ignore: target, ability, spell, unitHexXForPath, unitHexYForPath, targetX, targetY, hitWalls: true, unit: unit, ignoreWall: wall);
                                                            value = EvalArea(value, ignore: target, ability, spell, targetX, targetY, hitWalls: true, includeCenter: true, friendly: true, unit, ignoreWall: wall);
                                                            bestIndex = targetX;
                                                            bestValue = targetY;
                                                            {
                                                                i = 1;
                                                                for (; i <= HexGeometry.NeighborCount; i += 1)
                                                                {
                                                                    (hexX, hexY) = HexGeometry.CenterHexNumberToHex(targetX, targetY, hexNumber: i);
                                                                    int hexY2 = unit.UnitHexSprite.HexY;
                                                                    if (HexGeometry.DeltaHexToRadius(unit.UnitHexSprite.HexX, hexY2, hexX, hexY) <= range)
                                                                    {
                                                                        moveValue = cost;
                                                                        int unitHexXForRing = unit.UnitHexSprite.HexX;
                                                                        int hexY3 = unit.UnitHexSprite.HexY;
                                                                        (v, moveValue) = EvalPath(moveValue, ignore: target, ability, spell, unitHexXForRing, hexY3, hexX, hexY, hitWalls: true, unit: unit, ignoreWall: wall);
                                                                        moveValue = EvalArea(moveValue, ignore: target, ability, spell, hexX, hexY, hitWalls: true, includeCenter: true, friendly: true, unit, ignoreWall: wall);
                                                                        if (moveValue > value)
                                                                        {
                                                                            value = moveValue;
                                                                            pathValue = v;
                                                                            bestIndex = hexX;
                                                                            bestValue = hexY;
                                                                        }
                                                                    }
                                                                }
                                                            }

                                                            targetX = bestIndex;
                                                            targetY = bestValue;
                                                            break;
                                                        case CombatTargetEvaluation.ShockWave:
                                                            value = 0;
                                                            cost = 0;
                                                            {
                                                                int shockWaveLastHexNumber = HexGeometry.RadiusToHexNumber(3) - 1;
                                                                i = 1;
                                                                for (; i <= shockWaveLastHexNumber; i += 1)
                                                                {
                                                                    int hexY2 = unit.UnitHexSprite.HexY;
                                                                    (hexX, hexY) = HexGeometry.CenterHexNumberToHex(unit.UnitHexSprite.HexX, hexY2, hexNumber: i);
                                                                    value = EvalHex(null, ability, spell, hexX, hexY, moveValue: value, hitWalls: true, friendly: true, unit: unit, ignoreWall: wall);
                                                                }
                                                            }

                                                            break;
                                                        case CombatTargetEvaluation.SacrificialFlame:
                                                            value = EvalHex(target, ability, spell, unit.UnitHexSprite.HexX, unit.UnitHexSprite.HexY, moveValue: value, hitWalls: true, friendly: true, unit: unit, ignoreWall: wall);
                                                            {
                                                                int sacrificialFlameTargetAreaLastHexNumber = HexGeometry.RadiusToHexNumber(2) - 1;
                                                                i = 0;
                                                                for (; i <= sacrificialFlameTargetAreaLastHexNumber; i += 1)
                                                                {
                                                                    (hexX, hexY) = HexGeometry.CenterHexNumberToHex(targetX, targetY, hexNumber: i);
                                                                    value = EvalHex(target, ability, spell, hexX, hexY, moveValue: value, hitWalls: true, friendly: true, unit: unit, ignoreWall: wall);
                                                                }
                                                            }

                                                            bestIndex = targetX;
                                                            bestValue = targetY;
                                                            {
                                                                int sacrificialFlameCandidateAreaLastHexNumber = HexGeometry.RadiusToHexNumber(2) - 1;
                                                                i = 1;
                                                                for (; i <= sacrificialFlameCandidateAreaLastHexNumber; i += 1)
                                                                {
                                                                    (hexX, hexY) = HexGeometry.CenterHexNumberToHex(targetX, targetY, hexNumber: i);
                                                                    int hexY2 = unit.UnitHexSprite.HexY;
                                                                    if (HexGeometry.DeltaHexToRadius(unit.UnitHexSprite.HexX, hexY2, hexX, hexY) <= range)
                                                                    {
                                                                        moveValue = cost;
                                                                        moveValue = EvalHex(target, ability, spell, unit.UnitHexSprite.HexX, unit.UnitHexSprite.HexY, moveValue: moveValue, hitWalls: true, friendly: true, unit: unit, ignoreWall: wall);
                                                                        int sacrificialFlameCandidateTargetAreaLastHexNumber = HexGeometry.RadiusToHexNumber(2) - 1;
                                                                        v = 0;
                                                                        for (; v <= sacrificialFlameCandidateTargetAreaLastHexNumber; v += 1)
                                                                        {
                                                                            (int x, int y) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: v);
                                                                            moveValue = EvalHex(target, ability, spell, x, y, moveValue: moveValue, hitWalls: true, friendly: true, unit: unit, ignoreWall: wall);
                                                                        }

                                                                        if (moveValue > value)
                                                                        {
                                                                            value = moveValue;
                                                                            bestIndex = hexX;
                                                                            bestValue = hexY;
                                                                        }
                                                                    }
                                                                }
                                                            }

                                                            targetX = bestIndex;
                                                            targetY = bestValue;
                                                            break;
                                                        case CombatTargetEvaluation.DirectPath:
                                                            int hexX2 = unit.UnitHexSprite.HexX;
                                                            int hexY4 = unit.UnitHexSprite.HexY;
                                                            (pathValue, value) = EvalPath(value, ignore: target, ability, spell, hexX2, hexY4, targetX, targetY, hitWalls: false, unit: unit, ignoreWall: wall);
                                                            break;
                                                        case CombatTargetEvaluation.BestAreaWithWalls:
                                                            value = EvalArea(value, ignore: target, ability, spell, targetX, targetY, hitWalls: true, includeCenter: true, friendly: true, unit, ignoreWall: wall);
                                                            bestIndex = targetX;
                                                            bestValue = targetY;
                                                            {
                                                                i = 1;
                                                                for (; i <= HexGeometry.NeighborCount; i += 1)
                                                                {
                                                                    (hexX, hexY) = HexGeometry.CenterHexNumberToHex(targetX, targetY, hexNumber: i);
                                                                    int hexY2 = unit.UnitHexSprite.HexY;
                                                                    if (HexGeometry.DeltaHexToRadius(unit.UnitHexSprite.HexX, hexY2, hexX, hexY) <= range)
                                                                    {
                                                                        moveValue = cost;
                                                                        moveValue = EvalArea(moveValue, ignore: target, ability, spell, hexX, hexY, hitWalls: true, includeCenter: true, friendly: true, unit, ignoreWall: wall);
                                                                        if (moveValue > value)
                                                                        {
                                                                            value = moveValue;
                                                                            bestIndex = hexX;
                                                                            bestValue = hexY;
                                                                        }
                                                                    }
                                                                }
                                                            }

                                                            targetX = bestIndex;
                                                            targetY = bestValue;
                                                            break;
                                                        case CombatTargetEvaluation.BestArea:
                                                            value = EvalArea(value, ignore: target, ability, spell, targetX, targetY, hitWalls: false, includeCenter: true, friendly: true, unit, ignoreWall: wall);
                                                            bestIndex = targetX;
                                                            bestValue = targetY;
                                                            {
                                                                i = 1;
                                                                for (; i <= HexGeometry.NeighborCount; i += 1)
                                                                {
                                                                    (hexX, hexY) = HexGeometry.CenterHexNumberToHex(targetX, targetY, hexNumber: i);
                                                                    int hexY2 = unit.UnitHexSprite.HexY;
                                                                    if (HexGeometry.DeltaHexToRadius(unit.UnitHexSprite.HexX, hexY2, hexX, hexY) <= range)
                                                                    {
                                                                        moveValue = cost;
                                                                        moveValue = EvalArea(moveValue, ignore: target, ability, spell, hexX, hexY, hitWalls: false, includeCenter: true, friendly: true, unit, ignoreWall: wall);
                                                                        if (moveValue > value)
                                                                        {
                                                                            value = moveValue;
                                                                            bestIndex = hexX;
                                                                            bestValue = hexY;
                                                                        }
                                                                    }
                                                                }
                                                            }

                                                            targetX = bestIndex;
                                                            targetY = bestValue;
                                                            break;
                                                        case CombatTargetEvaluation.BestEnemyArea:
                                                            value = EvalArea(value, ignore: target, ability, spell, targetX, targetY, hitWalls: false, includeCenter: false, friendly: false, unit, ignoreWall: wall);
                                                            bestIndex = targetX;
                                                            bestValue = targetY;
                                                            {
                                                                i = 1;
                                                                for (; i <= HexGeometry.NeighborCount; i += 1)
                                                                {
                                                                    (hexX, hexY) = HexGeometry.CenterHexNumberToHex(targetX, targetY, hexNumber: i);
                                                                    int hexY2 = unit.UnitHexSprite.HexY;
                                                                    if (HexGeometry.DeltaHexToRadius(unit.UnitHexSprite.HexX, hexY2, hexX, hexY) <= range)
                                                                    {
                                                                        moveValue = cost;
                                                                        moveValue = EvalArea(moveValue, ignore: target, ability, spell, hexX, hexY, hitWalls: false, includeCenter: false, friendly: false, unit, ignoreWall: wall);
                                                                        if (moveValue > value)
                                                                        {
                                                                            value = moveValue;
                                                                            bestIndex = hexX;
                                                                            bestValue = hexY;
                                                                        }
                                                                    }
                                                                }
                                                            }

                                                            targetX = bestIndex;
                                                            targetY = bestValue;
                                                            break;
                                                        case CombatTargetEvaluation.Tremors:
                                                            if (_side == CombatSideIndex.Defender && Creator.Engine.CombatMap.Combat.CombatData.WallType != 0)
                                                            {
                                                                value = -9_999;
                                                            }
                                                            else
                                                            {
                                                                value = EvalAll(value, units: _enemies, ignore: target, spell, unit: unit);
                                                                value = EvalAll(value, units: _allies, ignore: target, spell, unit: unit);
                                                                value = EvalAll(value, units: _units, ignore: target, spell, unit: unit);
                                                            }

                                                            break;
                                                        case CombatTargetEvaluation.AllSides:
                                                            value = EvalAll(value, units: _enemies, ignore: target, spell, unit: unit);
                                                            value = EvalAll(value, units: _allies, ignore: target, spell, unit: unit);
                                                            value = EvalAll(value, units: _units, ignore: target, spell, unit: unit);
                                                            break;
                                                        case CombatTargetEvaluation.AllUnits:
                                                            value = EvalAll(value, units: _units, ignore: target, spell, unit: unit);
                                                            break;
                                                        case CombatTargetEvaluation.AllEnemies:
                                                            value = EvalAll(value, units: _enemies, ignore: target, spell, unit: unit);
                                                            break;
                                                        case CombatTargetEvaluation.Breath:
                                                            int hexX3 = unit.UnitHexSprite.HexX;
                                                            int hexY5 = unit.UnitHexSprite.HexY;
                                                            (pathValue, value) = EvalBreath(value, ignore: target, ability, spell, hexX3, hexY5, targetX, targetY, unit: unit);
                                                            break;
                                                        case CombatTargetEvaluation.None:
                                                        case CombatTargetEvaluation.WallPath:
                                                        case CombatTargetEvaluation.SelfDestructArea:
                                                        case CombatTargetEvaluation.RoundAttackArea:
                                                        default:
                                                            break;
                                                    }
                                                }
                                            }

                                            if (moveValue <= range && (pathValue > 0 || value > 0))
                                            {
                                                if (pathValue != 0 && value < cost)
                                                {
                                                    bestIndex = 0;
                                                    bestValue = value;
                                                    moveValue = cost;
                                                    i = movePath.Count - 2;
                                                    while (i >= 1)
                                                    {
                                                        PathStep stepForY = movePath[i];
                                                        PathStep stepForX = movePath[i];
                                                        CombatMap combatMap = Creator.Engine.CombatMap;
                                                        cityWall = combatMap.MapContainer.MapLevels[0].Field[stepForX.Location.X, stepForY.Location.Y].FindOwnedChild<CityWall>(CityWall.ClassId);
                                                        if (cityWall is null && _side == CombatSideIndex.Attacker)
                                                        {
                                                            PathStep otherWallStepForY = movePath[i];
                                                            PathStep otherWallStepForX = movePath[i];
                                                            cityWall = combatMap.MapContainer.MapLevels[0].Field[otherWallStepForX.Location.X, otherWallStepForY.Location.Y].FindOwnedChild(2_229_510) as CityWall;
                                                        }

                                                        if (!(cityWall is null || cityWall.HitPoints <= 0 || CrossesWall(unit, terrain: combatMap.MapContainer.MapLevels[0].Field[stepForX.Location.X, stepForY.Location.Y].TerrainNumber)))
                                                        {
                                                            i = 1;
                                                        }
                                                        else
                                                        {
                                                            PathStep rangeStepForY = movePath[i];
                                                            PathStep rangeStepForX = movePath[i];
                                                            PathStep startStepForY = movePath[0];
                                                            if (HexGeometry.DeltaHexToRadius(movePath[0].Location.X, startStepForY.Location.Y, rangeStepForX.Location.X, rangeStepForY.Location.Y) <= range)
                                                            {
                                                                PathStep shotStepForX = movePath[i];
                                                                PathStep shotStepForY = movePath[i];
                                                                (v, _) = EvalPath(cost, ignore: target, ability, spell, shotStepForX.Location.X, shotStepForY.Location.Y, targetX, targetY, hitWalls: combatKind.ShotHitsWalls, unit: unit, ignoreWall: wall);
                                                                cost = moveValue;
                                                                if (v < pathValue)
                                                                {
                                                                    int summed = TacticalArithmetic.Add(bestValue, right: pathValue, procedure: "TCAI.CheckUnit");
                                                                    bestValue = TacticalArithmetic.Subtract(summed, right: v, procedure: "TCAI.CheckUnit");
                                                                    pathValue = v;
                                                                    bestIndex = i;
                                                                }
                                                            }
                                                        }

                                                        i -= 1;
                                                    }

                                                    if (bestIndex > 0)
                                                    {
                                                        detourPath.Clear();
                                                        i = bestIndex;
                                                        int lastStepIndex = movePath.Count - 1;
                                                        for (; i <= lastStepIndex; i += 1)
                                                        {
                                                            _ = detourPath.Add(movePath[i]);
                                                        }

                                                        (pathCost, terrainValue) = MakeTerrainPath(settings, path: detourPath, unit, ignore: target, freeStrikes: true, findWalls: false, cost: 1);
                                                        TacticalArithmetic.AddTo(ref pathValue, amount: bestValue, procedure: "TCAI.CheckUnit");
                                                        pathCost = movePath.PositionToMovePoints(0);
                                                    }
                                                }

                                                bestIndex = 0;
                                                i = 1;
                                                int lastInnerIndex = movePath.Count - 2;
                                                for (; i <= lastInnerIndex; i += 1)
                                                {
                                                    PathStep stepForY = movePath[i];
                                                    if (HexGeometry.DeltaHexToRadius(targetX, targetY, movePath[i].Location.X, stepForY.Location.Y) <= range && movePath.PositionToMovePoints(i) <= unit.MovePoints)
                                                    {
                                                        cost = ClearShotProbeValue;
                                                        PathStep shotStepForX = movePath[i];
                                                        PathStep shotStepForY = movePath[i];
                                                        (v, cost) = EvalPath(cost, ignore: target, ability, spell, shotStepForX.Location.X, shotStepForY.Location.Y, targetX, targetY, hitWalls: combatKind.ShotHitsWalls, unit: unit, ignoreWall: wall);
                                                        if (v == 0 && cost == ClearShotProbeValue)
                                                        {
                                                            bestIndex = i;
                                                        }
                                                    }
                                                }

                                                if (bestIndex > 0)
                                                {
                                                    i = 0;
                                                    for (; i <= bestIndex - 1; i += 1)
                                                    {
                                                        movePath.Delete(0);
                                                    }
                                                }

                                                pathCost = movePath.PositionToMovePoints(0);
                                            }

                                            // { Keep move selection inside the positive movement guard. }
                                            cost = (pathCost - unit.MovePoints - (range * 4)) * 10;
                                            if (cost < 1)
                                            {
                                                cost = 1;
                                            }

                                            if (unit.Troop is not Hero)
                                            {
                                                safeValue = 0;
                                            }
                                            else
                                            {
                                                i = -1;
                                                bestIndex = movePath.MovePointsToPosition(unit.MovePoints);
                                                PathStep stepForY = movePath[bestIndex];
                                                safeValue = UnitSafe(unit, movePath[bestIndex].Location.X, stepForY.Location.Y);
                                                while (bestIndex < movePath.Count - 1 && safeValue < 0)
                                                {
                                                    PathStep safeStepForY = movePath[bestIndex];
                                                    safeValue = UnitSafe(unit, movePath[bestIndex].Location.X, safeStepForY.Location.Y);
                                                    if (safeValue >= 0)
                                                    {
                                                        i = bestIndex;
                                                    }

                                                    bestIndex += 1;
                                                }

                                                if (i > -1)
                                                {
                                                    v = 0;
                                                    for (; v <= i - 1; v += 1)
                                                    {
                                                        movePath.Delete(0);
                                                    }
                                                }
                                            }

                                            if ((pathValue == 0 || value != 0) && distance <= range && unit.Moves == unit.MovePoints)
                                            {
                                                TacticalArithmetic.AddTo(ref _heroMoves, amount: 1, procedure: "TCAI.CheckUnit");
                                                int summedValue = TacticalArithmetic.Add(value, right: pathValue, procedure: "TCAI.CheckUnit");
                                                i = TacticalArithmetic.Abs(summedValue);
                                                if (i < 1)
                                                {
                                                    i = 1;
                                                }

                                                int valueProduct = TacticalArithmetic.Multiply(value, right: 100, procedure: "TCAI.CheckUnit");
                                                CreateMove(BattleAIMoveType.Ranged, targetX, targetY, evaluation: ScaleDamageEvaluation(value, multiplier: valueProduct / i, divider: 1), ability, spell, unit, target);
                                                NoteSiegeShooter(unit, target, shotValue: value, isApproach: false);
                                                if (pathValue > 0 && unit.MovePoints > 0 && detourPath.Count > 1)
                                                {
                                                    if (!(detourPath.List[detourPath.Count - 2].MoveCost > unit.MovePoints && detourPath.List[detourPath.Count - 2].MoveCost <= 15))
                                                    {
                                                        TacticalArithmetic.AddTo(ref _heroMoves, amount: 1, procedure: "TCAI.CheckUnit");
                                                        int pathProduct = TacticalArithmetic.Multiply(100, right: pathValue, procedure: "TCAI.CheckUnit");
                                                        int pathAndTerrain = TacticalArithmetic.Add(pathValue, right: terrainValue, procedure: "TCAI.CheckUnit");
                                                        int scaledEvaluation = ScaleDamageEvaluation(pathAndTerrain, multiplier: pathProduct / i, divider: 1);
                                                        PathStep detourStep = detourPath[0];
                                                        CreateMove(BattleAIMoveType.MoveRanged, detourPath[0].Location.X, detourStep.Location.Y, evaluation: scaledEvaluation, ability, spell, unit, target);
                                                    }
                                                }
                                            }
                                            else
                                            {
                                                if (movePath.Count > 1 && (_ignoreWalls || ChargeFromPosition(unit.Position >>> 4)))
                                                {
                                                    if (!((safeValue < 0 && _normalUnits != 0) || unit.MovePoints <= 0 || movePath.Count <= 1 || (movePath.List[movePath.Count - 2].MoveCost > unit.MovePoints && movePath.List[movePath.Count - 2].MoveCost <= 15)))
                                                    {
                                                        int pathAndTerrain = TacticalArithmetic.Add(pathValue, right: terrainValue, procedure: "TCAI.CheckUnit");
                                                        int pathTerrainAndValue = TacticalArithmetic.Add(pathAndTerrain, right: value, procedure: "TCAI.CheckUnit");
                                                        int scaledEvaluation = ScaleDamageEvaluation(multiplier: unit.Moves, evaluation: pathTerrainAndValue, divider: cost);
                                                        PathStep stepForY = movePath[0];
                                                        CreateMove(BattleAIMoveType.MoveRanged, movePath[0].Location.X, stepForY.Location.Y, evaluation: scaledEvaluation, ability, spell, unit, target);
                                                        NoteSiegeShooter(unit, target, shotValue: value, isApproach: true);
                                                    }
                                                    else
                                                    {
                                                        int scaledPath = ScaleDamageEvaluation(pathValue, multiplier: 100, divider: 1);
                                                        int scaledAndTerrain = TacticalArithmetic.Add(scaledPath, right: terrainValue, procedure: "TCAI.CheckUnit");
                                                        int scaledTerrainAndValue = TacticalArithmetic.Add(scaledAndTerrain, right: value, procedure: "TCAI.CheckUnit");
                                                        CreateMove(BattleAIMoveType.Fake, targetX, targetY, evaluation: ScaleDamageEvaluation(multiplier: unit.Moves, evaluation: scaledTerrainAndValue, divider: cost), ability, spell, unit, target);
                                                    }
                                                }
                                            }
                                        }
                                    }

                                    break;
                                case BattleEffectType.None:
                                case BattleEffectType.Touch:
                                case BattleEffectType.FBExplosion:
                                case BattleEffectType.SFOverlay:
                                case BattleEffectType.DamLightning:
                                case BattleEffectType.DamFire:
                                case BattleEffectType.DamPoison:
                                case BattleEffectType.DamMagic:
                                case BattleEffectType.DamHoly:
                                case BattleEffectType.DamDeath:
                                case BattleEffectType.DamCold:
                                case BattleEffectType.WallSmoke:
                                case BattleEffectType.Blood:
                                case BattleEffectType.GeyserWater:
                                case BattleEffectType.HailImpact:
                                case BattleEffectType.CloudPuff:
                                case BattleEffectType.HitGround:
                                case BattleEffectType.HitWater:
                                case BattleEffectType.PrayerGlow:
                                case BattleEffectType.Resurrect:
                                case BattleEffectType.FrostBeam:
                                case BattleEffectType.Frost:
                                case BattleEffectType.DecayLeg:
                                case BattleEffectType.DecayComet:
                                case BattleEffectType.SacFire:
                                case BattleEffectType.BreathDam:
                                default:
                                    break;
                            }
                        }
                    }
                    catch (Exception exception)
                    {
                        TacticalArithmetic.HandleMessageOnlyCatch(exception, dialogText: () => "Error during Spell Check", caption: () => NullTerminatedText($"Error - TCAI {ability.Value.ToString(CultureInfo.InvariantCulture)} {SpellIdExtensions.ToOriginal(spell).ToString(CultureInfo.InvariantCulture)}"));
                    }
                }
                else
                {
                    combatKind = CombatKind.Resolve(ability, spell: null, engine: Creator.Engine);
                    switch (combatKind.BattleEffect)
                    {
                        case BattleEffectType.Touch:
                            if (target is CombatWall || (target is CombatUnit && Creator.Engine.GamePack.AbilityControl.GetAbility<TouchAbility>(ability).CanTouch(unit, target)))
                            {
                                try
                                {
                                    values = Creator.Engine.GamePack.AbilityControl[ability].TacticalBattleGetDamageValues(unit, defender: target, damageValues: values);
                                    if (values.SourceDamage > 0)
                                    {
                                        isAdjacent = movePath.MovePointsToPosition(unit.MovePoints) == 0;
                                        unit.CanFlee = false;
                                        if (target is CombatWall)
                                        {
                                            _flee = false;
                                        }

                                        if (combatKind.IgnoreOwnDamage)
                                        {
                                            values = values with { TargetDamage = 0 };
                                        }

                                        int scaledTouch = ScaleDamageEvaluation(TacticalBattleDamageValueToDamageEvaluation(values.SourceDamage, targetDamageValue: values.TargetDamage, source: unit, target), multiplier: hitPoints, divider: hits);
                                        _ = TacticalArithmetic.Add(scaledTouch, right: terrainValue, procedure: "TCAI.CheckUnit");
                                        value = combatKind.ScaleCombatDamage
                                            ? ScaleDamageEvaluation(TacticalBattleDamageValueToDamageEvaluation(values.SourceDamage, targetDamageValue: 0, source: unit, target), multiplier: hitPoints, divider: hits)
                                            : TacticalBattleDamageValueToDamageEvaluation(values.SourceDamage, targetDamageValue: 0, source: unit, target);
                                        int aiValueWithoutMelee = combatKind.AIValueFactorWithoutMelee;
                                        if (aiValueWithoutMelee != 1 && CombatObject.MeleeDamageTypes(unit) == DamageTypes.None)
                                        {
                                            value = ScaleDamageEvaluation(value, multiplier: aiValueWithoutMelee, divider: 1);
                                        }

                                        if (target.GetTargetStrength() <= 0 && _enemies.Count > 1)
                                        {
                                            value -= ZeroStrengthPenalty;
                                        }

                                        if (unit.MovePoints > 0 && movePath.MovePointsToPosition(unit.MovePoints) == 0)
                                        {
                                            switch (combatKind.CombatTargetEvaluation)
                                            {
                                                case CombatTargetEvaluation.SelfDestructArea:
                                                    value = EvalArea(value, ignore: target, ability, spell, movePath.List[1].Location.X, movePath.List[1].Location.Y, hitWalls: true, includeCenter: false, friendly: true, unit, ignoreWall: wall);
                                                    break;
                                                case CombatTargetEvaluation.RoundAttackArea:
                                                    value = EvalArea(value, ignore: target, ability, spell, movePath.List[1].Location.X, movePath.List[1].Location.Y, hitWalls: false, includeCenter: false, friendly: true, unit, ignoreWall: wall);
                                                    break;
                                                case CombatTargetEvaluation.None:
                                                case CombatTargetEvaluation.Fireball:
                                                case CombatTargetEvaluation.ShockWave:
                                                case CombatTargetEvaluation.SacrificialFlame:
                                                case CombatTargetEvaluation.DirectPath:
                                                case CombatTargetEvaluation.BestAreaWithWalls:
                                                case CombatTargetEvaluation.BestArea:
                                                case CombatTargetEvaluation.BestEnemyArea:
                                                case CombatTargetEvaluation.Tremors:
                                                case CombatTargetEvaluation.AllSides:
                                                case CombatTargetEvaluation.AllUnits:
                                                case CombatTargetEvaluation.AllEnemies:
                                                case CombatTargetEvaluation.Breath:
                                                case CombatTargetEvaluation.WallPath:
                                                default:
                                                    break;
                                            }
                                        }

                                        cost = (pathCost - unit.MovePoints) * 10;
                                        if (cost < 1)
                                        {
                                            cost = 1;
                                        }

                                        if (unit.Troop is not Hero)
                                        {
                                            safeValue = 0;
                                        }
                                        else
                                        {
                                            i = -1;
                                            bestIndex = movePath.MovePointsToPosition(unit.MovePoints);
                                            PathStep stepForY = movePath[bestIndex];
                                            safeValue = UnitSafe(unit, movePath[bestIndex].Location.X, stepForY.Location.Y);
                                            while (bestIndex < movePath.Count - 1 && safeValue < 0)
                                            {
                                                PathStep safeStepForY = movePath[bestIndex];
                                                safeValue = UnitSafe(unit, movePath[bestIndex].Location.X, safeStepForY.Location.Y);
                                                if (safeValue >= 0)
                                                {
                                                    i = bestIndex;
                                                }

                                                bestIndex += 1;
                                            }

                                            if (i > -1)
                                            {
                                                v = 0;
                                                for (; v <= i - 1; v += 1)
                                                {
                                                    movePath.Delete(0);
                                                }
                                            }
                                        }

                                        if (movePath.Count > 1)
                                        {
                                            if ((safeValue >= 0 || _normalUnits == 0) && isAdjacent)
                                            {
                                                TacticalArithmetic.AddTo(ref _heroMoves, amount: 1, procedure: "TCAI.CheckUnit");
                                                i = unit.Troop is Hero
                                                    ? 1
: target is CombatWall && Creator.Engine.CombatMap.Combat.CombatData.WallBreached && Creator.Engine.CombatMap.Round > 1
                                                        ? 10
                                                        : 100;

                                                CreateMove(BattleAIMoveType.Touch, targetX, targetY, evaluation: ScaleDamageEvaluation(value, multiplier: i, divider: 1), ability, spell, unit, target);
                                            }
                                            else
                                            {
                                                if (_ignoreWalls || ChargeFromPosition(unit.Position >>> 4))
                                                {
                                                    if (!((safeValue < 0 && _normalUnits != 0) || unit.MovePoints <= 0 || (movePath.List[movePath.Count - 2].MoveCost > unit.MovePoints && movePath.List[movePath.Count - 2].MoveCost <= 15)))
                                                    {
                                                        TacticalArithmetic.AddTo(ref _heroMoves, amount: 1, procedure: "TCAI.CheckUnit");
                                                        int scaledEvaluation = ScaleDamageEvaluation(multiplier: unit.Moves, evaluation: value, divider: cost);
                                                        PathStep stepForY = movePath[0];
                                                        CreateMove(BattleAIMoveType.Move, movePath[0].Location.X, stepForY.Location.Y, evaluation: scaledEvaluation, ability, spell, unit, target);
                                                    }
                                                    else
                                                    {
                                                        CreateMove(BattleAIMoveType.Fake, targetX, targetY, evaluation: ScaleDamageEvaluation(multiplier: unit.Moves, evaluation: value, divider: cost), ability, spell, unit, target);
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                                catch (Exception exception)
                                {
                                    TacticalArithmetic.HandleMessageOnlyCatch(exception, dialogText: () => "Error during Touch Check", caption: () => NullTerminatedText($"Error - TCAI {ability.Value.ToString(CultureInfo.InvariantCulture)} {SpellIdExtensions.ToOriginal(spell).ToString(CultureInfo.InvariantCulture)}"));
                                }
                            }

                            break;
                        // AoWTC.pas:1457,1509-1511 (int19h/aow#2). The AoWTCPCK.dpl jump table at 0x00416DC2 includes Geyser and Cloud, not Blood and HailImpact.
                        case BattleEffectType.Arrow:
                        case BattleEffectType.Rock:
                        case BattleEffectType.Comet:
                        case BattleEffectType.Breath:
                        case BattleEffectType.CometBall:
                        case BattleEffectType.Effect:
                        case BattleEffectType.ScreenNESW:
                        case BattleEffectType.ScreenNS:
                        case BattleEffectType.Ray:
                        case BattleEffectType.Chain:
                        case BattleEffectType.Swarm:
                        case BattleEffectType.ScreenSwarm:
                        case BattleEffectType.SacredWrath:
                        case BattleEffectType.SWComet:
                        case BattleEffectType.Dispel:
                        case BattleEffectType.AltArrow:
                        case BattleEffectType.Tremors:
                        case BattleEffectType.Geyser:
                        case BattleEffectType.Cloud:
                        case BattleEffectType.HighPrayer:
                            try
                            {
                                cost = Creator.Engine.GamePack.AbilityControl[ability].TacticalBattleGetDamageValue(unit, target);
                                if (cost > 0)
                                {
                                    unit.CanFlee = false;
                                    if (target is CombatWall)
                                    {
                                        _flee = false;
                                    }

                                    pathValue = 0;
                                    GamePack engineGamePack = Creator.Engine.GamePack;
                                    range = engineGamePack.AbilityControl[ability].GetCombatMode(unit.Troop) == CombatMode.LongRange
                                        ? 12
: engineGamePack.AbilityControl[ability].GetCombatMode(unit.Troop) == CombatMode.MediumRange
                                            ? 8
                                            : 4;

                                    value = ScaleDamageEvaluation(TacticalBattleDamageValueToDamageEvaluation(cost, targetDamageValue: 0, source: unit, target), multiplier: hitPoints, divider: hits);
                                    if (target.GetTargetStrength() <= 0 && _enemies.Count > 1)
                                    {
                                        value -= ZeroStrengthPenalty;
                                    }

                                    if (unit.MovePoints > 0)
                                    {
                                        i = movePath.MovePointsToPosition(unit.MovePoints);
                                        PathStep reachedStepForY = movePath[i];
                                        int reachedDistance = HexGeometry.DeltaHexToRadius(movePath[i].Location.X, reachedStepForY.Location.Y, targetX, targetY);
                                        moveValue = reachedDistance;
                                        if (reachedDistance <= range || distance <= range)
                                        {
                                            cost = value;
                                            if (distance <= range)
                                            {
                                                switch (combatKind.CombatTargetEvaluation)
                                                {
                                                    case CombatTargetEvaluation.DirectPath:
                                                        int unitHexXForPath = unit.UnitHexSprite.HexX;
                                                        int unitHexYForPath = unit.UnitHexSprite.HexY;
                                                        (pathValue, value) = EvalPath(value, ignore: target, ability, spell, unitHexXForPath, unitHexYForPath, targetX, targetY, hitWalls: false, unit: unit, ignoreWall: wall);
                                                        break;
                                                    case CombatTargetEvaluation.WallPath:
                                                        int unitHexXForWallPath = unit.UnitHexSprite.HexX;
                                                        int hexY2 = unit.UnitHexSprite.HexY;
                                                        (pathValue, value) = EvalPath(value, ignore: target, ability, spell, unitHexXForWallPath, hexY2, targetX, targetY, hitWalls: true, unit: unit, ignoreWall: wall);
                                                        break;
                                                    case CombatTargetEvaluation.Breath:
                                                        int hexX2 = unit.UnitHexSprite.HexX;
                                                        int hexY3 = unit.UnitHexSprite.HexY;
                                                        (pathValue, value) = EvalBreath(value, ignore: target, ability, spell, hexX2, hexY3, targetX, targetY, unit: unit);
                                                        break;
                                                    case CombatTargetEvaluation.None:
                                                    case CombatTargetEvaluation.Fireball:
                                                    case CombatTargetEvaluation.ShockWave:
                                                    case CombatTargetEvaluation.SacrificialFlame:
                                                    case CombatTargetEvaluation.BestAreaWithWalls:
                                                    case CombatTargetEvaluation.BestArea:
                                                    case CombatTargetEvaluation.BestEnemyArea:
                                                    case CombatTargetEvaluation.Tremors:
                                                    case CombatTargetEvaluation.AllSides:
                                                    case CombatTargetEvaluation.AllUnits:
                                                    case CombatTargetEvaluation.AllEnemies:
                                                    case CombatTargetEvaluation.SelfDestructArea:
                                                    case CombatTargetEvaluation.RoundAttackArea:
                                                    default:
                                                        break;
                                                }
                                            }
                                        }

                                        if (moveValue <= range && (pathValue > 0 || value > 0))
                                        {
                                            if (pathValue != 0 && value < cost)
                                            {
                                                bestIndex = 0;
                                                bestValue = value;
                                                moveValue = cost;
                                                i = movePath.Count - 2;
                                                while (i >= 1)
                                                {
                                                    PathStep stepForY = movePath[i];
                                                    PathStep stepForX = movePath[i];
                                                    CombatMap engineCombatMap = Creator.Engine.CombatMap;
                                                    cityWall = engineCombatMap.MapContainer.MapLevels[0].Field[stepForX.Location.X, stepForY.Location.Y].FindOwnedChild<CityWall>(CityWall.ClassId);
                                                    if (cityWall is null && _side == CombatSideIndex.Attacker)
                                                    {
                                                        PathStep otherWallStepForY = movePath[i];
                                                        PathStep otherWallStepForX = movePath[i];
                                                        cityWall = engineCombatMap.MapContainer.MapLevels[0].Field[otherWallStepForX.Location.X, otherWallStepForY.Location.Y].FindOwnedChild(2_229_510) as CityWall;
                                                    }

                                                    if (!(cityWall is null || cityWall.HitPoints <= 0 || CrossesWall(unit, terrain: engineCombatMap.MapContainer.MapLevels[0].Field[stepForX.Location.X, stepForY.Location.Y].TerrainNumber)))
                                                    {
                                                        i = 1;
                                                    }
                                                    else
                                                    {
                                                        PathStep rangeStepForY = movePath[i];
                                                        PathStep rangeStepForX = movePath[i];
                                                        PathStep startStepForY = movePath[0];
                                                        if (HexGeometry.DeltaHexToRadius(movePath[0].Location.X, startStepForY.Location.Y, rangeStepForX.Location.X, rangeStepForY.Location.Y) <= range)
                                                        {
                                                            PathStep shotStepForX = movePath[i];
                                                            PathStep shotStepForY = movePath[i];
                                                            (v, _) = EvalPath(cost, ignore: target, ability, spell, shotStepForX.Location.X, shotStepForY.Location.Y, targetX, targetY, hitWalls: combatKind.ShotHitsWalls, unit: unit, ignoreWall: wall);
                                                            cost = moveValue;
                                                            if (v < pathValue)
                                                            {
                                                                int summed = TacticalArithmetic.Add(bestValue, right: pathValue, procedure: "TCAI.CheckUnit");
                                                                bestValue = TacticalArithmetic.Subtract(summed, right: v, procedure: "TCAI.CheckUnit");
                                                                pathValue = v;
                                                                bestIndex = i;
                                                            }
                                                        }
                                                    }

                                                    i -= 1;
                                                }

                                                if (bestIndex > 0)
                                                {
                                                    detourPath.Clear();
                                                    i = bestIndex;
                                                    int lastStepIndex = movePath.Count - 1;
                                                    for (; i <= lastStepIndex; i += 1)
                                                    {
                                                        _ = detourPath.Add(movePath[i]);
                                                    }

                                                    (pathCost, terrainValue) = MakeTerrainPath(settings, path: detourPath, unit, ignore: target, freeStrikes: true, findWalls: false, cost: 1);
                                                    TacticalArithmetic.AddTo(ref pathValue, amount: bestValue, procedure: "TCAI.CheckUnit");
                                                    pathCost = movePath.PositionToMovePoints(0);
                                                }
                                            }

                                            bestIndex = 0;
                                            i = 1;
                                            int lastInnerIndex = movePath.Count - 2;
                                            for (; i <= lastInnerIndex; i += 1)
                                            {
                                                PathStep stepForY = movePath[i];
                                                if (HexGeometry.DeltaHexToRadius(targetX, targetY, movePath[i].Location.X, stepForY.Location.Y) <= range && movePath.PositionToMovePoints(i) <= unit.MovePoints)
                                                {
                                                    cost = ClearShotProbeValue;
                                                    PathStep shotStepForX = movePath[i];
                                                    PathStep shotStepForY = movePath[i];
                                                    // AoWTC.pas:1566 tests Spell = $75 in the ability branch, where Spell is always 0. The original AI never counts walls here (issue 658).
                                                    (v, cost) = EvalPath(cost, ignore: target, ability, spell, shotStepForX.Location.X, shotStepForY.Location.Y, targetX, targetY, hitWalls: false, unit: unit, ignoreWall: wall);
                                                    if (v == 0 && cost == ClearShotProbeValue)
                                                    {
                                                        bestIndex = i;
                                                    }
                                                }
                                            }

                                            if (bestIndex > 0)
                                            {
                                                i = 0;
                                                for (; i <= bestIndex - 1; i += 1)
                                                {
                                                    movePath.Delete(0);
                                                }
                                            }

                                            pathCost = movePath.PositionToMovePoints(0);
                                        }

                                        // { Keep move selection inside the positive movement guard. }
                                        cost = (pathCost - unit.MovePoints - (range * 4)) * 10;
                                        if (cost < 1)
                                        {
                                            cost = 1;
                                        }

                                        if (unit.Troop is not Hero)
                                        {
                                            safeValue = 0;
                                        }
                                        else
                                        {
                                            i = -1;
                                            bestIndex = movePath.MovePointsToPosition(unit.MovePoints);
                                            PathStep stepForY = movePath[bestIndex];
                                            safeValue = UnitSafe(unit, movePath[bestIndex].Location.X, stepForY.Location.Y);
                                            while (bestIndex < movePath.Count - 1 && safeValue < 0)
                                            {
                                                PathStep safeStepForY = movePath[bestIndex];
                                                safeValue = UnitSafe(unit, movePath[bestIndex].Location.X, safeStepForY.Location.Y);
                                                if (safeValue >= 0)
                                                {
                                                    i = bestIndex;
                                                }

                                                bestIndex += 1;
                                            }

                                            if (i > -1)
                                            {
                                                v = 0;
                                                for (; v <= i - 1; v += 1)
                                                {
                                                    movePath.Delete(0);
                                                }
                                            }
                                        }

                                        int hexY4 = unit.UnitHexSprite.HexY;
                                        if (!((UnitSafe(unit, unit.UnitHexSprite.HexX, hexY4) < 0 && _normalUnits != 0) || (pathValue != 0 && value == 0) || distance > range || unit.Moves != unit.MovePoints))
                                        {
                                            TacticalArithmetic.AddTo(ref _heroMoves, amount: 1, procedure: "TCAI.CheckUnit");
                                            int evaluationScale = target is CombatWall && Creator.Engine.CombatMap.Combat.CombatData.WallBreached && Creator.Engine.CombatMap.Round > 1
                                                ? 10
                                                : 100;

                                            int summedValue = TacticalArithmetic.Add(value, right: pathValue, procedure: "TCAI.CheckUnit");
                                            v = TacticalArithmetic.Abs(summedValue);
                                            if (v < 1)
                                            {
                                                v = 1;
                                            }

                                            int valueProduct = TacticalArithmetic.Multiply(evaluationScale, right: value, procedure: "TCAI.CheckUnit");
                                            CreateMove(BattleAIMoveType.Ranged, targetX, targetY, evaluation: ScaleDamageEvaluation(value, multiplier: valueProduct / v, divider: 1), ability, spell, unit, target);
                                            NoteSiegeShooter(unit, target, shotValue: value, isApproach: false);
                                            if (pathValue > 0 && unit.MovePoints > 0 && detourPath.Count > 1)
                                            {
                                                if (!(detourPath.List[detourPath.Count - 2].MoveCost > unit.MovePoints && detourPath.List[detourPath.Count - 2].MoveCost <= 15))
                                                {
                                                    TacticalArithmetic.AddTo(ref _heroMoves, amount: 1, procedure: "TCAI.CheckUnit");
                                                    int pathProduct = TacticalArithmetic.Multiply(evaluationScale, right: pathValue, procedure: "TCAI.CheckUnit");
                                                    int pathAndTerrain = TacticalArithmetic.Add(pathValue, right: terrainValue, procedure: "TCAI.CheckUnit");
                                                    int scaledEvaluation = ScaleDamageEvaluation(pathAndTerrain, multiplier: pathProduct / v, divider: 1);
                                                    PathStep detourStep = detourPath[0];
                                                    CreateMove(BattleAIMoveType.MoveRanged, detourPath[0].Location.X, detourStep.Location.Y, evaluation: scaledEvaluation, ability, spell, unit, target);
                                                }
                                            }
                                        }
                                        else
                                        {
                                            if (movePath.Count > 1 && (_ignoreWalls || ChargeFromPosition(unit.Position >>> 4)))
                                            {
                                                if (!((safeValue < 0 && _normalUnits != 0) || unit.MovePoints <= 0 || movePath.Count <= 1 || (movePath.List[movePath.Count - 2].MoveCost > unit.MovePoints && movePath.List[movePath.Count - 2].MoveCost <= 15)))
                                                {
                                                    int pathAndTerrain = TacticalArithmetic.Add(pathValue, right: terrainValue, procedure: "TCAI.CheckUnit");
                                                    int pathTerrainAndValue = TacticalArithmetic.Add(pathAndTerrain, right: value, procedure: "TCAI.CheckUnit");
                                                    int scaledEvaluation = ScaleDamageEvaluation(multiplier: unit.Moves, evaluation: pathTerrainAndValue, divider: cost);
                                                    PathStep stepForY = movePath[0];
                                                    CreateMove(BattleAIMoveType.MoveRanged, movePath[0].Location.X, stepForY.Location.Y, evaluation: scaledEvaluation, ability, spell, unit, target);
                                                    NoteSiegeShooter(unit, target, shotValue: value, isApproach: true);
                                                }
                                                else
                                                {
                                                    int scaledPath = ScaleDamageEvaluation(pathValue, multiplier: 100, divider: 1);
                                                    int scaledAndTerrain = TacticalArithmetic.Add(scaledPath, right: terrainValue, procedure: "TCAI.CheckUnit");
                                                    int scaledTerrainAndValue = TacticalArithmetic.Add(scaledAndTerrain, right: value, procedure: "TCAI.CheckUnit");
                                                    CreateMove(BattleAIMoveType.Fake, targetX, targetY, evaluation: ScaleDamageEvaluation(multiplier: unit.Moves, evaluation: scaledTerrainAndValue, divider: cost), ability, spell, unit, target);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                            catch (Exception exception)
                            {
                                TacticalArithmetic.HandleMessageOnlyCatch(exception, dialogText: () => "Error during Ranged Check", caption: () => NullTerminatedText($"Error - TCAI {ability.Value.ToString(CultureInfo.InvariantCulture)} {SpellIdExtensions.ToOriginal(spell).ToString(CultureInfo.InvariantCulture)}"));
                            }

                            break;
                        case BattleEffectType.None:
                        case BattleEffectType.FBExplosion:
                        case BattleEffectType.SFOverlay:
                        case BattleEffectType.DamLightning:
                        case BattleEffectType.DamFire:
                        case BattleEffectType.DamPoison:
                        case BattleEffectType.DamMagic:
                        case BattleEffectType.DamHoly:
                        case BattleEffectType.DamDeath:
                        case BattleEffectType.DamCold:
                        case BattleEffectType.WallSmoke:
                        case BattleEffectType.Blood:
                        case BattleEffectType.GeyserWater:
                        case BattleEffectType.HailImpact:
                        case BattleEffectType.CloudPuff:
                        case BattleEffectType.HitGround:
                        case BattleEffectType.HitWater:
                        case BattleEffectType.PrayerGlow:
                        case BattleEffectType.Resurrect:
                        case BattleEffectType.FrostBeam:
                        case BattleEffectType.Frost:
                        case BattleEffectType.MindDecay:
                        case BattleEffectType.DecayLeg:
                        case BattleEffectType.ShockWave:
                        case BattleEffectType.DecayComet:
                        case BattleEffectType.SacFlame:
                        case BattleEffectType.Winds:
                        case BattleEffectType.SacFire:
                        case BattleEffectType.BreathDam:
                        default:
                            break;
                    }
                }
            }
        }
    }

    // AoWTC.pas:2073, AoWTC.pas:2095, AoWTC.pas:2121, AoWTC.pas:2132. The original compares
    // the moved unit's combat slot with the seated game player number. The port compares the
    // combat slot with the seated combat slot, so the camera follows the seated player's own
    // units when the computer moves them.
    internal static bool CameraFollowsAIUnit(TacticalBattleUnit unit) => unit.CombatPlayer == unit.Engine.CombatMap.SeatedCombatPlayer;

    // The one end of a turn whose plan failed (docs/specs/deviations.md section 150). The original keeps the
    // state and runs it again on the next frame, so a failure that repeats never ends the turn. The state is
    // set before the report, so a fault in the report still ends the turn. The battle goes on: CombatMap
    // passes the turn on, and the next turn of this side plans anew.
    private void EndTurnOnFailure(Exception exception, string dialogText)
    {
        Status = AIStatus.Done;
        _currentMove = TurnStep.CreateUnitList;
        _moves.Clear();
        ReportFailure(exception, dialogText);
    }

    // A checked overflow takes the same report, because the same operands overflow again.
    private void ReportFailure(Exception exception, string dialogText)
        => TacticalArithmetic.ReportFailureOnce(exception, dialogText: () => dialogText, caption: () => "Error - TCAI", fallbackText: "Error - TCAI", reported: ref _isFailureReported);

    // AoWTC.pas:1628
    public void EvalBattle()
    {
        Status = AIStatus.Busy;
        if (Creator.Engine.StrategicMap.TokenManager.PlayerReady(Creator.Engine.CombatMap.CurrentPlayer))
        {
            int i;
            int j;
            int k;
            int value;
            BattleAIMove move;
            BattleAIMove otherMove;
            TacticalBattleUnit unit;
            TacticalBattleUnit target;
            List<CombatAbilityRef> abilities;
            AbilityCombatInfo aiInfo = default;
            CityWall? cityWall;
            switch (_currentMove)
            {
                case TurnStep.CreateUnitList:
                    try
                    {
                        _unitIndex = 0;
                        _heroMoves = 0;
                        _units.Clear();
                        _allies.Clear();
                        _enemies.Clear();
                        _moves.Clear();
                        _walls.Clear();
                        _siegeShooters.Clear();
                        CombatMap combatMap = Creator.Engine.CombatMap;
                        TacticalBattle? tacticalBattle = combatMap.Combat;
                        _side = (CombatSideIndex)tacticalBattle.CombatData.Players.GetPlayers(tacticalBattle.CombatData.CurrentPlayer).SideIndex;
                        _normalUnits = 0;
                        i = 0;
                        int limit = tacticalBattle.CombatData.Count - 1;
                        for (; i <= limit; i += 1)
                        {
                            if (tacticalBattle.CombatData[i] is not null && tacticalBattle.CombatData[i] is CombatUnit && tacticalBattle.CombatData[i].IsEnabled)
                            {
                                bool isVisible = false;
                                int hexNumber = 0;
                                int visibilityHexCount = HexGeometry.RadiusToHexNumber(2);
                                while (!isVisible && hexNumber < visibilityHexCount)
                                {
                                    int unitHexY = tacticalBattle.CombatData.GetObjects<TacticalBattleUnit>(i).UnitHexSprite.HexY;
                                    (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(tacticalBattle.CombatData.GetObjects<TacticalBattleUnit>(i).UnitHexSprite.HexX, unitHexY, hexNumber: hexNumber);
                                    if (!combatMap.ExplorationEnabled || combatMap.MapContainer.GetField(hexX, hexY, 0).GetExplored(combatMap.SeatedPlayer))
                                    {
                                        isVisible = true;
                                    }
                                    else
                                    {
                                        hexNumber += 1;
                                    }
                                }

                                if (isVisible)
                                {
                                    if (tacticalBattle.CombatData[i].Side == _side)
                                    {
                                        if (tacticalBattle.CombatData[i].CombatPlayer == tacticalBattle.CombatData.CurrentPlayer)
                                        {
                                            if (!tacticalBattle.CombatData[i].IsLocked())
                                            {
                                                if (tacticalBattle.CombatData.GetObjects<CombatUnit>(i).Troop is Hero)
                                                {
                                                    _units.Add(tacticalBattle.CombatData.GetObjects<TacticalBattleUnit>(i));
                                                }
                                                else
                                                {
                                                    _normalUnits += 1;
                                                    _units.Insert(0, item: tacticalBattle.CombatData.GetObjects<TacticalBattleUnit>(i));
                                                }
                                            }
                                        }
                                        else
                                        {
                                            _allies.Add(tacticalBattle.CombatData.GetObjects<TacticalBattleUnit>(i));
                                        }
                                    }
                                    else
                                    {
                                        _enemies.Add(tacticalBattle.CombatData.GetObjects<TacticalBattleUnit>(i));
                                    }
                                }
                            }
                        }

                        Creator.Engine.OutputDebugString($"AI found {_units.Count.ToString(CultureInfo.InvariantCulture)} Own units.");
                        Creator.Engine.OutputDebugString($"AI found {_allies.Count.ToString(CultureInfo.InvariantCulture)} Ally units.");
                        Creator.Engine.OutputDebugString($"AI found {_enemies.Count.ToString(CultureInfo.InvariantCulture)} Enemy units.");
                        if (_side == CombatSideIndex.Attacker)
                        {
                            // The counter of the map stops when the attacking player has no unit left and an ally
                            // fights on. The counter of the battle runs (deviations.md section 222).
                            CountSiegeRound(Creator.Engine.CombatMap.Combat.CombatData.Round);
                        }

                        _ignoreWalls = _side == CombatSideIndex.Attacker;
                        _flee = _side == CombatSideIndex.Attacker && Creator.Engine.CombatMap.Combat.CombatData.WallType != 0 && !Creator.Engine.CombatMap.Combat.CombatData.WallBreached;
                        _minMoves = 100;
                        i = 0;
                        int lastUnitIndex = _units.Count - 1;
                        for (; i <= lastUnitIndex; i += 1)
                        {
                            unit = _units[i];
                            unit.CanFlee = _side == CombatSideIndex.Attacker;
                            if (unit.Moves < _minMoves)
                            {
                                _minMoves = unit.Moves;
                            }

                            j = 0;
                            int lastEnemyIndex = _enemies.Count - 1;
                            for (; j <= lastEnemyIndex; j += 1)
                            {
                                target = _enemies[j];
                                if (!_ignoreWalls && target.Side != unit.Side)
                                {
                                    int hexY = target.UnitHexSprite.HexY;
                                    int hexX = target.UnitHexSprite.HexX;
                                    int unitHexY = unit.UnitHexSprite.HexY;
                                    int distance = HexGeometry.DeltaHexToRadius(unit.UnitHexSprite.HexX, unitHexY, hexX, hexY);
                                    foreach (CatalogSlot<Ability?> abilityRow in CatalogSequence.Range(Creator.Engine.GamePack.AbilityControl.Abilities, first: 22, last: AbilityIdExtensions.LastOriginalAbility))
                                    {
                                        int abilitySlot = abilityRow.Slot;
                                        if (target.GetAbilityEnabled(AbilityId.FromInt32(abilitySlot)))
                                        {
                                            CombatKind abilityKind = CombatKind.Resolve(AbilityId.FromInt32(abilitySlot), spell: null, engine: Creator.Engine);
                                            if (abilitySlot == AbilityId.SpellCasting.Value && target.Troop is Hero)
                                            {
                                                foreach (CatalogSlot<Spell?> spellRow in CatalogSequence.Range(Creator.Engine.GamePack.SpellControl.RegisteredSpells, first: 1, last: SpellIdExtensions.LastOriginalSpell))
                                                {
                                                    int spellSlot = spellRow.Slot;
                                                    CombatKind spellKind = CombatKind.Resolve(AbilityId.SpellCasting, spell: SpellId.FromInt32(spellSlot), engine: Creator.Engine);
                                                    bool canCast = PlayerIdExtensions.ToOriginal(target.Troop.Player) > 0 && spellKind.BattleEffect != BattleEffectType.None && Creator.Engine.StrategicMap.Players[target.Troop.Player].MagicControl.Spells.IndexOf(SpellId.FromInt32(spellSlot)) != -1;
                                                    if (canCast)
                                                    {
                                                        Spell? spell = Creator.Engine.GamePack.SpellControl[SpellId.FromInt32(spellSlot)];
                                                        canCast = target.Troop.CanCastSpellInstantly(SpellId.FromInt32(spellSlot), mana: spell.CastingManaWithOriginalSlip).IsAllowed;
                                                    }

                                                    if (canCast)
                                                    {
                                                        GamePack gamePack = Creator.Engine.GamePack;
                                                        SpellCombatInfo spellInfo = gamePack.SpellControl[SpellId.FromInt32(spellSlot)].GetCombatInfo(target.Troop);
                                                        if (spellInfo.TargetTypes.Contains(CombatTargetTypes.Enemy) && (distance <= spellInfo.Range || spellInfo.Range == -1))
                                                        {
                                                            value = gamePack.SpellControl[SpellId.FromInt32(spellSlot)].GetCombatDamageValue(target, target: unit);
                                                            if (value > 0)
                                                            {
                                                                if (spellKind.BattleEffect is (>= BattleEffectType.Arrow and <= BattleEffectType.Comet) or BattleEffectType.Breath or BattleEffectType.CometBall or BattleEffectType.Ray)
                                                                {
                                                                    int sourceX = target.UnitHexSprite.HexX;
                                                                    int sourceY = target.UnitHexSprite.HexY;
                                                                    int destinationX = unit.UnitHexSprite.HexX;
                                                                    int destinationY = unit.UnitHexSprite.HexY;
                                                                    (_, value) = EvalPath(value, ignore: unit, ability: AbilityId.FromInt32(abilitySlot), spell: SpellId.FromOriginal(spellSlot), sourceX, sourceY, destinationX, destinationY, hitWalls: false, unit: target, ignoreWall: null);
                                                                    if (value > 0)
                                                                    {
                                                                        _ignoreWalls = true;
                                                                    }
                                                                }
                                                                else
                                                                {
                                                                    _ignoreWalls = true;
                                                                }
                                                            }
                                                        }
                                                    }
                                                }
                                            }
                                            else
                                            {
                                                if (abilityKind.BattleEffect is not BattleEffectType.None and not BattleEffectType.Touch)
                                                {
                                                    GamePack engineGamePack = Creator.Engine.GamePack;
                                                    aiInfo = engineGamePack.AbilityControl[AbilityId.FromInt32(abilitySlot)].GetCombatInfo(target.Troop, info: aiInfo);
                                                    if (aiInfo.TargetTypes.Contains(CombatTargetTypes.Enemy))
                                                    {
                                                        int abilityRange = engineGamePack.AbilityControl[AbilityId.FromInt32(abilitySlot)].GetCombatMode(target.Troop) == CombatMode.LongRange
                                                            ? 12
: engineGamePack.AbilityControl[AbilityId.FromInt32(abilitySlot)].GetCombatMode(target.Troop) == CombatMode.MediumRange
                                                                ? 8
                                                                : 4;

                                                        if (distance <= abilityRange)
                                                        {
                                                            value = engineGamePack.AbilityControl[AbilityId.FromInt32(abilitySlot)].TacticalBattleGetDamageValue(target, target: unit);
                                                            if (value > 0)
                                                            {
                                                                if (abilityKind.BattleEffect is (>= BattleEffectType.Arrow and <= BattleEffectType.Comet) or BattleEffectType.Breath or BattleEffectType.CometBall or BattleEffectType.Ray)
                                                                {
                                                                    int sourceX = target.UnitHexSprite.HexX;
                                                                    int sourceY = target.UnitHexSprite.HexY;
                                                                    int destinationX = unit.UnitHexSprite.HexX;
                                                                    int destinationY = unit.UnitHexSprite.HexY;
                                                                    (_, value) = EvalPath(value, ignore: unit, ability: AbilityId.FromInt32(abilitySlot), spell: null, sourceX, sourceY, destinationX, destinationY, hitWalls: false, unit: target, ignoreWall: null);
                                                                    if (value > 0)
                                                                    {
                                                                        _ignoreWalls = true;
                                                                    }
                                                                }
                                                                else
                                                                {
                                                                    _ignoreWalls = true;
                                                                }
                                                            }
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        _currentMove = NextTurnStep();
                        _unitIndex = 0;
                        _unitLimit = 0;
                    }
                    catch (Exception exception)
                    {
                        EndTurnOnFailure(exception, dialogText: "Error during Create Unit List");
                    }

                    break;
                case TurnStep.CreateMoveList:
                    try
                    {
                        while (_unitIndex < _units.Count && _unitLimit < 1)
                        {
                            unit = _units[_unitIndex];
                            if (!unit.IsLocked())
                            {
                                abilities = [];
                                try
                                {
                                    // Issue 409 (docs/specs/deviations.md section 8): the ability list below leaves out every
                                    // other unit that crosses a wall, Wind Walking among them (TCityWall.CanMoveOn, CityWall.pas:155-176).
                                    // The wall stands on the battle location's terrain, which the battle map copies to the city.
                                    if (!GateSwitches.EmulateOriginalBugs && CityWall.CanCross(unit.Troop, terrainNumber: Creator.Engine.CombatMap.Combat.CombatData.TerrainAndOverlayTypes[0]))
                                    {
                                        _flee = false;
                                    }

                                    foreach (CatalogSlot<Ability?> abilityRow in CatalogSequence.Range(Creator.Engine.GamePack.AbilityControl.Abilities, first: 0, last: AbilityIdExtensions.LastOriginalAbility))
                                    {
                                        int abilitySlot = abilityRow.Slot;
                                        if (unit.GetAbilityEnabled(AbilityId.FromInt32(abilitySlot)))
                                        {
                                            CombatKind abilityKind = CombatKind.Resolve(AbilityId.FromInt32(abilitySlot), spell: null, engine: Creator.Engine);
                                            if (abilityKind.PreventsFlee)
                                            {
                                                _flee = false;
                                            }

                                            if (abilitySlot == AbilityId.SpellCasting.Value && unit.Troop is Hero)
                                            {
                                                foreach (CatalogSlot<Spell?> spellRow in CatalogSequence.Range(Creator.Engine.GamePack.SpellControl.RegisteredSpells, first: 1, last: SpellIdExtensions.LastOriginalSpell))
                                                {
                                                    int spellSlot = spellRow.Slot;
                                                    CombatKind spellKind = CombatKind.Resolve(AbilityId.SpellCasting, spell: SpellId.FromInt32(spellSlot), engine: Creator.Engine);
                                                    bool canCast = PlayerIdExtensions.ToOriginal(unit.Troop.Player) > 0 && spellKind.BattleEffect != BattleEffectType.None && Creator.Engine.StrategicMap.Players[unit.Troop.Player].MagicControl.Spells.IndexOf(SpellId.FromInt32(spellSlot)) != -1;
                                                    if (canCast)
                                                    {
                                                        Spell? spell = Creator.Engine.GamePack.SpellControl[SpellId.FromInt32(spellSlot)];
                                                        canCast = unit.Troop.CanCastSpellInstantly(SpellId.FromInt32(spellSlot), mana: spell.CastingManaWithOriginalSlip).IsAllowed;
                                                    }

                                                    if (canCast)
                                                    {
                                                        SpellCombatInfo spellInfo = Creator.Engine.GamePack.SpellControl[SpellId.FromInt32(spellSlot)].GetCombatInfo(unit.Troop);
                                                        if (spellInfo.TargetTypes.Contains(CombatTargetTypes.Enemy))
                                                        {
                                                            // The lines below fill in the reference that this line adds.
                                                            abilities.Add(new CombatAbilityRef());
                                                            abilities[^1]!.Ability = AbilityId.FromInt32(abilitySlot);
                                                            abilities[^1]!.Spell = SpellId.FromOriginal(spellSlot);
                                                        }
                                                    }
                                                }
                                            }
                                            else
                                            {
                                                if (abilityKind.BattleEffect != BattleEffectType.None)
                                                {
                                                    aiInfo = Creator.Engine.GamePack.AbilityControl[AbilityId.FromInt32(abilitySlot)].GetCombatInfo(unit.Troop, info: aiInfo);
                                                    if (aiInfo.TargetTypes.Contains(CombatTargetTypes.Enemy))
                                                    {
                                                        // The lines below fill in the reference that this line adds.
                                                        abilities.Add(new CombatAbilityRef());
                                                        abilities[^1]!.Ability = AbilityId.FromInt32(abilitySlot);
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                                catch (Exception exception)
                                {
                                    TacticalArithmetic.HandleMessageOnlyCatch(exception, dialogText: () => "Error during Eval Enemies", caption: () => NullTerminatedText($"Error - TCAI {unit.Troop.GetName()}"));
                                }

                                using CombatMoveControlSettings settings = new(null) { Holder = Creator.CreationHolder() };
                                if (unit.MovePoints > 0)
                                {
                                    int hexY = unit.UnitHexSprite.HexY;
                                    settings.SetSourcePosition(unit.UnitHexSprite.HexX, hexY, 0);
                                    settings.ArmyHexSprite = unit.UnitHexSprite;
                                    settings.MoveFlags = CombatMoveModes.Melee | CombatMoveModes.Move | CombatMoveModes.Wall;
                                    settings.MovePointTable = unit.Troop.CreateMovePointTable();
                                    settings.Player = unit.Player;
                                    settings.MovePointsMax = 200;
                                    Creator.Engine.CombatMap.MoveControl.ProcessMove(settings);
                                }

                                if (abilities.Count > 0 || CombatObject.MeleeDamageTypes(unit) != DamageTypes.None)
                                {
                                    j = 0;
                                    int last = _enemies.Count - 1;
                                    for (; j <= last; j += 1)
                                    {
                                        target = _enemies[j];
                                        if (unit.Troop is not Hero || _heroMoves == 0)
                                        {
                                            int hits = target.Hits;
                                            int hitPoints = target.HitPoints;
                                            int hexY = target.UnitHexSprite.HexY;
                                            CheckUnit(target.UnitHexSprite.HexX, hexY, hits: hitPoints, hitPoints: hits, settings, unit: unit, target, abilities, wall: null);
                                        }
                                    }
                                }

                                abilities.Clear();
                                try
                                {
                                    foreach (CatalogSlot<Ability?> abilityRow in CatalogSequence.Range(Creator.Engine.GamePack.AbilityControl.Abilities, first: 22, last: AbilityIdExtensions.LastOriginalAbility))
                                    {
                                        int abilitySlot = abilityRow.Slot;
                                        if (unit.GetAbilityEnabled(AbilityId.FromInt32(abilitySlot)))
                                        {
                                            CombatKind abilityKind = CombatKind.Resolve(AbilityId.FromInt32(abilitySlot), spell: null, engine: Creator.Engine);
                                            if (abilitySlot == AbilityId.SpellCasting.Value && unit.Troop is Hero)
                                            {
                                                foreach (CatalogSlot<Spell?> spellRow in CatalogSequence.Range(Creator.Engine.GamePack.SpellControl.RegisteredSpells, first: 1, last: SpellIdExtensions.LastOriginalSpell))
                                                {
                                                    int spellSlot = spellRow.Slot;
                                                    CombatKind spellKind = CombatKind.Resolve(AbilityId.SpellCasting, spell: SpellId.FromInt32(spellSlot), engine: Creator.Engine);
                                                    bool canCast = spellKind.BattleEffect != BattleEffectType.None && Creator.Engine.StrategicMap.Players[unit.Troop.Player].MagicControl.Spells.IndexOf(SpellId.FromInt32(spellSlot)) != -1;
                                                    if (canCast)
                                                    {
                                                        Spell? spell = Creator.Engine.GamePack.SpellControl[SpellId.FromInt32(spellSlot)];
                                                        canCast = unit.Troop.CanCastSpellInstantly(SpellId.FromInt32(spellSlot), mana: spell.CastingManaWithOriginalSlip).IsAllowed;
                                                    }

                                                    if (canCast)
                                                    {
                                                        SpellCombatInfo spellInfo = Creator.Engine.GamePack.SpellControl[SpellId.FromInt32(spellSlot)].GetCombatInfo(unit.Troop);
                                                        if (spellInfo.TargetTypes.Contains(CombatTargetTypes.Friend))
                                                        {
                                                            // The lines below fill in the reference that this line adds.
                                                            abilities.Add(new CombatAbilityRef());
                                                            abilities[^1]!.Ability = AbilityId.FromInt32(abilitySlot);
                                                            abilities[^1]!.Spell = SpellId.FromOriginal(spellSlot);
                                                        }
                                                    }
                                                }
                                            }
                                            else
                                            {
                                                if (abilityKind.BattleEffect != BattleEffectType.None)
                                                {
                                                    aiInfo = Creator.Engine.GamePack.AbilityControl[AbilityId.FromInt32(abilitySlot)].GetCombatInfo(unit.Troop, info: aiInfo);
                                                    if (aiInfo.TargetTypes.Contains(CombatTargetTypes.Friend))
                                                    {
                                                        // The lines below fill in the reference that this line adds.
                                                        abilities.Add(new CombatAbilityRef());
                                                        abilities[^1]!.Ability = AbilityId.FromInt32(abilitySlot);
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                                catch (Exception exception)
                                {
                                    TacticalArithmetic.HandleMessageOnlyCatch(exception, dialogText: () => "Error during Eval Friends", caption: () => NullTerminatedText($"Error - TCAI {unit.Troop.GetName()}"));
                                }

                                if (abilities.Count > 0)
                                {
                                    j = 0;
                                    int last = _units.Count - 1;
                                    for (; j <= last; j += 1)
                                    {
                                        target = _units[j];
                                        if (unit.Troop is not Hero || _heroMoves == 0)
                                        {
                                            int hits = target.Hits;
                                            int hitPoints = target.HitPoints;
                                            int hexY = target.UnitHexSprite.HexY;
                                            CheckUnit(target.UnitHexSprite.HexX, hexY, hits: hitPoints, hitPoints: hits, settings, unit: unit, target, abilities, wall: null);
                                        }
                                    }
                                }
                            }

                            _unitIndex += 1;
                            _unitLimit += 1;
                        }

                        if (_unitIndex >= _units.Count)
                        {
                            _currentMove = NextTurnStep();
                            try
                            {
                                CombatMap engineCombatMap = Creator.Engine.CombatMap;
                                if (engineCombatMap.Combat.CombatData.WallType != 0 && engineCombatMap.Combat.CombatData.Wall is not null && _side == CombatSideIndex.Attacker)
                                {
                                    j = 0;
                                    int last = engineCombatMap.Walls.Count - 1;
                                    for (; j <= last; j += 1)
                                    {
                                        bool isDamaged = engineCombatMap.Walls[j].HitPoints > 0;
                                        if (isDamaged)
                                        {
                                            CityWall wall = engineCombatMap.Walls[j];
                                            CityWall wall2 = engineCombatMap.Walls[j];
                                            isDamaged = wall.HitPoints < TacticalTables.WallMaxHitPoints[wall2.WallType - 1];
                                        }

                                        if (isDamaged)
                                        {
                                            bool isNew = true;
                                            k = 0;
                                            while (isNew && k < _walls.Count)
                                            {
                                                if (_walls[k] == engineCombatMap.Walls[j])
                                                {
                                                    isNew = false;
                                                }
                                                else
                                                {
                                                    k += 1;
                                                }
                                            }

                                            if (isNew)
                                            {
                                                CityWall wall = engineCombatMap.Walls[j];
                                                _walls.Add(wall);
                                            }
                                        }
                                    }
                                }

                                if (engineCombatMap.Combat.CombatData.WallType == 0 || engineCombatMap.Combat.CombatData.Wall is null || _side == CombatSideIndex.Defender)
                                {
                                    _currentMove = NextTurnStep();
                                }

                                _unitIndex = 0;
                                Creator.Engine.OutputDebugString($"AI calculated {(_units.Count * _enemies.Count).ToString(CultureInfo.InvariantCulture)} Attack paths.");
                                Creator.Engine.OutputDebugString($"AI calculated {_moves.Count.ToString(CultureInfo.InvariantCulture)} Moves.");
                            }
                            catch (Exception exception)
                            {
                                TacticalArithmetic.HandleMessageOnlyCatch(exception, dialogText: () => "Error during Eval Ending", caption: () => "Error - TCAI ");
                            }
                        }

                        _unitLimit = 0;
                    }
                    catch (Exception exception)
                    {
                        EndTurnOnFailure(exception, dialogText: "Error during Create Move List");
                    }

                    break;
                case TurnStep.CreateWallCrushList:
                    try
                    {
                        while (_unitIndex < _units.Count && _unitLimit < 1)
                        {
                            unit = _units[_unitIndex];
                            if (!unit.IsLocked())
                            {
                                abilities = [];
                                // Issue 409 (docs/specs/deviations.md section 8): the ability list below leaves out every
                                // other unit that crosses a wall, Wind Walking among them (TCityWall.CanMoveOn, CityWall.pas:155-176).
                                // The wall stands on the battle location's terrain, which the battle map copies to the city.
                                if (!GateSwitches.EmulateOriginalBugs && CityWall.CanCross(unit.Troop, terrainNumber: Creator.Engine.CombatMap.Combat.CombatData.TerrainAndOverlayTypes[0]))
                                {
                                    _flee = false;
                                }

                                foreach (CatalogSlot<Ability?> abilityRow in CatalogSequence.Range(Creator.Engine.GamePack.AbilityControl.Abilities, first: 0, last: AbilityIdExtensions.LastOriginalAbility))
                                {
                                    int abilitySlot = abilityRow.Slot;
                                    if (unit.GetAbilityEnabled(AbilityId.FromInt32(abilitySlot)))
                                    {
                                        CombatKind abilityKind = CombatKind.Resolve(AbilityId.FromInt32(abilitySlot), spell: null, engine: Creator.Engine);
                                        if (abilityKind.PreventsFlee)
                                        {
                                            _flee = false;
                                        }

                                        if (abilitySlot == AbilityId.SpellCasting.Value && unit.Troop is Hero)
                                        {
                                            if (PlayerIdExtensions.ToOriginal(unit.Troop.Player) > 0)
                                            {
                                                foreach (CatalogSlot<Spell?> spellRow in CatalogSequence.Range(Creator.Engine.GamePack.SpellControl.RegisteredSpells, first: 1, last: SpellIdExtensions.LastOriginalSpell))
                                                {
                                                    int spellSlot = spellRow.Slot;
                                                    CombatKind spellKind = CombatKind.Resolve(AbilityId.SpellCasting, spell: SpellId.FromInt32(spellSlot), engine: Creator.Engine);
                                                    bool canCast = spellKind.BattleEffect != BattleEffectType.None && Creator.Engine.StrategicMap.Players[unit.Troop.Player].MagicControl.Spells.IndexOf(SpellId.FromInt32(spellSlot)) != -1;
                                                    if (canCast)
                                                    {
                                                        Spell? spell = Creator.Engine.GamePack.SpellControl[SpellId.FromInt32(spellSlot)];
                                                        canCast = unit.Troop.CanCastSpellInstantly(SpellId.FromInt32(spellSlot), mana: spell.CastingManaWithOriginalSlip).IsAllowed;
                                                    }

                                                    if (canCast)
                                                    {
                                                        SpellCombatInfo spellInfo = Creator.Engine.GamePack.SpellControl[SpellId.FromInt32(spellSlot)].GetCombatInfo(unit.Troop);
                                                        if (spellInfo.DamageTypes.Contains(DamageTypes.Wall))
                                                        {
                                                            _flee = false;
                                                            // The lines below fill in the reference that this line adds.
                                                            abilities.Add(new CombatAbilityRef());
                                                            abilities[^1]!.Ability = AbilityId.FromInt32(abilitySlot);
                                                            abilities[^1]!.Spell = SpellId.FromOriginal(spellSlot);
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                        else
                                        {
                                            if (abilityKind.BattleEffect != BattleEffectType.None)
                                            {
                                                aiInfo = Creator.Engine.GamePack.AbilityControl[AbilityId.FromInt32(abilitySlot)].GetCombatInfo(unit.Troop, info: aiInfo);
                                                if (aiInfo.DamageTypes.Contains(DamageTypes.Wall))
                                                {
                                                    _flee = false;
                                                    // The lines below fill in the reference that this line adds.
                                                    abilities.Add(new CombatAbilityRef());
                                                    abilities[^1]!.Ability = AbilityId.FromInt32(abilitySlot);
                                                }
                                            }
                                        }
                                    }
                                }

                                if (abilities.Count > 0)
                                {
                                    using CombatMoveControlSettings settings = new(null) { Holder = Creator.CreationHolder() };
                                    if (unit.MovePoints > 0)
                                    {
                                        int hexY = unit.UnitHexSprite.HexY;
                                        settings.SetSourcePosition(unit.UnitHexSprite.HexX, hexY, 0);
                                        settings.ArmyHexSprite = unit.UnitHexSprite;
                                        settings.MoveFlags = CombatMoveModes.Melee | CombatMoveModes.Move | CombatMoveModes.Wall;
                                        if (unit.GetAbilityEnabled(AbilityId.SelfDestruct) || unit.GetAbilityEnabled(AbilityId.WallCrushing))
                                        {
                                            settings.MoveFlags |= CombatMoveModes.WallCrushing;
                                        }

                                        settings.MovePointTable = unit.Troop.CreateMovePointTable();
                                        settings.Player = unit.Player;
                                        settings.MovePointsMax = 200;
                                        Creator.Engine.CombatMap.MoveControl.ProcessMove(settings);
                                    }

                                    j = 0;
                                    int last = _walls.Count - 1;
                                    for (; j <= last; j += 1)
                                    {
                                        cityWall = _walls[j];
                                        if (unit.Troop is not Hero || _heroMoves == 0)
                                        {
                                            int hexY = cityWall.HexY;
                                            // A map with city walls belongs to a battle with a wall type, and Initialize made its wall.
                                            CheckUnit(cityWall.HexX, hexY, hits: cityWall.HitPoints, hitPoints: TacticalTables.WallMaxHitPoints[cityWall.WallType - 1] * 2, settings, unit: unit, target: Creator.Engine.CombatMap.Combat.CombatData.Wall!, abilities, wall: cityWall);
                                        }
                                    }

                                    if (_walls.Count == 0)
                                    {
                                        int nearestDistance = 100;
                                        cityWall = null;
                                        CombatMap checkUnitCombatMap = Creator.Engine.CombatMap;
                                        foreach (CityWall wall in checkUnitCombatMap.Walls)
                                        {
                                            int hexY = unit.UnitHexSprite.HexY;
                                            int hexY2 = wall.HexY;
                                            int wallDistance = HexGeometry.DeltaHexToRadius(wall.HexX, hexY2, unit.UnitHexSprite.HexX, hexY);
                                            if (wall.HitPoints > 0 && wallDistance < nearestDistance)
                                            {
                                                cityWall = wall;
                                                nearestDistance = wallDistance;
                                            }
                                        }

                                        if (cityWall is not null)
                                        {
                                            int hexY = cityWall.HexY;
                                            // A map with city walls belongs to a battle with a wall type, and Initialize made its wall.
                                            CheckUnit(cityWall.HexX, hexY, hits: cityWall.HitPoints * 2, hitPoints: TacticalTables.WallMaxHitPoints[cityWall.WallType - 1], settings, unit: unit, target: checkUnitCombatMap.Combat.CombatData.Wall!, abilities, wall: cityWall);
                                        }
                                    }
                                }
                            }

                            _unitIndex += 1;
                            _unitLimit += 1;
                        }

                        if (_unitIndex >= _units.Count)
                        {
                            _currentMove = NextTurnStep();
                            _walls.Clear();
                            _unitIndex = 0;
                            Creator.Engine.OutputDebugString($"AI calculated {(_units.Count * _enemies.Count).ToString(CultureInfo.InvariantCulture)} Attack paths.");
                            Creator.Engine.OutputDebugString($"AI calculated {_moves.Count.ToString(CultureInfo.InvariantCulture)} Moves.");
                        }

                        _unitLimit = 0;
                    }
                    catch (Exception exception)
                    {
                        EndTurnOnFailure(exception, dialogText: "Error during Create WallCrush List");
                    }

                    break;
                case TurnStep.BuildGroupBonuses:
                    try
                    {
                        List<int> bonuses = [];
                        i = 0;
                        int last = _units.Count - 1;
                        for (; i <= last; i += 1)
                        {
                            bonuses.Add(0);
                        }

                        while (_unitIndex < _moves.Count && _unitLimit < 50)
                        {
                            move = _moves[_unitIndex];
                            if (move.MoveType != BattleAIMoveType.Fake)
                            {
                                j = 0;
                                int limit = _units.Count - 1;
                                for (; j <= limit; j += 1)
                                {
                                    bonuses[j] = 0;
                                }

                                foreach (BattleAIMove aiMove in _moves)
                                {
                                    otherMove = aiMove;
                                    if (move.UnitHexSprite.Unit != otherMove.UnitHexSprite.Unit)
                                    {
                                        int spacing = (HexGeometry.DeltaHexToRadius(move.X, move.Y, otherMove.X, otherMove.Y) * 4) - otherMove.UnitHexSprite.Unit.MovePoints;
                                        if (spacing < 4)
                                        {
                                            spacing = 4;
                                        }

                                        int bonus = otherMove.UnitHexSprite.Unit.Moves * (otherMove.Value / (spacing * 10));
                                        int unitIndex = _units.IndexOf(otherMove.UnitHexSprite.Unit);
                                        if (bonuses[unitIndex] < bonus)
                                        {
                                            bonuses[unitIndex] = bonus;
                                        }
                                    }
                                }

                                j = 0;
                                int lastUnitIndex = _units.Count - 1;
                                for (; j <= lastUnitIndex; j += 1)
                                {
                                    if (move.GroupValue is > -GroupBonusLimit and < GroupBonusLimit)
                                    {
                                        int bonus = bonuses[j];
                                        move.GroupValue += bonus;
                                    }
                                }
                            }

                            _unitIndex += 1;
                            _unitLimit += 1;
                        }

                        if (_unitIndex >= _moves.Count)
                        {
                            _currentMove = NextTurnStep();
                        }

                        _unitLimit = 0;
                    }
                    catch (Exception exception)
                    {
                        EndTurnOnFailure(exception, dialogText: "Error during Build Group Bonuses");
                    }

                    break;
                case TurnStep.AddGroupBonuses:
                    try
                    {
                        i = 0;
                        int last = _units.Count - 1;
                        for (; i <= last; i += 1)
                        {
                            unit = _units[i];
                            if (unit.Troop is Hero && _heroMoves == 0 && unit.MovePoints > 0)
                            {
                                int hexY = unit.UnitHexSprite.HexY;
                                int ownSafety = UnitSafe(unit, unit.UnitHexSprite.HexX, hexY);
                                value = ownSafety;
                                int bestSafety = ownSafety;
                                int bestAllyIndex = -1;
                                j = 0;
                                int limit = _units.Count - 1;
                                for (; j <= limit; j += 1)
                                {
                                    target = _units[j];
                                    if (unit != target)
                                    {
                                        int targetHexY = target.UnitHexSprite.HexY;
                                        int allySafety = UnitSafe(unit, target.UnitHexSprite.HexX, targetHexY);
                                        if (allySafety > bestSafety)
                                        {
                                            bestAllyIndex = j;
                                            bestSafety = allySafety;
                                        }
                                    }
                                }

                                if (bestSafety > value)
                                {
                                    using CombatMoveControlSettings settings = new(null) { Holder = Creator.CreationHolder() };
                                    // AoWTC.pas:1981 starts the path at (X, X) (docs/specs/deviations.md section 151).
                                    int sourceY = GateSwitches.EmulateOriginalBugs ? unit.UnitHexSprite.HexX : unit.UnitHexSprite.HexY;
                                    settings.SetSourcePosition(unit.UnitHexSprite.HexX, sourceY, 0);
                                    int destinationHexY = _units[bestAllyIndex].UnitHexSprite.HexY;
                                    settings.SetDestinationPosition(_units[bestAllyIndex].UnitHexSprite.HexX, destinationHexY, 0);
                                    settings.ArmyHexSprite = unit.UnitHexSprite;
                                    settings.MoveFlags = CombatMoveModes.Melee | CombatMoveModes.Move | CombatMoveModes.Wall;
                                    settings.MovePointTable = unit.Troop.CreateMovePointTable();
                                    settings.Player = unit.Player;
                                    Creator.Engine.CombatMap.MoveControl.ProcessMove(settings);
                                    if (settings.Path.Count > 2)
                                    {
                                        settings.Path.Delete(0);
                                        PathStep stepForY = settings.Path[0];
                                        CreateMove(BattleAIMoveType.Move, settings.Path[0].Location.X, stepForY.Location.Y, evaluation: bestSafety, ability: AbilityId.Walking, spell: null, unit: unit, target: null);
                                    }
                                }
                                else
                                {
                                    if (_side == CombatSideIndex.Attacker)
                                    {
                                        unit.CanFlee = true;
                                    }
                                }
                            }
                        }

                        if (_side == CombatSideIndex.Attacker)
                        {
                            i = 0;
                            int limit = _units.Count - 1;
                            for (; i <= limit; i += 1)
                            {
                                unit = _units[i];
                                // AoWTC.pas:1997 gives the move for FFlee or FCanFlee. A siege shooter keeps out of the side-wide flag (issue 415).
                                if ((unit.Troop is not Hero || _heroMoves == 0 || (unit.Troop is Hero && _units.Count == 1)) && unit.IsEnabled && !unit.IsLocked() && unit.MovePoints > 0 && ((_flee && !IsSiegeShooter(unit)) || unit.CanFlee))
                                {
                                    foreach (World.FleeLocation location in Creator.Engine.CombatMap.FleeLocations)
                                    {
                                        int hexY = unit.UnitHexSprite.HexY;
                                        int hexY2 = location.HexY;
                                        int distance = HexGeometry.DeltaHexToRadius(location.HexX, hexY2, unit.UnitHexSprite.HexX, hexY);
                                        int hexY3 = location.HexY;
                                        CreateMove(BattleAIMoveType.Move, location.HexX, hexY3, evaluation: FleeMoveValueBase - (distance * 10), ability: AbilityId.Walking, spell: null, unit: unit, target: null);
                                    }
                                }
                            }
                        }

                        i = 0;
                        while (i < _moves.Count)
                        {
                            move = _moves[i];
                            switch (move.MoveType)
                            {
                                case BattleAIMoveType.Fake:
                                    _moves.RemoveAt(i);
                                    break;
                                case BattleAIMoveType.Move:
                                case BattleAIMoveType.Touch:
                                case BattleAIMoveType.Melee:
                                case BattleAIMoveType.Ranged:
                                case BattleAIMoveType.MoveRanged:
                                case BattleAIMoveType.WallTouch:
                                case BattleAIMoveType.WallRanged:
                                default:
                                    {
                                        if (move.Value is > -BattleMoveValueLimit and < BattleMoveValueLimit)
                                        {
                                            move.Value += move.GroupValue / 4;
                                        }

                                        i += 1;
                                    }

                                    break;
                            }
                        }

                        i = 1;
                        int lastMoveIndex = _moves.Count - 1;
                        for (; i <= lastMoveIndex; i += 1)
                        {
                            move = _moves[i];
                            j = 0;
                            int insertIndex = -1;
                            while (j < i)
                            {
                                otherMove = _moves[j];
                                if (move.Value > otherMove.Value)
                                {
                                    insertIndex = j;
                                    j = i;
                                }
                                else
                                {
                                    j += 1;
                                }
                            }

                            if (insertIndex > -1)
                            {
                                if (i != insertIndex)
                                {
                                    BattleAIMove relocated = _moves[i];
                                    _moves.RemoveAt(i);
                                    _moves.Insert(insertIndex, item: relocated);
                                }
                            }
                        }

                        _currentMove = NextTurnStep();
                    }
                    catch (Exception exception)
                    {
                        EndTurnOnFailure(exception, dialogText: "Error during Add Group Bonuses");
                    }

                    break;
                case TurnStep.PickMove:
                    try
                    {
                        bool moved = false;
                        int terrainCost;
                        while (_moves.Count > 0 && !moved)
                        {
                            move = _moves[0];
                            int pathCost;
                            MovePath movePath;
                            int? movePoints = null;
                            try
                            {
                                movePoints = move.UnitHexSprite.Unit.MovePoints;
                                switch (move.MoveType)
                                {
                                    case BattleAIMoveType.Move:
                                    case BattleAIMoveType.MoveRanged:
                                        {
                                            TacticalBattleUnitHexSprite tacticalBattleUnitHexSprite = move.UnitHexSprite;
                                            if ((move.UnitHexSprite.Unit.Troop is Hero || (_side == CombatSideIndex.Attacker && Creator.Engine.CombatMap.Round == 1)) && move.UnitHexSprite.Unit.MovePoints > _minMoves)
                                            {
                                                move.UnitHexSprite.Unit.MovePoints = _minMoves;
                                            }

                                            using CombatMoveControlSettings settings = new(null) { Holder = Creator.CreationHolder() };
                                            int hexLevel = tacticalBattleUnitHexSprite.HexLevel;
                                            int hexY = tacticalBattleUnitHexSprite.HexY;
                                            settings.SetSourcePosition(tacticalBattleUnitHexSprite.HexX, hexY, hexLevel);
                                            settings.SetDestinationPosition(move.X, move.Y, 0);
                                            settings.ArmyHexSprite = move.UnitHexSprite;
                                            settings.MoveFlags = move.MoveType == BattleAIMoveType.MoveRanged || CombatObject.MeleeDamageTypes(move.UnitHexSprite.Unit) == DamageTypes.None
                                                ? CombatMoveModes.MoveRanged
                                                : CombatMoveModes.Melee;

                                            CombatMap findOwnedChildCombatMap = Creator.Engine.CombatMap;
                                            if (findOwnedChildCombatMap.Combat.CombatData.WallType != 0)
                                            {
                                                if (!(findOwnedChildCombatMap.Combat.CombatData.WallBreached && findOwnedChildCombatMap.MapContainer.MapLevels[0].Field[move.X, move.Y].FindOwnedChild(CityWall.ClassId) is null && findOwnedChildCombatMap.MapContainer.MapLevels[0].Field[move.X, move.Y].FindOwnedChild(2_229_510) is null))
                                                {
                                                    if (!_ignoreWalls || !ChargeFromPosition(move.UnitHexSprite.Unit.Position >>> 4) || _side == CombatSideIndex.Attacker)
                                                    {
                                                        settings.MoveFlags |= CombatMoveModes.Wall;
                                                    }
                                                }
                                            }

                                            settings.MovePointTable = move.UnitHexSprite.Unit.Troop.CreateMovePointTable();
                                            settings.Player = move.UnitHexSprite.Unit.Player;
                                            findOwnedChildCombatMap.MoveControl.ProcessMove(settings);
                                            if (settings.Path.Count < 2 && !settings.MoveFlags.Contains(CombatMoveModes.Wall))
                                            {
                                                settings.MoveFlags |= CombatMoveModes.Wall;
                                                Creator.Engine.CombatMap.MoveControl.ProcessMove(settings);
                                            }

                                            CombatMap mapContainerCombatMap = Creator.Engine.CombatMap;
                                            cityWall = mapContainerCombatMap.MapContainer.MapLevels[0].Field[move.X, move.Y].FindOwnedChild<CityWall>(CityWall.ClassId) ?? mapContainerCombatMap.MapContainer.MapLevels[0].Field[move.X, move.Y].FindOwnedChild(2_229_510) as CityWall;
                                            if (settings.Path.Count == 2 && move.MoveType == BattleAIMoveType.MoveRanged && cityWall is not null)
                                            {
                                                // AoWTC.pas:2057 spends the move points and does not step onto the wall.
                                                move.UnitHexSprite.Unit.MovePoints = 0;
                                            }
                                            else
                                            {
                                                if (settings.Path.Count > 1)
                                                {
                                                    movePath = settings.Path;
                                                    (pathCost, terrainCost) = MakeTerrainPath(settings, path: movePath, move.UnitHexSprite.Unit, ignore: null, freeStrikes: false, findWalls: false, cost: 0);
                                                    if (movePath.Count > 1 && pathCost > -1)
                                                    {
                                                        if (movePath[^2].MoveCost > 0 && movePath[^2].MoveCost <= move.UnitHexSprite.Unit.MovePoints)
                                                        {
                                                            if (move.MoveType == BattleAIMoveType.MoveRanged)
                                                            {
                                                                value = movePath.PositionToMovePoints(0);
                                                                if (value < move.UnitHexSprite.Unit.MovePoints)
                                                                {
                                                                    move.UnitHexSprite.Unit.MovePoints = value;
                                                                }
                                                            }

                                                            value = movePath.MovePointsToPosition(move.UnitHexSprite.Unit.MovePoints);
                                                            value = movePath.PositionToMovePoints(value);
                                                            if (value > 0 && value < move.UnitHexSprite.Unit.MovePoints)
                                                            {
                                                                move.UnitHexSprite.Unit.MovePoints = value;
                                                            }

                                                            // { Original repeats X. }
                                                            Creator.Engine.OutputDebugString($"AI moves to X: {move.X.ToString(CultureInfo.InvariantCulture)} Y: {move.X.ToString(CultureInfo.InvariantCulture)}");
                                                            moved = TacticalBattleUnit.MoveCombatUnit(move.UnitHexSprite.Unit, path: movePath);
                                                            if (CameraFollowsAIUnit(move.UnitHexSprite.Unit))
                                                            {
                                                                int unitHexSpriteHexY = move.UnitHexSprite.HexY;
                                                                int hexX = move.UnitHexSprite.HexX;
                                                                Creator.Engine.CombatMap.CenterViewTo(hexX, unitHexSpriteHexY, 0);
                                                            }
                                                        }
                                                        else
                                                        {
                                                            move.UnitHexSprite.Unit.MovePoints = 0;
                                                        }
                                                    }
                                                }
                                            }
                                        }

                                        break;
                                    case BattleAIMoveType.Melee:
                                        {
                                            using CombatMoveControlSettings settings = new(null) { Holder = Creator.CreationHolder() };
                                            int sourceHexY = move.UnitHexSprite.HexY;
                                            settings.SetSourcePosition(move.UnitHexSprite.HexX, sourceHexY, 0);
                                            settings.SetDestinationPosition(move.X, move.Y, 0);
                                            settings.ArmyHexSprite = move.UnitHexSprite;
                                            settings.MoveFlags = CombatMoveModes.Melee;
                                            settings.MovePointTable = move.UnitHexSprite.Unit.Troop.CreateMovePointTable();
                                            settings.Player = move.UnitHexSprite.Unit.Player;
                                            Creator.Engine.CombatMap.MoveControl.ProcessMove(settings);
                                            if (settings.Path.Count > 1)
                                            {
                                                movePath = settings.Path;
                                                (pathCost, terrainCost) = MakeTerrainPath(settings, path: movePath, move.UnitHexSprite.Unit, ignore: null, freeStrikes: false, findWalls: false, cost: 1);
                                                if (movePath.Count > 1 && pathCost > -1)
                                                {
                                                    if (movePath[^2].MoveCost <= move.UnitHexSprite.Unit.MovePoints)
                                                    {
                                                        // { Original repeats X in the debug text. }
                                                        Creator.Engine.OutputDebugString($"AI melees at X: {move.X.ToString(CultureInfo.InvariantCulture)} Y: {move.X.ToString(CultureInfo.InvariantCulture)}");
                                                        moved = move.UnitHexSprite.MeleeMoveTacticalBattle(movePath);
                                                        if (CameraFollowsAIUnit(move.UnitHexSprite.Unit))
                                                        {
                                                            int hexY = move.UnitHexSprite.HexY;
                                                            int hexX = move.UnitHexSprite.HexX;
                                                            Creator.Engine.CombatMap.CenterViewTo(hexX, hexY, 0);
                                                        }
                                                    }
                                                }
                                            }
                                        }

                                        break;
                                    case BattleAIMoveType.Touch:
                                        {
                                            aiInfo = Creator.Engine.GamePack.AbilityControl[move.Ability].GetCombatInfo(move.UnitHexSprite.Unit.Troop, info: aiInfo);
                                            using CombatMoveControlSettings settings = new(null) { Holder = Creator.CreationHolder() };
                                            int sourceHexY = move.UnitHexSprite.HexY;
                                            settings.SetSourcePosition(move.UnitHexSprite.HexX, sourceHexY, 0);
                                            settings.SetDestinationPosition(move.X, move.Y, 0);
                                            settings.ArmyHexSprite = move.UnitHexSprite;
                                            settings.MoveFlags = CombatMoveModes.Melee;
                                            if (aiInfo.DamageTypes.Contains(DamageTypes.Wall))
                                            {
                                                settings.MoveFlags |= CombatMoveModes.WallCrushing;
                                            }

                                            settings.MovePointTable = move.UnitHexSprite.Unit.Troop.CreateMovePointTable();
                                            settings.Player = move.UnitHexSprite.Unit.Player;
                                            move.UnitHexSprite.SelectedAbility = move.Ability.Value;
                                            Creator.Engine.CombatMap.MoveControl.ProcessMove(settings);
                                            if (settings.Path.Count > 1)
                                            {
                                                movePath = settings.Path;
                                                (pathCost, terrainCost) = MakeTerrainPath(settings, path: movePath, move.UnitHexSprite.Unit, ignore: null, freeStrikes: false, findWalls: false, cost: 1);
                                                if (movePath.Count > 1 && pathCost > -1)
                                                {
                                                    if (movePath[^2].MoveCost <= move.UnitHexSprite.Unit.MovePoints)
                                                    {
                                                        move.UnitHexSprite.SelectedAbility = move.Ability.Value;
                                                        // { Original repeats X in the debug text. }
                                                        Creator.Engine.OutputDebugString($"AI touches at X: {move.X.ToString(CultureInfo.InvariantCulture)} Y: {move.X.ToString(CultureInfo.InvariantCulture)}");
                                                        moved = move.UnitHexSprite.AbilityTouchMoveTacticalBattle(movePath);
                                                        if (CameraFollowsAIUnit(move.UnitHexSprite.Unit))
                                                        {
                                                            int hexY = move.UnitHexSprite.HexY;
                                                            int hexX = move.UnitHexSprite.HexX;
                                                            Creator.Engine.CombatMap.CenterViewTo(hexX, hexY, 0);
                                                        }
                                                    }
                                                }
                                            }
                                        }

                                        break;
                                    case BattleAIMoveType.Ranged:
                                        move.UnitHexSprite.SelectedAbility = move.Ability.Value;
                                        move.UnitHexSprite.SelectedSpell = SpellIdExtensions.ToOriginal(move.Spell);
                                        // { Original repeats X in the debug text. }
                                        Creator.Engine.OutputDebugString($"AI range-attacks X: {move.X.ToString(CultureInfo.InvariantCulture)} Y: {move.X.ToString(CultureInfo.InvariantCulture)}");
                                        moved = move.UnitHexSprite.AbilityRangedTacticalBattle(move.X, move.Y);
                                        if (CameraFollowsAIUnit(move.UnitHexSprite.Unit))
                                        {
                                            int hexY = move.UnitHexSprite.HexY;
                                            int hexX = move.UnitHexSprite.HexX;
                                            Creator.Engine.CombatMap.CenterViewTo(hexX, hexY, 0);
                                        }

                                        break;
                                    case BattleAIMoveType.Fake:
                                    case BattleAIMoveType.WallTouch:
                                    case BattleAIMoveType.WallRanged:
                                    default:
                                        break;
                                }
                            }
                            catch (Exception exception)
                            {
                                // The move that failed is dropped and the next one is tried. A failure after the
                                // move sent its event leaves that event, and the turn waits for it. Without an
                                // event the unit gets back the move points that the move took before it failed.
                                ReportFailure(exception, dialogText: "Error during Pick Move");
                                move.UnitHexSprite.SelectedAbility = -1;
                                move.UnitHexSprite.SelectedSpell = -1;
                                CombatMap combatMap = Creator.Engine.CombatMap;
                                moved = moved || !Creator.Engine.StrategicMap.TokenManager.PlayerReady(combatMap.CurrentPlayer);
                                if (!moved && movePoints is int movePointsBefore)
                                {
                                    move.UnitHexSprite.Unit.MovePoints = movePointsBefore;
                                }
                            }
                            _moves.RemoveAt(0);
                        }

                        if (!moved)
                        {
                            Status = AIStatus.Done;
                        }

                        _moves.Clear();
                        _currentMove = TurnStep.CreateUnitList;
                    }
                    catch (Exception exception)
                    {
                        EndTurnOnFailure(exception, dialogText: "Error during Pick Move");
                    }

                    break;
                default:
                    break;
            }
        }
    }

    public enum AIStatus : byte
    {
        Idle = 0, Busy = 1, Done = 2
    }
}
