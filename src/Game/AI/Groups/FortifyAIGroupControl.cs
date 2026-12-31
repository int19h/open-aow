// Translated from MainAG.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Draw;

using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Rtl;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.AI.Groups;

// city location, enemy strength, required strength, target selector
public class FortifyAIGroupControl : AIGroupControl
{
    private const int RequiredStrengthLimit = 50_000;
    private const int FortifyTargetPriorityFactor = 10;
    private const int MovePointPenaltyFactor = -2;
    private const int LateStartDayLimit = 29;
    private const int StrengthStartDayLimit = 5;
    private const int StrengthDayStep = 5;
    private const int StrengthPerDayStep = 5_000;
    private const int EarlyStrengthDays = 10;
    private const double ArmyStrengthFactor = 0.1;

    private MapCoordinate _fortifyLocation;
    private int _enemyStrength;
    private int _requiredStrength;
    private readonly AIGroupTargetSelector _targetSelector;

    // MainAG.pas:262
    public override void Dispose()
    {
        _targetSelector.Dispose();
        base.Dispose();
    }

    // MainAG.pas:256
    public FortifyAIGroupControl(CustomNode? owner) : base(owner)
        => _targetSelector = new AIGroupTargetSelector(null) { Holder = CreationHolder() };

    // MainAG.pas:278
    public override void TargetFoundEvent(AIGroupTargetFinder sender, AIGroupControlTarget target)
    {
        switch (sender.Selector.TargetInfo.Mode)
        {
            case AITargetMode.Fortify:
                base.TargetFoundEvent(sender, target);
                break;
            case AITargetMode.AttackArmies:
                base.TargetFoundEvent(sender, target);
                break;
            case AITargetMode.Attack:
                base.TargetFoundEvent(sender, target);
                break;
            case AITargetMode.Raid:
            case AITargetMode.Recruit:
            case AITargetMode.Produce:
            case AITargetMode.Hunt:
            case AITargetMode.Defend:
            case AITargetMode.GuardArea:
            default:
                break;
        }
    }

