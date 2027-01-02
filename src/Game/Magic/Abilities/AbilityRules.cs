using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Graphics;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiRounding;
namespace Aow.Game.Magic.Abilities;

public static class AbilityRules
{
    // Combat.pas:1832. Grade is this origin minus two for each point of attack over defense.
    private const int DamageGradeOrigin = 10;
    private const int DamageGradeStep = 2;

    // Combat.pas:1860. A roll of this face or higher deals the full damage. The miss faces stop at 1.
    private const int DamageRollFaces = 20;
    private const int DamageRollMissFace = 1;
    private const int DamageRollFullFace = 18;

    // Combat.pas:1845. The divisor of the negative-grade correction. The source writes 19, which is
    // both one past the full-damage face and the last face of the roll.
    private const int DamageCorrectionSpan = 19;
    private const int DamageValueScale = 5;

    // Combat.pas:1885. A target with no priority sorts far below a valued one.
    private const int UnvaluedTargetPenalty = -99_999;

    // AoWAb.PAS:5703. Gold for one road hex.
    private const int RoadHexCost = 10;

    // PlayerC.PAS:2136. Terrible, poor, ok and good are bands of this width. High is everything above the last band.
    private const int MoraleBand = 20;

    // PlayerC.PAS:2229. Tries to place a unit, reset after each success. The inner search is a different count.
    private const int PlacementTries = 50;
    private const int PlacementSearchCount = 20;

    // PlayerC.PAS:2584. Added into the character index before the byte mask.
    private const int EncodeKeyBias = 5;

    // PlayerC.PAS:2574. Degrees in a half turn. The full circle lives in another assembly.
    private const int HalfCircleDegrees = 180;

    // Combat.pas:1930. Defense above this counts as this. It is not the hero stat ceiling.
    private const int LimitedDefenseCap = 10;

    // PlayerC.PAS:2031. Damage icons start at this combat image. The pixel offsets of that icon stay numbers.
    private const int DamageIconOrigin = 10;

    // PlayerC.PAS:2702. Time the battlefield scan may spend.
    private const int BattleFieldScanTime = 50;

    // AoWAb.PAS:4908. A wall adds this much defense. A shot at that wall loses the same amount of attack.
    internal const int WallCover = 2;

    // AoWAb.PAS:2574. Round attack and breath count at most this many extra targets, and divide that share by the same limit.
    internal const int SplashTargetLimit = 3;

    // Scales the product of the attack and the strength factor into the offensive strength.
    internal const double OffensiveStrengthScale = 0.1;

    // AoWAb.PAS:5393. Damage value of one hit point when command or possess takes the defender, before the chance.
    internal const int TakenHitValue = 200;

    internal static DamageTypes AllDamageTypesForWallImmunity { get; } = DamageTypes.Fire | DamageTypes.Cold | DamageTypes.Lightning | DamageTypes.Magic | DamageTypes.Poison | DamageTypes.Death | DamageTypes.Holy | DamageTypes.Physical | DamageTypes.Wall | DamageTypes.NonSpecific;

    internal static DamageTypes WallDamageTypes { get; } = DamageTypes.Wall;

    // The original reads the engine global and returns the text unchanged while it is nil. A bare
    // engine (no dictionary) returns it unchanged too, as GameEngine.TranslateText does.
    internal static string TranslateResourceString(GameEngine? engine, string text) => engine?.DictionaryOrNull is not null ? engine.TranslateResourceString(text) : text;

    internal static string TranslatePlural(GameEngine? engine, PluralText text, long? count) => engine?.DictionaryOrNull is not null ? engine.TranslatePlural(text, count) : text.English(count);

    // A text of the port (PortText) for a refusal that the original gives no text (issue 733). The mode that reproduces the
    // original keeps the refusal without a text, because a compared run (oracle, dialog comparison, frames) reads the text of
    // a verdict.
    internal static string? TranslatePortText(string text) => GateSwitches.EmulateOriginalBugs ? null : PortMessage.Translate(text);

    // The same for a refusal that takes a text which the original shows in another place.
    internal static string? TranslateAddedRefusal(GameEngine? engine, string text) => GateSwitches.EmulateOriginalBugs ? null : TranslateResourceString(engine, text);

