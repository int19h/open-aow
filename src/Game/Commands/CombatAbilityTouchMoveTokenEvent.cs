// Translated from CombatTE.pas.
using System.Globalization;
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Terrain;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.Commands;

public class CombatAbilityTouchMoveTokenEvent(CustomNode? owner) : CombatMoveTokenEvent(owner)
{

    // CombatTE.pas:624
    public new const int ClassId = 2_236_418;

    private const int RoundAttackEndFrame = 17;
    private const int SelfDestructStrikeFrame = 5;

    private BattleEffectSprite? _effect;

    public AbilityId? AbilityId { get; set; } = default(AbilityId);

    private BattleEffectType _effectType;
    private bool _successful;

    private CityWall? _wall;

    // CombatTE.pas:627
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        AbilityId = persister.OptionalId("AbilityId", value: AbilityId, width: IdWidth.Int32, fallback: 0);
    }

    // CombatTE.pas:633
    public override MoveStatus LastMove()
    {
        CombatKind combatKind = CombatKind.Resolve(AbilityId, spell: null, engine: Engine);
        TouchMoveKind touchMoveKind = combatKind.TouchMoveKind;
        MoveStatus result = MoveStatus.Moving;
        bool reported = false;
        bool activationSpent = false;
        bool selectionCleared = false;
        try
        {
            int i;
            int x;
            TacticalBattleUnitHexSprite? hexSprite;
            switch (Step)
            {
                case TokenStep.Start:
                    try
                    {
                        _effectType = combatKind.BattleEffect;
                        Unit.UnitHexSprite.CancelMove();
                        Unit.UnitHexSprite.Unselect();
                        Unit.UnitHexSprite.SelectedAbility = AbilityIdExtensions.ToOriginal(AbilityId);
                        CombatMap combatMap = Engine.CombatMap;
                        bool isExplored = !combatMap.ExplorationEnabled;
                        if (!isExplored)
                        {
                            int hexY = Unit.UnitHexSprite.HexY;
                            int hexX = Unit.UnitHexSprite.HexX;
                            isExplored = combatMap.MapContainer.GetField(hexX, hexY, 0).GetExplored(combatMap.SeatedPlayer);
                        }

                        if (isExplored)
                        {
                            int hexY = Unit.UnitHexSprite.HexY;
                            int hexX = Unit.UnitHexSprite.HexX;
                            combatMap.MakeVisible(hexX, hexY, 0, radius: 5);
                        }

                        int unitHexY = Unit.UnitHexSprite.HexY;
                        PathStep pathY = Path[0];
                        int unitHexX = Unit.UnitHexSprite.HexX;
                        PathStep pathX = Path[0];
                        int meleeDirectionIndex = TacticalTables.GetMeleeDirectionIndex(Unit.UnitHexSprite.HexX, unitHexX - pathX.Location.X, unitHexY - pathY.Location.Y);
                        Unit.UnitHexSprite.SetDirection(meleeDirectionIndex.TruncateToByte());
                        if (touchMoveKind == TouchMoveKind.SelfDestruct)
                        {
                            Step = TokenStep.InitializeStrike;
                        }
                        else
                        {
                            if (touchMoveKind == TouchMoveKind.RoundAttack)
                            {
                                Step = TokenStep.ExecuteStrike;
                                Unit.UnitHexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.RoundAttack;
                            }
                            else
                            {
                                Unit.UnitHexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.StepUp;
                                PathStep path = Path[0];
                                PathStep firstStepForX = Path[0];
                                CombatMap engineCombatMap = Engine.CombatMap;
                                hexSprite = engineCombatMap.MapContainer.MapLevels[0].GetField(firstStepForX.Location.X, path.Location.Y).FindOwnedChild<TacticalBattleUnitHexSprite>(TacticalBattleUnitHexSprite.ClassId);
                                // The wall is the target of Wall Crushing, also when a unit stands on it. The original takes the
                                // unit here, and its next step then leaves the wall alone (deviations.md section 336).
                                PreviousUnit = touchMoveKind != TouchMoveKind.WallCrushing || GateSwitches.EmulateOriginalBugs ? hexSprite?.Unit : null;

                                if (PreviousUnitOrNull is not null && touchMoveKind != TouchMoveKind.WallCrushing)
                                {
                                    PreviousUnit.UnitHexSprite.SetDirection((Unit.UnitHexSprite.Direction + 3).TruncateToByte());
                                    if (PreviousUnit.UnitHexSprite.Direction > HexGeometry.NeighborCount)
                                    {
                                        PreviousUnit.UnitHexSprite.SetDirection((PreviousUnit.UnitHexSprite.Direction - HexGeometry.NeighborCount).TruncateToByte());
                                    }
                                }
                                else
                                {
                                    if (touchMoveKind == TouchMoveKind.WallCrushing)
                                    {
                                        PathStep wallStepForY = Path[0];
                                        PathStep wallStepForX = Path[0];
                                        _wall = engineCombatMap.MapContainer.MapLevels[0].GetField(wallStepForX.Location.X, wallStepForY.Location.Y).FindOwnedChild<CityWall>(CityWall.ClassId);
                                        if (_wall is null)
                                        {
                                            PathStep otherWallStepForY = Path[0];
                                            PathStep otherWallStepForX = Path[0];
                                            _wall = engineCombatMap.MapContainer.MapLevels[0].GetField(otherWallStepForX.Location.X, otherWallStepForY.Location.Y).FindOwnedChild(2_229_510) as CityWall;
                                        }

                                        if (_wall is null && touchMoveKind == TouchMoveKind.WallCrushing)
                                        {
                                            result = MoveStatus.Done;
                                        }
                                    }
                                    else
                                    {
                                        result = MoveStatus.Done;
                                    }
                                }

                                Step = TokenStep.StepUp;
                            }
                        }
                    }
                    catch (Exception exception)
                    {
                        Fail(exception, stage: "Start");
                    }

                    break;
                case TokenStep.StepUp:
                    try
                    {
                        if (Unit.UnitHexSprite.ActionDone)
                        {
                            Unit.UnitHexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.Ability;
                            Step = TokenStep.InitializeStrike;
                        }
                    }
                    catch (Exception exception)
                    {
                        Fail(exception, stage: "StepUp");
                    }

                    break;
                case TokenStep.InitializeStrike:
                    try
                    {
                        Point3D point;
                        if (PreviousUnitOrNull is not null)
                        {
                            if (Unit.UnitHexSprite.ActionDone)
                            {
                                _effect = Engine.CombatMap.AddEffect(_effectType);
                                _effect.AbilityIndex = Magic.Abilities.AbilityId.FromInt32(AbilityIdExtensions.ToOriginal(AbilityId));
                                point = new Point3D();
                                int hexY = PreviousUnit.UnitHexSprite.HexY;
                                (point.X, point.Y) = HexGeometry.HexToPixel(PreviousUnit.UnitHexSprite.HexX, hexY);
                                point.X += 16;
                                _effect.Path.Add(point);
                                Step = TokenStep.ExecuteStrike;
                            }
                        }
                        else
                        {
                            if (_wall is not null || touchMoveKind == TouchMoveKind.SelfDestruct)
                            {
                                switch (touchMoveKind)
                                {
                                    case TouchMoveKind.WallCrushing:
                                        Step = TokenStep.End;
                                        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
                                        // This ability is not the self destruction, so the test above found the wall.
                                        int defense = _wall!.GetDefense();
                                        int executeDamageRole = AbilityRules.ExecuteDamageRole(TacticalTables.TacticalBattleDamage[0], attackDefense: TacticalTables.TacticalBattleAttack[0] - defense, engine: Engine);
                                        _wall.SetHitPoints(_wall.HitPoints - executeDamageRole);
                                        Unit.UnitHexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.StepBack;
                                        break;
                                    case TouchMoveKind.SelfDestruct:
                                        _effect = Engine.CombatMap.AddEffect(_effectType);
                                        _effect.AbilityIndex = Magic.Abilities.AbilityId.FromInt32(AbilityIdExtensions.ToOriginal(AbilityId));
                                        point = new Point3D();
                                        PathStep path = Path[1];
                                        (point.X, point.Y) = HexGeometry.HexToPixel(Path[1].Location.X, path.Location.Y);
                                        point.X += 16;
                                        _effect.Path.Add(point);
                                        Step = TokenStep.ExecuteStrike;
                                        break;
                                    case TouchMoveKind.Default:
                                    case TouchMoveKind.RoundAttack:
                                    case TouchMoveKind.Possession:
                                    default:
                                        break;
                                }
                            }
                        }
                    }
                    catch (Exception exception)
                    {
                        Fail(exception, stage: "InitStrike");
                    }

                    break;
                case TokenStep.ExecuteStrike:
                    try
                    {
                        int y;
                        if (_effect is null)
                        {
                            if (!Unit.IsEnabled)
                            {
                                result = MoveStatus.Done;
                            }
                            else
                            {
                                switch (touchMoveKind)
                                {
                                    case TouchMoveKind.RoundAttack:
                                        if (Unit.UnitHexSprite.ActionDone || Unit.UnitHexSprite.ActionFrame >= RoundAttackEndFrame)
                                        {
                                            result = MoveStatus.Done;
                                        }
                                        else
                                        {
                                            if (TacticalTables.RangedAttackDirection[Unit.UnitHexSprite.ActionFrame] > 0)
                                            {
                                                i = ((TacticalTables.RangedAttackDirection[Unit.UnitHexSprite.ActionFrame] + Unit.UnitHexSprite.Direction) % HexGeometry.NeighborCount) + 1;
                                                PathStep path = Path[1];
                                                (x, y) = HexGeometry.CenterHexNumberToHex(Path[1].Location.X, path.Location.Y, hexNumber: i);
                                                hexSprite = Engine.CombatMap.MapContainer.MapLevels[0].GetField(x, y).FindOwnedChild<TacticalBattleUnitHexSprite>(TacticalBattleUnitHexSprite.ClassId);
                                                if (hexSprite is null || hexSprite == Unit.UnitHexSprite)
                                                {
                                                    PreviousUnit = null;
                                                }
                                                else
                                                {
                                                    if (hexSprite.Unit.GetAbilityEnabled(Magic.Abilities.AbilityId.Flying))
                                                    {
                                                        PreviousUnit = null;
                                                    }
                                                    else
                                                    {
                                                        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
                                                        Strike = CombatObject.CreateStrikeCombatAction(Unit, target: hexSprite.Unit, defensive: true);
                                                        if (Strike.Damage > 0)
                                                        {
                                                            hexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.Hit;
                                                            Unit.UnitHexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.RoundAttackHit;
                                                            TacticalBattleUnit.MakeHitBlood(hexSprite.Unit, Strike.Damage);
                                                            Engine.CombatMap.Combat.ExecuteCombatAction(Strike);
                                                        }
                                                        else
                                                        {
                                                            Unit.UnitHexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.RoundAttack;
                                                        }
                                                    }
                                                }
                                            }
                                        }

                                        break;
                                    case TouchMoveKind.Default:
                                    case TouchMoveKind.SelfDestruct:
                                    case TouchMoveKind.WallCrushing:
                                    case TouchMoveKind.Possession:
                                    default:
                                        break;
                                }
                            }
                        }
                        else
                        {
                            if (_effect.Done)
                            {
                                if (!Unit.IsEnabled)
                                {
                                    result = MoveStatus.Done;
                                }
                                else
                                {
                                    // GetAbility asserts on a negative id. The touch switch did nothing for one, so a negative id stays off that lookup.
                                    CombatAction? touchAction = AbilityId is { } abilityId && abilityId.Value >= 0
                                        ? Engine.GamePack.AbilityControl.FindAbility(abilityId)?.CreateTouchMoveCombatAction(Unit, target: PreviousUnit)
                                        : null;
                                    if (touchAction is not null)
                                    {
                                        _successful = touchAction.TouchSucceeded;
                                        Engine.CombatMap.Combat.ExecuteCombatAction(touchAction);
                                        if (touchAction is PossessCombatAction)
                                        {
                                            int unitGraphicsResourceIndex = Unit.Troop.UnitGraphicsResourceIndex;
                                            Unit.UnitHexSprite.SetUnitGraphicsResourceIndex(unitGraphicsResourceIndex);
                                            if (!PreviousUnit.IsEnabled)
                                            {
                                                _ = Unit.UnitHexSprite.MoveTo(PreviousUnit.UnitHexSprite.Owner, moveCost: 0);
                                                Unit.UnitHexSprite.SetDirection(PreviousUnit.UnitHexSprite.Direction);
                                                Unit.UnitHexSprite.OffsetX = 0;
                                                Unit.UnitHexSprite.OffsetY = 0;
                                                Engine.CombatMap.UnitSelection.RemoveMoveObject(PreviousUnit.UnitHexSprite);
                                                try
                                                {
                                                    PreviousUnit.UnitHexSpriteOrNull?.Dispose();
                                                }
                                                finally
                                                {
                                                    PreviousUnit.UnitHexSprite = null;
                                                }

                                                result = MoveStatus.Done;
                                            }
                                        }
                                    }
                                }

                                if (!Unit.IsEnabled || (touchMoveKind == TouchMoveKind.Possession && _successful))
                                {
                                    result = MoveStatus.Done;
                                }
                                else
                                {
                                    if (!_successful && PreviousUnitOrNull is not null && PreviousUnit.IsEnabled && !PreviousUnit.IsLocked() && CombatObject.MeleeDamageTypes(PreviousUnit) != DamageTypes.None && PreviousUnit.Side != Unit.Side)
                                    {
                                        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
                                        Strike = CombatObject.CreateStrikeCombatAction(PreviousUnit, target: Unit, defensive: true);
                                        PreviousUnit.UnitHexSprite.Action = Strike.Damage == 0 ? TacticalBattleUnitHexSprite.SpriteAction.MeleeMiss : TacticalBattleUnitHexSprite.SpriteAction.MeleeHit;

                                        Unit.UnitHexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.Busy;
                                        Step = TokenStep.EndStrike;
                                    }
                                    else
                                    {
                                        Step = TokenStep.End;
                                        Unit.UnitHexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.StepBack;
                                    }
                                }
                            }
                            else
                            {
                                if (Unit.IsEnabled)
                                {
                                    switch (touchMoveKind)
                                    {
                                        case TouchMoveKind.SelfDestruct:
                                            if (_effect.Frame == SelfDestructStrikeFrame)
                                            {
                                                Ability strikeAbility = Engine.GamePack.AbilityControl[Magic.Abilities.AbilityId.SelfDestruct];
                                                CombatStrike strike = new(Unit);
                                                i = 0;
                                                for (; i <= HexGeometry.NeighborCount; i += 1)
                                                {
                                                    PathStep path = Path[1];
                                                    (x, y) = HexGeometry.CenterHexNumberToHex(Path[1].Location.X, path.Location.Y, hexNumber: i);
                                                    Engine.CombatMap.MapContainer.MapLevels[0].GetField(x, y).Visit<ICombatStrikeTarget>((target, visit) => target.TakeAbilityStrike(strikeAbility, strike: strike, visit: visit));
                                                    EffectPaths.CreateFire(50, x, y, engine: Engine);
                                                }

                                                Unit.DeathMethod = TacticalBattleUnitDeathMethod.Explode;
                                            }

                                            break;
                                        case TouchMoveKind.Default:
                                        case TouchMoveKind.RoundAttack:
                                        case TouchMoveKind.WallCrushing:
                                        case TouchMoveKind.Possession:
                                        default:
                                            break;
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception exception)
                    {
                        Fail(exception, stage: "ExeStrike");
                    }

                    break;
                case TokenStep.EndStrike:
                    try
                    {
                        if (PreviousUnit.UnitHexSprite.ActionDone)
                        {
                            if (Strike.Damage > 0)
                            {
                                Unit.UnitHexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.Hit;
                                TacticalBattleUnit.MakeHitBlood(Unit, Strike.Damage);
                            }

                            int hexY = Unit.UnitHexSprite.HexY;
                            (int pixelX, int pixelY) = HexGeometry.HexToPixel(Unit.UnitHexSprite.HexX, hexY);
                            if ((Strike.DamageTypes & ~Strike.Effects) != DamageTypes.None)
                            {
                                CombatEvents.MakeDamageEffectHexSpriteList(pixelX + Unit.UnitHexSprite.OffsetX, pixelY + Unit.UnitHexSprite.OffsetY, damageTypes: Strike.DamageTypes & ~Strike.Effects, isResisted: false, engine: Engine);
                            }

                            if (Strike.Effects != DamageTypes.None)
                            {
                                CombatEvents.MakeDamageEffectHexSpriteList(pixelX + Unit.UnitHexSprite.OffsetX, pixelY + Unit.UnitHexSprite.OffsetY, damageTypes: Strike.Effects, isResisted: true, engine: Engine);
                            }

                            Step = TokenStep.ExecuteEndStrike;
                        }
                    }
                    catch (Exception exception)
                    {
                        Fail(exception, stage: "StrikeBack");
                    }

                    break;
                case TokenStep.ExecuteEndStrike:
                    try
                    {
                        if (Unit.UnitHexSprite.ActionDone || Strike.Damage == 0)
                        {
                            if (Strike.Damage > 0)
                            {
                                Engine.CombatMap.Combat.ExecuteCombatAction(Strike);
                            }

                            if (Unit.IsEnabled)
                            {
                                Step = TokenStep.End;
                                Unit.UnitHexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.StepBack;
                            }
                            else
                            {
                                result = MoveStatus.Done;
                            }
                        }
                    }
                    catch (Exception exception)
                    {
                        Fail(exception, stage: "ExeStrikeBack");
                    }

                    break;
                case TokenStep.End:
                    if (Unit.UnitHexSprite.ActionDone)
                    {
                        result = MoveStatus.Done;
                    }

                    break;
                case TokenStep.FirstStrike:
                case TokenStep.DelayStrike:
                default:
                    break;
            }

            if (result == MoveStatus.Done && !reported)
            {
                FinishDone(failureEnd: false);
            }
        }
        catch (Exception exception)
        {
            Fail(exception, stage: "");
        }

        return result;

        // A step flag is set before the body. The normal end lets a throw leave. The failure end
        // logs that throw at debug and runs the later steps.
        void RunStep(bool failureEnd, ref bool isDone, Action body)
        {
            if (isDone)
            {
                return;
            }

            isDone = true;
            if (!failureEnd)
            {
                body();
                return;
            }

            try
            {
                body();
            }
            catch (Exception cleanupError)
            {
                HostLog.CaughtFailureAgain(RtlHost.Logger, error: cleanupError, text: "Error during Token");
            }
        }

        void FinishDone(bool failureEnd)
        {
            RunStep(failureEnd, isDone: ref selectionCleared, body: () =>
            {
                if (TacticalArithmetic.ReadEnabled(Unit, failureEnd))
                {
                    Unit.UnitHexSprite.Action = TacticalBattleUnitHexSprite.SpriteAction.Move;
                    Unit.UnitHexSprite.SelectedAbility = -1;
                    Unit.MovePoints = 0;
                    Unit.UnitHexSprite.Unselect();
                    CombatMap getPlayersCombatMap = Engine.CombatMap;
                    if (Unit.CombatPlayer == getPlayersCombatMap.CurrentCombatPlayer)
                    {
                        int hexX = Unit.UnitHexSprite.HexX;
                        getPlayersCombatMap.Players.GetPlayers(getPlayersCombatMap.CurrentCombatPlayer).LastX = hexX;
                        int hexY = Unit.UnitHexSprite.HexY;
                        getPlayersCombatMap.Players.GetPlayers(getPlayersCombatMap.CurrentCombatPlayer).LastY = hexY;
                    }
                }
            });
        }

        void Fail(Exception exception, string stage)
        {
            string DialogText() => stage.Length == 0 ? "Error during Token" : "Error during Token " + stage;
            string Caption() => "Error - TCTouchToken " + AbilityIdExtensions.ToOriginal(AbilityId).ToString(CultureInfo.InvariantCulture);
            if (exception is TacticalArithmeticOverflowException)
            {
                _ = TacticalArithmetic.EndTokenOnFailure(exception, dialogText: DialogText, caption: Caption, reported: ref reported);
                return;
            }

            result = MoveStatus.Done;
            bool isFirst = !reported;
            _ = TacticalArithmetic.EndTokenOnFailure(exception, dialogText: DialogText, caption: Caption, reported: ref reported);
            if (!isFirst)
            {
                return;
            }

            RunStep(failureEnd: true, isDone: ref activationSpent, body: () => Unit?.MovePoints = 0);
            FinishDone(failureEnd: true);
        }
    }
}