    // MainAG.pas:407
    public override void ProcessStates()
    {
        int targetIndex;
        City? city;
        switch (_step)
        {
            case Step.FindFortifySites:
                StartPlugin(new AIGroupTargetFinder(null) { Holder = CreationHolder() }, setup: finder =>
                {
                    _ = finder.Setup(this);
                    AITargetInfo targetInfo = finder.Selector.TargetInfo;
                    targetInfo.Mode = AITargetMode.Fortify;
                    finder.Selector.TargetInfo = targetInfo;
                    finder.Mode |= AIGroupTargetFinderModes.CalculateMovePathBfs;
                    finder.Range = 12;
                });
                Enter(Step.ScoreSurroundingEnemies);
                break;
            case Step.ScoreSurroundingEnemies:
                // FindIndex returns -1 where the loop left the count. Status.Contains reads the set.
                targetIndex = Targets.FindIndex(static target => !target.Status.Contains(AIGroupTargetFlags.Done));
                if (targetIndex >= 0)
                {
                    int surroundingEnemyStrength = GetSurroundingEnemyStrength(Targets[targetIndex].Location, radius: 70);
                    Targets[targetIndex].DataA = surroundingEnemyStrength;
                    AIGroupControlTarget target = Targets[targetIndex];
                    Targets[targetIndex].Status = target.Status | AIGroupTargetFlags.Done;
                }
                else
                {
                    Enter(Step.ChooseFortifySite);
                }

                break;
            case Step.ChooseFortifySite:
                _ = Targets.Validate();
                AIGroupControlTarget? newTarget = null;
                targetIndex = Targets.IndexOfMapCoordinate(Location);
                AIGroupControlTarget? currentTarget = targetIndex == -1 ? null : Targets[targetIndex];

                {
                    targetIndex = 0;
                    int last = Targets.Count - 1;
                    for (; targetIndex <= last; targetIndex += 1)
                    {
                        AIGroupControlTarget targetData = Targets[targetIndex];
                        AIGroupControlTarget targetMovePoints = Targets[targetIndex];
                        Targets[targetIndex].DataB = (targetData.Data.Priority * FortifyTargetPriorityFactor) + (targetMovePoints.MovePoints * MovePointPenaltyFactor);
                        int excess = Targets[targetIndex].DataA - StrengthMax;
                        if (excess > 0)
                        {
                            AIGroupControlTarget target = Targets[targetIndex];
                            target.DataB -= excess >>> 4;
                        }

                        excess = Targets[targetIndex].PathStrength;
                        if (excess > 0)
                        {
                            AIGroupControlTarget target = Targets[targetIndex];
                            target.DataB -= excess >>> 3;
                        }

                        if (Targets[targetIndex].Location != Location)
                        {
                            AIGroupControlTarget targetLocation = Targets[targetIndex];
                            ArmyHexSprite? army = Engine.StrategicMap.MapContainer.GetFieldMapCoordinate(targetLocation.Location).FindArmyHexSprite();
                            if (army is not null)
                            {
                                int count = army.Army.Units.Count;
                                AIGroupControlTarget target = Targets[targetIndex];
                                target.DataB -= count << 2;
                            }
                        }
                    }
                }

                Targets.SortOnPriority();
                if (Targets.Count != 0 && Targets[0] != currentTarget)
                {
                    Targets.SortOnDataB();
                    bool isBetterTarget = currentTarget is null;
                    if (!isBetterTarget)
                    {
                        AIGroupControlTarget target = Targets[0];
                        isBetterTarget = currentTarget!.Data.Priority < target.Data.Priority;
                    }

                    newTarget = isBetterTarget ? Targets[0] : currentTarget;
                }

                _fortifyLocation = newTarget is not null && newTarget != currentTarget
                    ? newTarget.Location
                    : currentTarget is not null ? currentTarget.Location : MapCoordinate.None;

                Enter(Step.MeasureEnemyAtSite);
                break;
            case Step.MeasureEnemyAtSite:
                _enemyStrength = _fortifyLocation == MapCoordinate.None
                    ? GetSurroundingEnemyStrength(Location, radius: 70)
                    : GetSurroundingEnemyStrength(_fortifyLocation, radius: 70);

                UpdateRequiredStrength();
                Enter(Step.FindRecruits);
                break;
            case Step.FindRecruits:
                StartPlugin(new AIRecruitmentGroupFinder(null) { Holder = CreationHolder() }, setup: recruitment => _ = recruitment.Setup(this));
                Enter(Step.FindProduction);
                break;
            case Step.FindProduction:
                ProductionLocations.Clear();
                StartPlugin(new AIProductionLocationFinder(null) { Holder = CreationHolder() }, setup: productionFinder =>
                {
                    _ = productionFinder.Setup(this);
                    productionFinder.Selector.MovePointsMax = 24;
                });
                Enter(Step.RecruitIfShort);
                break;
            case Step.RecruitIfShort:
                if (RecruitmentGroups.Count != 0 && _requiredStrength > StrengthMax)
                {
                    StartPlugin(new AIGroupRecruitControl(null) { Holder = CreationHolder() }, setup: recruit =>
                    {
                        _ = recruit.Setup(this);
                        int strengthMax = Group.Productions.GetStrengthMax(AbilityRules.AllDamageTypes & ~DamageTypes.Wall);
                        recruit.RecruitStrength = _requiredStrength - (strengthMax + StrengthMax);
                        recruit.Mode = AIGroupRecruitControlMode.AutoRecruit;
                    });
                    Enter(Step.ForceRecruitIfShort);
                }
                else
                {
                    Enter(Step.FindArmiesNearSite);
                }

                break;
            case Step.ForceRecruitIfShort:
                _ = RecruitmentGroups.Validate(this);
                if (StrengthMax < _requiredStrength && RecruitmentGroups.Count != 0)
                {
                    StartPlugin(new AIGroupRecruitControl(null) { Holder = CreationHolder() }, setup: recruit =>
                    {
                        _ = recruit.Setup(this);
                        int strengthMax = Group.Productions.GetStrengthMax(AbilityRules.AllDamageTypes & ~DamageTypes.Wall);
                        recruit.RecruitStrength = _requiredStrength - (strengthMax + StrengthMax);
                        recruit.Mode = AIGroupRecruitControlMode.ForceRecruit;
                    });
                }

                Enter(Step.FindArmiesNearSite);
                break;
            case Step.FindArmiesNearSite:
                if (StrengthMax >= _enemyStrength && Group.HasAdjacentArmy())
                {
                    Targets.Clear();
                    StartPlugin(new AIGroupTargetFinder(null) { Holder = CreationHolder() }, setup: finder =>
                    {
                        _ = finder.Setup(this);
                        AITargetInfo targetInfo = finder.Selector.TargetInfo;
                        targetInfo.Mode = AITargetMode.AttackArmies;
                        finder.Selector.TargetInfo = targetInfo;
                        finder.Selector.MovePointsMax = 55;
                        finder.Selector.SourceLocation = _fortifyLocation == MapCoordinate.None ? Location : _fortifyLocation;

                        finder.Mode |= AIGroupTargetFinderModes.CalculateMovePathBfs;
                        finder.Range = 12;
                    });
                    Enter(Step.SelectArmyNearSite);
                }
                else
                {
                    Enter(StrengthMax < _enemyStrength ? Step.MoveToFortifySite : Step.DefendIfStrong);
                }

                break;
            case Step.SelectArmyNearSite:
                if (Targets.Count >= 1)
                {
                    if (Targets.Count == 1 || FortifyCity() is null || CanBreachWall())
                    {
                        _ = _targetSelector.Setup(this);
                        _targetSelector.PathStrengthFactor = (float)1.5;
                        _targetSelector.CurrentPathStrengthFactor = (float)1.3;
                        _targetSelector.Superiority = (float)1.6;
                        _targetSelector.NearSuperiority = (float)1.4;
                        _targetSelector.Mode &= ~AIGroupTargetingModes.MultiTargets;
                        ActivatePlugin(_targetSelector);
                        Enter(Step.AfterArmyNearSite);
                    }
                    else
                    {
                        Enter(Step.MoveToFortifySite);
                    }
                }
                else
                {
                    Enter(Step.AskDefenseDuringMigration);
                }

                break;
            case Step.AfterArmyNearSite:
                if (_targetSelector.TargetStatus == AIGroupTargetingStatus.TargetConquered)
                {
                    Enter(Step.FindArmiesNearSite);
                }
                else
                {
                    if (_fortifyLocation != MapCoordinate.None)
                    {
                        SetupME();
                        ExecuteME(_fortifyLocation.X, _fortifyLocation.Y, mapLevel: _fortifyLocation.MapLevel);
                    }

                    Enter(Step.OpenFortify);
                }

                break;
            case Step.AskDefenseDuringMigration:
                city = Engine.StrategicMap.MapContainer.GetFieldMapCoordinate(Location).FindNoneTransparentHexSprite<City>();
                if (city is not null && city.ActiveAction == CityAction.Migrate)
                {
                    StartPlugin(new AIGroupDefenseControl(null)
                    {
                        Holder = CreationHolder(),
                        DefendMode = AIGroupDefenseControl.GroupDefendMode.Custom,
                    });
                }

                Enter(Step.FindStructuresGemsAndArmies);
                break;
            case Step.FindStructuresGemsAndArmies:
                Targets.Clear();
                StartPlugin(new AIGroupTargetFinder(null) { Holder = CreationHolder() }, setup: finder =>
                {
                    _ = finder.Setup(this);
                    AITargetInfo targetInfo = finder.Selector.TargetInfo;
                    targetInfo.Mode = AITargetMode.Attack;
                    finder.Selector.TargetInfo = targetInfo;
                    finder.Selector.MovePointsMax = 55;
                    finder.Selector.SourceLocation = _fortifyLocation == MapCoordinate.None ? Location : _fortifyLocation;

                    finder.Mode |= AIGroupTargetFinderModes.CalculateMovePathBfs;
                    finder.Range = 12;
                });
                Enter(Step.SelectStructuresGemsAndArmies);
                break;
            case Step.SelectStructuresGemsAndArmies:
                if (Targets.Count >= 1)
                {
                    _ = _targetSelector.Setup(this);
                    _targetSelector.PathStrengthFactor = (float)1.5;
                    _targetSelector.CurrentPathStrengthFactor = (float)1.3;
                    _targetSelector.Superiority = (float)1.6;
                    _targetSelector.NearSuperiority = (float)1.4;
                    _targetSelector.Mode &= ~AIGroupTargetingModes.MultiTargets;
                    ActivatePlugin(_targetSelector);
                    Enter(Step.AfterStructuresGemsAndArmies);
                }
                else
                {
                    Enter(Step.MoveToFortifySite);
                }

                break;
            case Step.AfterStructuresGemsAndArmies:
                if (_targetSelector.TargetStatus == AIGroupTargetingStatus.TargetConquered)
                {
                    Enter(Step.AskDefenseDuringMigration);
                }
                else
                {
                    if (_fortifyLocation != MapCoordinate.None && _targetSelector.TargetStatus is not (AIGroupTargetingStatus.SettingUpTarget or AIGroupTargetingStatus.ExecutingTarget))
                    {
                        SetupME();
                        ExecuteME(_fortifyLocation.X, _fortifyLocation.Y, mapLevel: _fortifyLocation.MapLevel);
                    }

                    Enter(Step.OpenFortify);
                }

                break;
            case Step.DefendIfStrong:
                if (StrengthMax >= _enemyStrength)
                {
                    city = Engine.StrategicMap.MapContainer.GetFieldMapCoordinate(Location).FindNoneTransparentHexSprite<City>();
                    if (city is not null && city.ActiveAction == CityAction.Migrate)
                    {
                        StartPlugin(new AIGroupDefenseControl(null)
                        {
                            Holder = CreationHolder(),
                            DefendMode = AIGroupDefenseControl.GroupDefendMode.Custom,
                        });
                    }
                }

                Enter(Step.MoveToFortifySite);
                break;
            case Step.MoveToFortifySite:
                if (_fortifyLocation == MapCoordinate.None)
                {
                    SetupME();
                    ExecuteME(Location.X, Location.Y, mapLevel: Location.MapLevel);
                }
                else
                {
                    SetupME();
                    ExecuteME(_fortifyLocation.X, _fortifyLocation.Y, mapLevel: _fortifyLocation.MapLevel);
                }

                Enter(Step.OpenFortify);
                break;
            case Step.StayWhileCityMigrates:
                SetupME();
                ExecuteME(Location.X, Location.Y, mapLevel: Location.MapLevel);
                Enter(Step.OpenFortify);
                break;
            case Step.OpenFortify:
                if (FortifyCity() is not null)
                {
                    Enter(Step.BuildWall);
                }
                else
                {
                    Done();
                }

                break;
            case Step.BuildWall:
                city = FortifyCity();
                if (city is not null && city.Production.Status == ProductionControlStatus.Idle)
                {
                    if (city.WallType == 0)
                    {
                        if (city.FortifyCost() is { } fortifyCost && Engine.StrategicMap.Players[Group.Player].AIBudget.RequestExpense(fortifyCost, mana: 0))
                        {
                            if (city.Fortify(false) && city.FortifyCost() is { } paidCost)
                            {
                                _ = Engine.StrategicMap.Players[Group.Player].AIBudget.ExpenseMade(paidCost, mana: 0);
                            }
                        }
                    }
                    else
                    {
                        if (city.WallType == 1 && Engine.StrategicMap.Day > LateStartDayLimit)
                        {
                            if (city.FortifyCost() is { } fortifyCost && Engine.StrategicMap.Players[Group.Player].AIBudget.RequestExpense(fortifyCost, mana: 0))
                            {
                                if (city.Fortify(false) && city.FortifyCost() is { } paidCost)
                                {
                                    _ = Engine.StrategicMap.Players[Group.Player].AIBudget.ExpenseMade(paidCost, mana: 0);
                                }
                            }
                        }
                    }
                }

                Enter(Step.FindMoreProduction);
                break;
            case Step.FindMoreProduction:
                if (Group.Productions.GetStrengthMax(AbilityRules.AllDamageTypes & ~DamageTypes.Wall) + StrengthMax < _requiredStrength)
                {
                    ProductionLocations.Clear();
                    StartPlugin(new AIProductionLocationFinder(null) { Holder = CreationHolder() }, setup: productionFinder =>
                    {
                        _ = productionFinder.Setup(this);
                        productionFinder.Selector.MovePointsMax = 24;
                    });
                    Enter(Step.ProduceUpToStrength);
                }
                else
                {
                    Enter(Step.ProduceUpToStrength);
                }

                break;
            case Step.ProduceUpToStrength:
                if (ProductionLocations.Count > 0)
                {
                    StartPlugin(new AIGroupProductionControl(null) { Holder = CreationHolder() }, setup: produce =>
                    {
                        _ = produce.Setup(this);
                        int strengthMax = Group.Productions.GetStrengthMax(AbilityRules.AllDamageTypes & ~DamageTypes.Wall);
                        produce.ProduceStrength = _requiredStrength - (strengthMax + StrengthMax);
                        produce.Mode = AIGroupProductionControlMode.AutoProduce;
                    });
                }

                Enter(Step.ReleaseUselessUnits);
                break;
            case Step.ReleaseUselessUnits:
                switch (Group.TargetType)
                {
                    case AIGroupTargetStatus.None:
                    case AIGroupTargetStatus.Idle:
                        MakeUselessUnitsPassive();
                        break;
                    case AIGroupTargetStatus.Setup:
                    case AIGroupTargetStatus.Execute:
                    default:
                        break;
                }

                Enter(Step.Finish);
                break;
            case Step.Finish:
                Done();
                break;
            default:
                break;
        }
    }