    internal static int ExpectedDamageCapped(int damage, int attackDefense, int maximum)
    {
        int result;
        if (damage > 0)
        {
            result = ExpectedDamage(damage, attackDefense);
            // { Original updates only the unused Maximum parameter, leaving Result uncapped. }
            if (damage > maximum)
            {
            }
        }
        else
        {
            return 0;
        }

        return result;
    }

    internal static int ExpectedDamage(int damage, int attackDefense)
    {
        int result;
        if (damage > 0)
        {
            int threshold = DamageGradeOrigin - (attackDefense * DamageGradeStep);
            if (threshold > DamageRollFullFace)
            {
                result = damage;
            }
            else
            {
                if (threshold >= 0)
                {
                    result = ((((damage - 1) * (DamageRollFullFace - threshold)) + 1) >>> 1) + damage + (DamageRollFullFace - threshold);
                    if (threshold != 0)
                    {
                        result += 1;
                    }
                }
                else
                {
                    result = damage + 1 + (DamageRollFullFace - threshold) + ((((damage - 1) * (DamageRollFullFace - threshold)) + 1) >>> 1);
                    threshold = -threshold;
                    int correction = ((((damage - 1) * threshold * threshold) + threshold + DamageCorrectionSpan) / (threshold + DamageCorrectionSpan)) >>> 1;
                    threshold = correction + threshold + 1;
                    result -= threshold;
                }
            }

            result *= DamageValueScale;
        }
        else
        {
            return 0;
        }

        return result;
    }

    internal static int ExecuteDamageRole(int damage, int attackDefense, GameEngine engine)
    {
        if (damage > 0)
        {
            int roll = engine.Random.Next(DamageRollFaces);
            if (roll <= DamageRollMissFace)
            {
                return 0;
            }
            else
            {
                if (roll >= DamageRollFullFace)
                {
                    return damage;
                }
                else
                {
                    attackDefense = DamageGradeOrigin - (attackDefense * DamageGradeStep);
                    return roll >= attackDefense && attackDefense < DamageRollFullFace
                        ? ((((damage - 1) * (roll - attackDefense)) + ((DamageRollFullFace - attackDefense) >>> 1)) / (DamageRollFullFace - attackDefense)) + 1
                        : 0;
                }
            }
        }
        else
        {
            return 0;
        }
    }

    internal static int DamageValueToDamageEvaluation(int sourceDamageValue, int targetDamageValue, CombatObject source, CombatObject target)
    {
        int result;
        if (target.GetTargetPriority() != 0)
        {
            int targetPriority = target.GetTargetPriority();
            int hitPoints = target.HitPoints;
            result = target.GetTargetPriority() + Round(targetPriority * ((double)sourceDamageValue / (hitPoints * 100)));
            if (targetDamageValue != 0)
            {
                int sourceTargetPriority = source.GetTargetPriority();
                int sourceHitPoints = source.HitPoints;
                result -= source.GetTargetPriority() + Round(sourceTargetPriority * ((double)targetDamageValue / (sourceHitPoints * 100)));
            }
        }
        else
        {
            return sourceDamageValue + UnvaluedTargetPenalty - (source.GetTargetPriority() * targetDamageValue);
        }

        return result;
    }

    internal static int StatisticsToMaxDamage(int damage, DamageTypes damageTypes, DamageTypes immunityTypes, DamageTypes protectionTypes)
    {
        damageTypes &= ~immunityTypes;
        return damageTypes != DamageTypes.None
            ? (damageTypes & ~protectionTypes) == DamageTypes.None ? (damage + 1) >>> 1 : damage
            : 0;
    }

    [SuppressMessage("Style", "IDE0060:Remove unused parameter", Justification = "The Delphi damage calculation signature keeps resistance.")]
    internal static int StatisticsToLimitedDamageValue(int attack, int damage, DamageTypes damageTypes, int maximum, int defense, int resistance, DamageTypes immunityTypes, DamageTypes protectionTypes)
    {
        int limit = maximum;
        damageTypes &= ~immunityTypes;
        int result;
        if (damageTypes != DamageTypes.None)
        {
            attack -= defense;
            if ((damageTypes & ~protectionTypes) == DamageTypes.None)
            {
                damage = (damage + 1) >>> 1;
            }

            result = ExpectedDamageCapped(damage, attackDefense: attack, maximum: limit);
            int limitInHundredths = limit * 100;
            if (result > limitInHundredths)
            {
                return limitInHundredths;
            }
        }
        else
        {
            return 0;
        }

        return result;
    }

    internal static int RoadConstructionCost(PlayerId? player, MovePath path, int movePoints, GameEngine engine)
    {
        int result = 0;
        int stepIndex = path.Count;
        int points = 0;
        while (stepIndex != 0 && points <= movePoints)
        {
            stepIndex -= 1;
            points += path[stepIndex].MoveCost;
            if (points <= movePoints)
            {
                PathStep step = path[stepIndex];
                MapField field = engine.StrategicMap.MapContainer.GetFieldMapCoordinate(step.Location);
                if (CanConstructRoad(player, field))
                {
                    result += RoadHexCost;
                }
            }
        }

        return result;
    }

    internal static string Format(string format, params ReadOnlySpan<FormatArg> arguments)
    {
        try
        {
            return DelphiFormat.Format(format, args: arguments);
        }
        catch
        {
            return format;
        }
    }

    internal static void ShowDamageIcon(GameEngine engine, int x, int y, in LockedSurface surface, int damage, DamageType damageType)
    {
        if (damageType != DamageType.NonSpecific)
        {
            ImageDraw.Required(engine.GamePack.CombatImages, index: (int)damageType + DamageIconOrigin).Show(x + 15, y + 10, lockedSurface: surface);
            engine.CombatFont.Color = damageType is (>= DamageType.Cold and <= DamageType.Magic) or DamageType.Holy
                ? Color.Black
                : Color.White;

            engine.CombatFont.SetTextCentered(x + 34, y + 36, text: damage.ToString(CultureInfo.InvariantCulture), lockedSurface: surface);
        }
    }

    internal static Troop.Morale MoraleValueToMorale(int moraleValue)
    {
        if (moraleValue <= MoraleBand)
        {
            return Troop.Morale.Terrible;
        }
        else
        {
            if (moraleValue > MoraleBand * 4)
            {
                return Troop.Morale.High;
            }
            else
            {
                switch (moraleValue)
                {
                    case >= MoraleBand + 1 and <= MoraleBand * 2:
                        return Troop.Morale.Poor;
                    case >= (MoraleBand * 2) + 1 and <= MoraleBand * 3:
                        return Troop.Morale.Ok;
                    case >= (MoraleBand * 3) + 1 and <= MoraleBand * 4:
                        return Troop.Morale.Good;
                    default:
                        // { Original leaks the exception without raising it. }
                        _ = new ArgumentException("Invalid MoralValue");
                        break;
                }
            }
        }

        return Troop.Morale.Ok;
    }

    internal static int PlaceRandomUnits(int x, int y, int mapLevel, PlayerId? player, UnitIndexList unitIndexes, int level, int budget, UnitTypes types, GameEngine engine)
    {
        int result = 0;
        if (unitIndexes.Count != 0)
        {
            int tries = PlacementTries;
            while (result < budget && tries != 0)
            {
                tries -= 1;
                int index = unitIndexes.Items[engine.Random.Next(unitIndexes.Count)];
                if (index != -1 && types.Contains(engine.GamePack.UnitResources[index].UnitType.ToFlag()) && engine.GamePack.UnitResources[index].GetObtainValue() + result > budget && engine.GamePack.UnitResources[index].Level <= level)
                {
                    int bestIndex = index;
                    int attemptsLeft = PlacementSearchCount;
                    int bestDifference = Math.Abs(engine.GamePack.UnitResources[index].GetObtainValue() - (budget - result));
                    do
                    {
                        index = unitIndexes.Items[engine.Random.Next(unitIndexes.Count)];
                        if (index != -1 && types.Contains(engine.GamePack.UnitResources[index].UnitType.ToFlag()))
                        {
                            int difference = Math.Abs(engine.GamePack.UnitResources[index].GetObtainValue() - (budget - result));
                            if (difference < bestDifference)
                            {
                                bestDifference = difference;
                                bestIndex = index;
                            }
                        }

                        attemptsLeft -= 1;
                    }
                    while (!(attemptsLeft == 0));
                    index = bestIndex;
                }

                if (index != -1 && types.Contains(engine.GamePack.UnitResources[index].UnitType.ToFlag()) && engine.GamePack.UnitResources[index].Level <= level)
                {
                    Unit unit = new(null) { Holder = engine };
                    unit.SetUnitResource(engine.GamePack.UnitResources.GetUnitResourceOrNull(index));
                    if (unit.Place(x, y, mapLevel, player, mode: UnitPlaceModes.None) is not null)
                    {
                        result += unit.GetObtainValue();
                        tries = PlacementTries;
                        unit.EndCreationHold();
                    }
                    else
                    {
                        unit.Dispose();
                    }
                }
            }
        }

        return result;
    }