    // MainAG.pas:275
    public override bool Split() => false;

    // MainAG.pas:268
    public City? FortifyCity()
    {
        return _fortifyLocation != MapCoordinate.None
            ? Engine.StrategicMap.MapContainer.GetFieldMapCoordinate(_fortifyLocation).FindNoneTransparentHexSprite<City>()
            : null;
    }

    // MainAG.pas:287
    public int GetSurroundingEnemyStrength(MapCoordinate location, int radius)
    {
        using MoveControlSettings settings = new(null) { Player = Group.Player, Holder = CreationHolder() };
        settings.Mode |= MoveModes.LogProcessedMapFields | MoveModes.AI;
        settings.SetSourcePosition(location);
        settings.MovePointsMax = radius;
        settings.ArmyHexSprite = null;
        settings.SelectedUnits = default;
        int moveTypesIndex = (byte)MoveTypes.Flying;
        settings.MovePointTable = MovementTables.MovePointTables[moveTypesIndex];
        Engine.StrategicMap.MoveControl.ProcessMove(settings);
        BattleFieldInfo info = BattleFieldInfo.SetupBattleFieldInfo(Group.Player, relation: Group.IndependentRelation, requests: BattleFieldInfoRequests.IgnorePassiveIndependents, damageTypes: AbilityRules.AllDamageTypes & ~DamageTypes.Wall);
        info.FriendlyRelations = DiplomaticRelations.None;
        BattleFieldStrength totalStrength = default;
        for (int i = settings.ProcessedMapFields.Count - 1; i >= 0; i--)
        {
            // The index is below the count, and the move control lists only fields.
            MapField mapField = settings.ProcessedMapFields[i];
            totalStrength += mapField.GetBattleFieldStrength(in info);
        }

        info.FriendlyStrength += totalStrength.FriendlyStrength;
        info.Strength += totalStrength.Strength;
        return info.Strength;
    }