    internal static Alignment IndependentRelationToAlignment(int relation, GameEngine engine)
    {
        return relation < 0
            ? relation switch
            {
                RelationCode.Good => Alignment.Good,
                RelationCode.Evil => Alignment.Evil,
                RelationCode.Neutral => Alignment.Neutral,
                _ => Alignment.Neutral,
            }
            : engine.GamePack.RaceResources.GetRaceResource(relation).Alignment;
    }

    internal static DiplomaticRelation DiplomaticRelation(PlayerId? player, int independentRelation, PlayerId? otherPlayer, int otherIndependentRelation, GameEngine engine)
    {
        if (player == PlayerId.Independent || otherPlayer == PlayerId.Independent)
        {
            int? raceIndex = player != PlayerId.Independent ? engine.StrategicMap.Players[player].PlayerRace
                : independentRelation >= 0 ? independentRelation : null;

            int? otherRaceIndex = otherPlayer != PlayerId.Independent ? engine.StrategicMap.Players[otherPlayer].PlayerRace
                : otherIndependentRelation >= 0 ? otherIndependentRelation : null;

            if (raceIndex is null || otherRaceIndex is null)
            {
                Alignment alignment = raceIndex is not null
                    ? engine.GamePack.RaceResources.GetRaceResource(raceIndex).Alignment
                    : IndependentRelationToAlignment(independentRelation, engine: engine);

                Alignment otherAlignment = otherRaceIndex is not null
                    ? engine.GamePack.RaceResources.GetRaceResource(otherRaceIndex).Alignment
                    : IndependentRelationToAlignment(otherIndependentRelation, engine: engine);

                return AlignmentTables.AlignmentToDiplomaticRelation(alignment, otherAlignment);
            }
            else
            {
                return AlignmentTables.StatusToDiplomaticRelation(engine.StrategicMap.Races.GetRace(raceIndex).GetRelation(otherRaceIndex));
            }
        }
        else
        {
            return player != otherPlayer
                ? engine.StrategicMap.Players.GetDiplomaticRelation(player, otherPlayer)
                : Session.DiplomaticRelation.Alliance;
        }
    }

    internal static bool ValidAttackRelation(PlayerId? player, int independentRelation, PlayerId? targetPlayer, int targetIndependentRelation, GameEngine engine)
    {
        if (player == PlayerId.Independent)
        {
            if (targetPlayer != PlayerId.Independent)
            {
                DiplomaticRelation relation = DiplomaticRelation(player, independentRelation, otherPlayer: targetPlayer, otherIndependentRelation: targetIndependentRelation, engine: engine);
                return relation.AllowsAttack;
            }
            else
            {
                return false;
            }
        }
        else
        {
            return engine.StrategicMap.Players[player].ValidAttackRelation(targetPlayer, independentRelation: targetIndependentRelation);
        }
    }

    internal static PixelPoint PolarToCartesian(int degrees, int radius)
    {
        float radians = (float)((double)(degrees * Math.PI) / HalfCircleDegrees);
        return new PixelPoint(Round((double)Math.Cos(radians) * radius), Round((double)Math.Sin(radians) * radius));
    }

    internal static string Encode(string text)
    {
        string result = "";
        for (int characterNumber = 1; characterNumber <= text.Length; characterNumber++)
        {
            result += Cp1252.Text((byte)(Cp1252.Byte(text[characterNumber - 1]) ^ (text.Length + characterNumber + EncodeKeyBias).TruncateToByte()));
        }

        return result;
    }

    internal static int GetMovePathBattleFieldStrength(PlayerId? player, int independentRelation, MovePath movePath, int targetRange, int range, int step, GameEngine engine)
    {
        int result;
        if (movePath is not null && movePath.Count > 0)
        {
            int distance = Round(range * 0.5);
            result = 0;
            int stepIndex = movePath.Count - 1;
            UnitUserList? units = null;
            if (movePath.Count - targetRange < stepIndex)
            {
                stepIndex = movePath.Count - targetRange;
            }

            BattleFieldInfo info = BattleFieldInfo.SetupBattleFieldInfo(player, relation: independentRelation, requests: BattleFieldInfoRequests.None, damageTypes: s_allDamageTypes & ~DamageTypes.Wall);
            info.FriendlyRelations = DiplomaticRelations.None;
            info.Requests |= BattleFieldInfoRequests.IgnorePassiveIndependents | BattleFieldInfoRequests.EffectiveStrength;
            if (step > 0)
            {
                units = new UnitUserList(null) { Holder = engine };
                PathStep stepForLevel = movePath[^1];
                MapLevel level = engine.StrategicMap.MapContainer.MapLevels[stepForLevel.Location.MapLevel];
                PathStep stepForY = movePath[^1];
                PathStep stepForX = movePath[^1];
                HexNumberWalkData walk = new(stepForX.Location.X, stepForY.Location.Y, radius: 0);
                while (walk.Radius <= step)
                {
                    if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
                    {
                        MapField field = level.GetField(walk.X, walk.Y);
                        if (field.HasBattleFieldInfo)
                        {
                            ArmyHexSprite? armyHexSprite = field.FindArmyHexSprite();
                            if (armyHexSprite is not null && armyHexSprite.Army.Player != player)
                            {
                                _ = units.AddUnits(armyHexSprite.Army.Units);
                            }
                        }
                    }

                    walk.Advance();
                }

                info.Units = units.Units;
            }

            while (stepIndex >= 0)
            {
                info.Strength = 0;
                PathStep stepForLevel = movePath[stepIndex];
                PathStep stepForY = movePath[stepIndex];
                PathStep stepForX = movePath[stepIndex];
                info = engine.StrategicMap.RetrieveBattleFieldInfo(stepForX.Location.X, stepForY.Location.Y, stepForLevel.Location.MapLevel, radius: range, info);
                if (info.Strength > result)
                {
                    result = info.Strength;
                }

                int scanIndex = stepIndex;
                while (true)
                {
                    bool isSameLevel = scanIndex >= 0;
                    if (isSameLevel)
                    {
                        PathStep scannedStep = movePath[scanIndex];
                        PathStep currentStep = movePath[stepIndex];
                        isSameLevel = scannedStep.Location.MapLevel == currentStep.Location.MapLevel;
                    }

                    if (!(isSameLevel && scanIndex > stepIndex - distance))
                    {
                        break;
                    }

                    scanIndex -= 1;
                }

                bool isSegmentEnd = scanIndex == 0;
                if (!isSegmentEnd)
                {
                    PathStep currentStep = movePath[stepIndex];
                    PathStep scannedStep = movePath[scanIndex];
                    isSegmentEnd = currentStep.Location.MapLevel != scannedStep.Location.MapLevel;
                }

                if (isSegmentEnd)
                {
                    if (scanIndex - 1 != stepIndex)
                    {
                        info.Strength = 0;
                        PathStep nextStepForLevel = movePath[scanIndex + 1];
                        PathStep nextStepForY = movePath[scanIndex + 1];
                        PathStep nextStepForX = movePath[scanIndex + 1];
                        info = engine.StrategicMap.RetrieveBattleFieldInfo(nextStepForX.Location.X, nextStepForY.Location.Y, nextStepForLevel.Location.MapLevel, radius: range, info);
                        if (info.Strength > result)
                        {
                            result = info.Strength;
                        }
                    }
                }

                stepIndex = scanIndex;
            }

            units?.Dispose();

            engine.StrategicMap.AIExecutor.UseProcessTime(BattleFieldScanTime);
        }
        else
        {
            return 0;
        }

        return result;
    }

    internal static EnhancementAbility CreateEnhancementAbility(AbilityId id, string name, AbilitySelectionTypes selectionTypes, GameEngine engine)
    {
        EnhancementAbility ability = new(null, holder: engine, abilityId: id)
        {
            AbilityName = name,
            SelectionTypes = selectionTypes
        };
        return ability;
    }

    internal static ImmutableArray<AbilityId> CommandAbilityIds { get; } = [AbilityId.Seduce, AbilityId.Dominate, AbilityId.Charm];

    internal static readonly ImmutableArray<Color> RaceColors = [new(48, 52, 224), new(255, 164, 102), new(44, 203, 175), new(135, 218, 254), new(65, 239, 96), new(253, 253, 21), new(228, 193, 165), new(253, 255, 247), new(188, 112, 179), new(233, 80, 80), new(187, 102, 66), new(152, 120, 121), new(168, 168, 168)];