    // MainAG.pas:315
    public void UpdateRequiredStrength()
    {
        _requiredStrength = _enemyStrength;
        int strength;
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Day > StrengthStartDayLimit)
        {
            strength = strategicMap.Day / StrengthDayStep * StrengthPerDayStep;
            if (strength > RequiredStrengthLimit)
            {
                strength = RequiredStrengthLimit;
            }

            if (strength > _enemyStrength)
            {
                _requiredStrength = strength;
            }
        }

        if (_requiredStrength > 0 && strategicMap.Day < EarlyStrengthDays)
        {
            _requiredStrength = Round(_requiredStrength * strategicMap.Day * AIPriorities.EarlyDayStrengthFraction);
        }

        PlayerStatistics statistics = Engine.StrategicMap.Players[Group.Player].Statistics;
        if (statistics.TurnInfo.Count > 0)
        {
            int count = statistics.TurnInfo.Count;
            strength = statistics.TurnInfo[count - 1].ArmyStrength >>> 1;
            if (strength < _requiredStrength)
            {
                _requiredStrength = strength;
            }

            int turnInfoCount = statistics.TurnInfo.Count;
            strength = Round(statistics.TurnInfo[turnInfoCount - 1].ArmyStrength * ArmyStrengthFactor);
            if (strength > RequiredStrengthLimit)
            {
                strength = RequiredStrengthLimit;
            }

            StrategicMap engineStrategicMap = Engine.StrategicMap;
            if (engineStrategicMap.Day < EarlyStrengthDays)
            {
                strength = Round(strength * engineStrategicMap.Day * AIPriorities.EarlyDayStrengthFraction);
            }

            if (strength > _requiredStrength)
            {
                _requiredStrength = strength;
            }
        }
    }

    // MainAG.pas:352
    public void MakeUselessUnitsPassive()
    {
        int excess = StrengthMax - _requiredStrength;
        if (excess > 0)
        {
            UnitUserList units = new(null)
            {
                Holder = CreationHolder()
            };
            UnitUserList passive = new(null) { Holder = CreationHolder() };
            _ = units.AddUnits(Group.Units);
            units.SortChildren<Troop>(CompareFortifyUnits);
            int index = units.Count;
            while (index != 0 && excess > 0)
            {
                index -= 1;
                if (units[index] is not Leader)
                {
                    excess -= units[index].GetStrengthMax(AbilityRules.AllDamageTypes & ~DamageTypes.Wall);
                    if (excess >= 0)
                    {
                        _ = passive.AddUnit(units[index]);
                        _ = units.DeleteUnit(units[index]);
                    }
                }
            }

            if (passive.Count != 0)
            {
                AIGroup group = Engine.StrategicMap.AIGroupManager.CreateGroup(Group.Player, relation: Group.IndependentRelation, behavior: GroupBehavior.Passive);
                _ = group.AddUnits(passive.Units);
            }

            passive.Dispose();
            units.Dispose();
        }
    }

    // MainAG.pas:391
    public bool CanBreachWall()
    {
        int index = Group.Units.Count;
        bool result = Group.Units.GetStrength(DamageType.Wall) != 0;
        while (!result && index != 0)
        {
            index -= 1;
            Troop? troop = Group.Units[index];
            result = troop.GetAbilityEnabled(AbilityId.SpellCasting) && Engine.GamePack.AbilityControl.GetAbility<SpellCastingAbility>(AbilityId.SpellCasting).CanCastBreachWallSpell(troop);
        }

        return result;
    }

    private static int CompareFortifyUnits(Troop firstTroop, Troop secondTroop)
    {
        int firstStrength = firstTroop.GetStrengthMax(AbilityRules.AllDamageTypes & ~DamageTypes.Wall);
        int secondStrength = secondTroop.GetStrengthMax(AbilityRules.AllDamageTypes & ~DamageTypes.Wall);
        if (firstTroop is Leader)
        {
            firstStrength = secondStrength + 16_777_215;
        }
        if (secondTroop is Leader)
        {
            secondStrength += 16_777_215;
        }
        return secondStrength - firstStrength;
    }

    private Step _step;

    private void Enter(Step step)
    {
        _step = step;
        ClearDone();
    }

    protected internal override void Restart() => Enter(Step.FindFortifySites);

    protected internal override void ContinueAfterDefense() => Enter(Step.StayWhileCityMigrates);

    private enum Step
    {
        FindFortifySites,
        ScoreSurroundingEnemies,
        ChooseFortifySite,
        MeasureEnemyAtSite,
        FindRecruits,
        FindProduction,
        RecruitIfShort,
        ForceRecruitIfShort,
        FindArmiesNearSite,
        SelectArmyNearSite,
        AfterArmyNearSite,
        AskDefenseDuringMigration,
        FindStructuresGemsAndArmies,
        SelectStructuresGemsAndArmies,
        AfterStructuresGemsAndArmies,
        DefendIfStrong,
        MoveToFortifySite,
        StayWhileCityMigrates,
        OpenFortify,
        BuildWall,
        FindMoreProduction,
        ProduceUpToStrength,
        ReleaseUselessUnits,
        Finish,
    }
}