    private static readonly DamageTypes s_allDamageTypes = DamageTypes.Fire | DamageTypes.Cold | DamageTypes.Lightning | DamageTypes.Magic | DamageTypes.Poison | DamageTypes.Death | DamageTypes.Holy | DamageTypes.Physical | DamageTypes.Wall | DamageTypes.NonSpecific;

    internal static ImmutableArray<string> ExplosionSfx { get; } = ["SFX\\ATTACK\\STORM.WAV", "SFX\\ATTACK\\EXPLOD1.WAV"];

    internal static EngineClass MultiLevelDataClass { get; } = EngineClass.Of<MultiLevelAbilityData>();

    internal static int LimitedDamage(int attack, int defense, int damage)
    {
        if (defense > LimitedDefenseCap)
        {
            defense = LimitedDefenseCap;
        }

        return attack * defense * damage / 2;
    }

    internal static bool EndPlayerTurn(PlayerId? player, GameEngine engine)
    {
        StrategicMap strategicMap = engine.StrategicMap;
        EndTurnTokenEvent tokenEvent = new(null)
        {
            Holder = engine,
            Player = player,
            Day = strategicMap.Day,
            Mode = EndTurnTokenEventMode.EndTurn,
        };
        strategicMap.TokenManager.TokenControls[player].AddEvent(tokenEvent);
        return true;
    }

    internal static bool CanConstructRoad(PlayerId? player, MapField field)
    {
        bool result = player == field.GetPlayer() || field.GetPlayer() is null;
        result = result && field.TerrainNumber is >= (sbyte)TerrainType.Grass and <= (sbyte)TerrainType.Wasteland;
        result = result && field.OverlayType is not (OverlayType.Mountain or OverlayType.Hill or OverlayType.Road or OverlayType.Bridge);
        // Original shared helper
        return result && field.FindNoneTransparentHexSprite(typeof(Structure)) is null;
    }

    public static StormDamageInfo RetrieveStormDamageInfo(PlayerId? player, StormType storm, int x, int y,
                int level, int innerRadius, int outerRadius, GameEngine engine)
    {
        StormDamageInfo context = new()
        {
            Player = player.GetValueOrDefault(),
            FriendlyRelations = DiplomaticRelations.Peace | DiplomaticRelations.Alliance,
            EnemyRelations = DiplomaticRelations.War | DiplomaticRelations.Unknown
        };
        StormDamage total = default;
        MapLevel mapLevel = engine.StrategicMap.MapContainer[level];
        HexNumberWalkData walk = new(x, y, radius: innerRadius);
        while (walk.Radius <= outerRadius)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < mapLevel.Width && walk.Y < mapLevel.Height)
            {
                int distance = walk.Radius;
                total = mapLevel.GetField(walk.X, walk.Y).Fold<ArmyHexSprite, StormDamage>(
                    total,
                    fold: (sum, sprite, visit) => sum + sprite.GetStormDamage(storm, distance: distance, context: in context, visit: visit));
            }

            walk.Advance();
        }

        StormDamageInfo info = context with
        {
            FriendlyValue = total.FriendlyValue,
            EnemyValue = total.EnemyValue,
            FriendlyDamage = total.FriendlyDamage,
            EnemyDamage = total.EnemyDamage
        };
        return info;
    }

    internal static DamageTypes AllDamageTypes { get; } = DamageTypes.Fire | DamageTypes.Cold | DamageTypes.Lightning | DamageTypes.Magic | DamageTypes.Poison | DamageTypes.Death | DamageTypes.Holy | DamageTypes.Physical | DamageTypes.Wall | DamageTypes.NonSpecific;

    internal static void TriggerStormDamage(StormType storm, int x, int y, int mapLevel, int innerRadius, int outerRadius, PlayerId? player, GameEngine engine)
    {
        PlayerId? normalizedPlayer = player.NormalizeOptional();
        MapLevel level = engine.StrategicMap.MapContainer.MapLevels[mapLevel];
        HexNumberWalkData walk = new(x, y, radius: innerRadius);
        while (walk.Radius <= outerRadius)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                int distance = walk.Radius;
                level.Field[walk.X, walk.Y].Visit<IStormTarget>((target, visit) =>
                    target.TakeStorm(storm, distance: distance, player: normalizedPlayer, visit: visit));
            }

            walk.Advance();
        }
    }
}
