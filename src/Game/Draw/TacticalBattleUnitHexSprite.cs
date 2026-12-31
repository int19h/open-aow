// Translated from AoWTC.pas.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Game.Commands;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Terrain;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiAssert;
using static Aow.Rtl.IntegerObjects;

using UnitSheet = Aow.Game.Units.UnitGraphicsResource;

namespace Aow.Game.Draw;

// Unit. MoveIndicator. IndicatorStep. Action. ActionDone. ActionFrame. OffsetX.
// OffsetY. SelectedAbility. SelectedSpell. CombatAbilityCount. Abilities. Busy
public partial class TacticalBattleUnitHexSprite(CustomNode? owner) : UnitHexSprite(owner), IFieldOwner, IScannerIconSource, ICombatStrikeTarget
{

    // AoWTC.pas:3348
    public new const int ClassId = 2_228_484;

    // Hexes of the three ranged combat modes. A spell range of -1 draws the path across the whole map.
    private const int ShortAbilityRange = 4;
    private const int MediumAbilityRange = 8;
    private const int LongAbilityRange = 12;
    internal const int WholeMapRange = 100;

    // The combat picture and its shadow sit this many pixels above the hex pixel.
    // TCUnitHS.pas Show and ShowShadow. The medium ability range is a different 8.
    private const int CombatPictureRaise = 8;

    // The move flag bounces through this many pictures. The index runs from 1 to the count, and the picture is that index plus 69.
    // AoWTC.pas lines 3577 and 3581. A hex has six neighbours as well, and that count is HexGeometry.NeighborCount.
    private const int MoveIndicatorPictureCount = 6;

    // Initialize sets it. A sprite that has no unit yet asks UnitOrNull.
    [AllowNull]
    public TacticalBattleUnit Unit { get; set; }

    public TacticalBattleUnit? UnitOrNull => Unit;

    private int _moveIndicator;
    private int _indicatorStep;

    public SpriteAction Action
    {
        get;
        set
        {
            ActionDone = false;
            switch (value)
            {
                case SpriteAction.StepUp:
                case SpriteAction.StepBack:
                    ActionFrame = 0;
                    break;
                case SpriteAction.RoundAttack:
                case SpriteAction.RoundAttackHit:
                    if (field is not SpriteAction.RoundAttack and not SpriteAction.RoundAttackHit)
                    {
                        ActionFrame = -1;
                    }

                    break;
                case SpriteAction.Move:
                case SpriteAction.MeleeHit:
                case SpriteAction.MeleeMiss:
                case SpriteAction.Ability:
                case SpriteAction.Hit:
                case SpriteAction.Killed:
                case SpriteAction.Busy:
                case SpriteAction.FreeStruck:
                case SpriteAction.BreathAttack:
                default:
                    ActionFrame = -1;
                    break;
            }

            field = value;
        }
    }

    public bool ActionDone { get; private set; }
    public int ActionFrame { get; private set; }

    public int OffsetX { get; internal set; }
    public int OffsetY { get; internal set; }

    public int SelectedAbility { get; set; }
    public int SelectedSpell { get; set; }
    public int CombatAbilityCount { get; private set; }
    // Activate makes it.
    public List<CombatAbilityRef> Abilities { get; private set; } = null!;
    public bool Busy { get; set; }

    // AoWTC.pas:3566
    protected internal override void ForEachForward(EngineNotice notice, Action<EngineObject> visit, Action runAfterChildren)
    {
        base.ForEachForward(notice, visit: visit, runAfterChildren: runAfterChildren);
        if (notice != IMapRelease.ReleaseMapNotice && UnitOrNull is not null)
        {
            visit(Unit);
        }
    }

    // AoWTC.pas:3461
    public virtual void TakeAbilityStrike(Ability ability, CombatStrike strike, MapFieldVisit visit)
    {
        if (visit.HexNumber == 0 && ability.StrikeReach.HasFlag(StrikeTargets.Units))
        {
            Engine.Random.Seed = Engine.StrategicMap.Random(16_777_215);
            DamageCombatAction? damageAction = ability.CreateStrikeCombatAction(strike.Attacker, target: Unit);
            if (damageAction is not null)
            {
                if (damageAction.Damage > 0)
                {
                    Action = SpriteAction.Hit;
                }
                Engine.CombatMap.Combat.ExecuteCombatAction(damageAction);
            }
        }
    }

    // AoWTC.pas:3461
    public virtual void TakeSpellStrike(Spell spell, CombatStrike strike, MapFieldVisit visit)
    {
        if (visit.HexNumber == 0
            && (spell.StrikeReach.HasFlag(StrikeTargets.Units)
                || (spell.StrikeReach.HasFlag(StrikeTargets.GroundUnits)
                    && !Unit.Troop.MoveTypes.Contains(MoveTypes.Flying)
                    && Owner.TerrainNumber != TerrainType.Water.ToOriginal()
                    && Owner.TerrainNumber != TerrainType.Lava.ToOriginal())))
        {
            Engine.Random.Seed = Engine.StrategicMap.Random(16_777_215);
            DamageCombatAction spellDamage = spell.CreateCombatAction<DamageCombatAction>(strike.Attacker, target: Unit, chargeMana: false);
            if (spellDamage.Damage > 0)
            {
                Action = SpriteAction.Hit;
            }
            Engine.CombatMap.Combat.ExecuteCombatAction(spellDamage);
        }
    }

    // AoWTC.pas:3461
    public virtual void Shake(int amplitude, MapFieldVisit visit)
    {
        if (visit.HexNumber == 0)
        {
            OffsetX = PresentationRandom.Draw((amplitude * 2) + 1) - amplitude;
            OffsetY = PresentationRandom.Draw((amplitude * 2) + 1) - amplitude;
        }
    }

    // AoWTC.pas:3461
    public virtual void StopShaking(MapFieldVisit visit)
    {
        if (visit.HexNumber == 0)
        {
            OffsetX = 0;
            OffsetY = 0;
        }
    }

    public virtual void AddScannerIcon(ScannerIconQuery query, MapFieldVisit visit)
    {
        GameEngine engine = Engine;
        if (visit.HexNumber == 0 && (!engine.CombatMap.FogEnabled || Owner.FogCount != 0))
        {
            if (Unit.Player != PlayerId.Independent)
            {
                sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Unit.Player);
                Player? unitPlayer = engine.StrategicMap.Players[playerNumber];
                query.Value |= RaceNumber.ToOriginal(unitPlayer.PlayerRace) + 1;
            }
            else
            {
                query.Value |= RaceNumber.Independents + 1;
            }
        }
    }

    public virtual PlayerId? GetFieldPlayer(MapFieldVisit visit)
        => visit.HexNumber == 0 ? Unit.Player.NormalizeOptional() : null;

    /// <summary>
    /// Whether this unit has Wall Crushing chosen and <paramref name="target"/> is an enemy on a standing wall or gate.
    /// The hex is then an empty wall hex for the choice of the target (deviations.md section 336).
    /// </summary>
    internal bool CanCrushWallUnder(TacticalBattleUnitHexSprite target)
        => !GateSwitches.EmulateOriginalBugs && SelectedAbility == AbilityId.WallCrushing.Value && target.Unit.Side != Unit.Side
            && (target.Owner.FindOwnedChild<CityWall>(CityWall.ClassId) ?? target.Owner.FindOwnedChild(CityWallDoor.ClassId) as CityWall) is { HitPoints: > 0 };

    public override HexSpriteMoveOnResult CanMoveOn(in HexSpriteMoveOnInfo info, HexSpriteMoveOnResult moveResult)
        => IsOnCrushedWall(info) ? moveResult : CanMoveOnUnit(info, moveResult: moveResult);

    // The wall below this unit answers for a wall that is crushed. Only the target of the path is asked so.
    private bool IsOnCrushedWall(in HexSpriteMoveOnInfo info)
        => info.HexNumber == 0 && info.Sender is CombatMoveControl control
            && HexX == control.Destination.X && HexY == control.Destination.Y
            && control.MoveFlags.Contains(CombatMoveModes.WallCrushing) && control.UnitHexSprite.CanCrushWallUnder(this);

    // AoWTC.pas:3370
    private HexSpriteMoveOnResult CanMoveOnUnit(in HexSpriteMoveOnInfo info, HexSpriteMoveOnResult moveResult)
    {
        MovementHexSprite? movement;
        GameEngine engine = Engine;
        if (info.HexNumber == 0)
        {
            moveResult = new HexSpriteMoveOnResult(MovePoints.Impassable, Done: true);
            int hexY = HexY;
            int hexX = HexX;
            CombatMap combatMap = engine.CombatMap;
            movement = combatMap.MapContainer.MapLevels[0].Field[hexX, hexY].FindOwnedChild<MovementHexSprite>(MovementHexSprite.ClassId);
            if (movement is not null && movement.Enabled)
            {
                if (((CombatMoveControl)info.Sender).UnitHexSprite.Unit.Side == Unit.Side)
                {
                    return new HexSpriteMoveOnResult(0, Done: false);
                }
            }

            if (HexX != ((MoveControl)info.Sender).Destination.X && ((MoveControl)info.Sender).Destination.X != MapCoordinate.None.X)
            {
                return moveResult;
            }

            if (HexY != ((MoveControl)info.Sender).Destination.Y && ((MoveControl)info.Sender).Destination.Y != MapCoordinate.None.Y)
            {
                return moveResult;
            }

            if (!((CombatMoveControl)info.Sender).MoveFlags.Contains(CombatMoveModes.Move) && !((CombatMoveControl)info.Sender).MoveFlags.Contains(CombatMoveModes.MoveRanged) && combatMap.UnitSelection.MoveSettingsList.Count >= 2)
            {
                return moveResult;
            }

            if (((CombatMoveControl)info.Sender).UnitHexSprite.SelectedAbility <= -1 && (CombatObject.MeleeDamageTypes(((CombatMoveControl)info.Sender).UnitHexSprite.Unit) == DamageTypes.None || (Unit.GetAbilityEnabled(AbilityId.Flying) && !((CombatMoveControl)info.Sender).UnitHexSprite.Unit.GetAbilityEnabled(AbilityId.Flying))) && !((CombatMoveControl)info.Sender).MoveFlags.Contains(CombatMoveModes.MoveRanged) && !((CombatMoveControl)info.Sender).MoveFlags.Contains(CombatMoveModes.Move))
            {
                return moveResult;
            }

            if (((CombatMoveControl)info.Sender).UnitHexSprite.SelectedAbility == -1)
            {
                if (!((CombatMoveControl)info.Sender).MoveFlags.Contains(CombatMoveModes.Move) && !((CombatMoveControl)info.Sender).MoveFlags.Contains(CombatMoveModes.MoveRanged))
                {
                    if (Unit.Side == ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.Side)
                    {
                        return moveResult;
                    }
                }

                return moveResult with { Code = 0 };
            }

            AbilityCombatInfo abilityInfo = engine.GamePack.AbilityControl[AbilityId.FromInt32(((CombatMoveControl)info.Sender).UnitHexSprite.SelectedAbility)].GetCombatInfo(((CombatMoveControl)info.Sender).UnitHexSprite.Unit.Troop, info: default);
            if (abilityInfo.TargetTypes.Contains(CombatTargetTypes.Friend) && Unit.Side == ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.Side)
            {
                goto Touch;
            }

            AbilityCombatInfo enemyInfo = engine.GamePack.AbilityControl[AbilityId.FromInt32(((CombatMoveControl)info.Sender).UnitHexSprite.SelectedAbility)].GetCombatInfo(((CombatMoveControl)info.Sender).UnitHexSprite.Unit.Troop, info: default);
            if (!enemyInfo.TargetTypes.Contains(CombatTargetTypes.Enemy))
            {
                return moveResult;
            }

            if (Unit.Side == ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.Side)
            {
                return moveResult;
            }

        Touch:
            if (engine.GamePack.AbilityControl.GetAbility<TouchAbility>(AbilityId.FromInt32(((CombatMoveControl)info.Sender).UnitHexSprite.SelectedAbility)).CanTouch(((CombatMoveControl)info.Sender).UnitHexSprite.Unit, target: Unit))
            {
                return moveResult with { Code = 0 };
            }
        }
        else
        {
            int hexY = HexY;
            (int x, int y) = HexGeometry.CenterHexNumberToHex(HexX, hexY, info.HexNumber);
            if (moveResult.Code < 30)
            {
                moveResult = moveResult with { Code = ((MoveControl)info.Sender).MovePointTable.CostOf(info.MapField.TerrainNumber, overlayIndex: info.MapField.OverlayType.ToOriginal() - MovementTables.FirstOverlay) };
            }

            if (moveResult.Code <= -1)
            {
                return moveResult;
            }

            if (info.HexNumber >= 7)
            {
                return moveResult;
            }

            if (HexX == ((MoveControl)info.Sender).Destination.X && HexY == ((MoveControl)info.Sender).Destination.Y)
            {
                return moveResult;
            }

            if (Unit.Side == ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.Side)
            {
                return moveResult;
            }

            if (CombatObject.MeleeDamageTypes(Unit) == DamageTypes.None)
            {
                return moveResult;
            }

            if (Unit.IsLocked())
            {
                return moveResult;
            }

            if (Unit.GetAbilityEnabled(AbilityId.Flying) != ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.GetAbilityEnabled(AbilityId.Flying))
            {
                return moveResult;
            }

            if (((MoveControl)info.Sender).Destination.X >= 0 && ((MoveControl)info.Sender).Destination.Y >= 0 && HexGeometry.DeltaHexToRadius(x, y, ((MoveControl)info.Sender).Destination.X, ((MoveControl)info.Sender).Destination.Y) <= 1)
            {
                if (engine.CombatMap.MapContainer.MapLevels[0].Field[((MoveControl)info.Sender).Destination.X, ((MoveControl)info.Sender).Destination.Y].FindOwnedChild(ClassId) is not null)
                {
                    return moveResult;
                }
            }

            return moveResult with { Code = moveResult.Code > 96 ? 127 : moveResult.Code + 30 };
        }

        return moveResult;
    }

    // AoWTC.pas:3447
    public override void Activate()
    {
        base.Activate();
        SetUnitGraphicsResourceIndex(Unit.Troop.UnitGraphicsResourceIndex);
        Abilities = [];
        CreateTacticalBattleAbilityList();
        CombatMap combatMap = Engine.CombatMap;
        combatMap.FrameStarted += NewFrame;
        if (combatMap.ExplorationEnabled)
        {
            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Unit.Player);
            int visibilityRange = Unit.GetVisibilityRange();
            int hexY = HexY;
            int hexX = HexX;
            _ = combatMap.ExploreArea(hexX, hexY, 0, player: PlayerId.FromOriginal(playerNumber), range: visibilityRange);
        }

        ActionFrame = -1;
        SelectedAbility = -1;
        SelectedSpell = -1;
    }

    // AoWTC.pas:3339
    public override void Deactivate()
    {
        FindEngine()?.CombatMapOrNull?.FrameStarted -= NewFrame;

        Abilities.Clear();
        base.Deactivate();
    }

    // AoWTC.pas:3439
    public override void UpdateMapField(in HexSpriteMapFieldInfo info)
    {
        if (info.HexNumber == 0)
        {
            info.MapField.FieldFlags = info.MapField.FieldFlags | MapField.MoveOnFlag | MapField.MoveOverFlag | MapField.OwnerFlag;
        }
        else
        {
            if (info.HexNumber <= HexGeometry.NeighborCount)
            {
                info.MapField.FieldFlags = info.MapField.FieldFlags | MapField.MoveOnFlag;
            }
        }
    }

    // AoWTC.pas:3784
    public override void Select()
    {
        base.Select();
        CreateTacticalBattleAbilityList();
        SelectedAbility = -1;
        GameEngine engine = Engine;
        CombatMap combatMap = engine.CombatMap;
        if (combatMap.UnitSelection.TacticalBattleUnitHexSprite != this)
        {
            combatMap.UnitSelection.SetTacticalBattleUnitHexSprite(this);
        }

        _ = UnitGraphicsResource.SfxLibraries[UnitSheet.SelectSound].Play(0);
        CombatMap engineCombatMap = engine.CombatMap;
        if (engineCombatMap.SeatedCombatPlayer is { } seated && seated == Unit.CombatPlayer)
        {
            engineCombatMap.Players.GetPlayers(seated).LastUnit = Unit;
        }
    }

    // AoWTC.pas:3796
    public override void Unselect()
    {
        base.Unselect();
        if (FindEngine()?.CombatMapOrNull is { } combatMap)
        {
            if (combatMap.UnitSelection.TacticalBattleUnitHexSprite == this)
            {
                combatMap.UnitSelection.Unselect();
            }
        }
    }

    // AoWTC.pas:3357
    public override int GetMoveSteps()
    {
        switch (Engine.Registry.ReadMovementSpeed())
        {
            case GameSettings.MovementSpeed.Fast:
                int result = base.GetMoveSteps();
                return result > 8 ? result - 4 : 4;
            case GameSettings.MovementSpeed.Turbo:
                return 2;
            case GameSettings.MovementSpeed.Normal:
            default:
                return base.GetMoveSteps();
        }
    }

    // AoWTC.pas:3351
    public void Initialize(TacticalBattleUnit unit)
    {
        Unit = unit;
        Unit.UnitHexSprite = this;
    }

    // AoWTC.pas:3804
    public bool MeleeMoveTacticalBattle(MovePath path)
    {
        sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Unit.Player);
        if (Engine.StrategicMap.TokenManager.PlayerReady(PlayerId.FromOriginal(playerNumber)) && path.Count > 1)
        {
            TacticalBattleMeleeMoveTokenEvent? tokenEvent = CreateTacticalBattleMeleeMoveTokenEvent(Unit, path);
            if (tokenEvent is not null)
            {
                sbyte tokenPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Unit.Player);
                Engine.StrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(tokenPlayerNumber)).AddEvent(tokenEvent);
                return true;
            }
        }

        return false;
    }

    // AoWTC.pas:3836
    public int SelectAbility(int abilityId)
    {
        GameEngine engine = Engine;
        CombatMap combatMap = engine.CombatMap;
        combatMap.UnitSelection.DeactivateRangedPath();
        SelectedAbility = -1;
        int result = -1;
        if (combatMap.CurrentCombatPlayer == combatMap.SeatedCombatPlayer)
        {
            int index = -1;
            for (int i = 0, last = Abilities.Count - 1; i <= last; i++)
            {
                if (Abilities[i].Ability.Value == abilityId)
                {
                    index = i;
                }
            }

            if (!Unit.IsLocked() && Unit.MovePoints > 0 && Unit.CombatPlayer == combatMap.CurrentCombatPlayer && index < CombatAbilityCount && index > -1)
            {
                if (abilityId == AbilityId.SpellCasting.Value)
                {
                    if (Unit.Troop.Moves == Unit.MovePoints)
                    {
                        _ = engine.GamePack.AbilityControl[AbilityId.FromInt32(abilityId)].ActivateCombat(Unit.Troop);
                        SelectedSpell = -1;
                        SelectedAbility = abilityId;
                        result = index;
                    }
                }
                else
                {
                    GamePack gamePack = engine.GamePack;
                    CombatMode combatMode = gamePack.AbilityControl[AbilityId.FromInt32(abilityId)].GetCombatMode(Unit.Troop);
                    if (combatMode is >= CombatMode.ShortRange and <= CombatMode.LongRange)
                    {
                        if (Unit.Troop.Moves == Unit.MovePoints)
                        {
                            CombatMap engineCombatMap = engine.CombatMap;
                            engineCombatMap.UnitSelection.RangedPathHexSprite.Range = gamePack.AbilityControl[AbilityId.FromInt32(abilityId)].GetCombatMode(Unit.Troop) == CombatMode.ShortRange
                                ? ShortAbilityRange
                                : gamePack.AbilityControl[AbilityId.FromInt32(abilityId)].GetCombatMode(Unit.Troop) == CombatMode.MediumRange
                                    ? MediumAbilityRange
                                    : LongAbilityRange;

                            engineCombatMap.UnitSelection.RangedPathHexSprite.Selection = engineCombatMap.UnitSelection;
                            _ = engineCombatMap.DynamicFixedVisibleHexSprite.AddChild(engineCombatMap.UnitSelection.RangedPathHexSprite);
                            SelectedAbility = abilityId;
                            result = index;
                        }
                    }
                    else
                    {
                        SelectedAbility = abilityId;
                        result = index;
                    }
                }
            }
        }

        CombatMap getCountCombatMap = engine.CombatMap;
        for (int i = 0, last = getCountCombatMap.UnitSelection.MoveSettingsList.Count - 1; i <= last; i++)
        {
            MoveSettings moveSettings = getCountCombatMap.UnitSelection.MoveSettingsList[i];
            moveSettings.Path.Clear();
        }

        getCountCombatMap.UnitSelection.RangedPath.Clear();
        getCountCombatMap.UnitSelection.UpdateMoveCursor();
        engine.CombatMap.OnUnitChanged(this);
        return result;
    }

    // AoWTC.pas:3870
    public int SelectSpell(SpellId spellId)
    {
        GameEngine engine = Engine;
        CombatMap combatMap = engine.CombatMap;
        combatMap.UnitSelection.DeactivateRangedPath();
        SelectedSpell = spellId.Value;
        SpellCombatInfo info = engine.GamePack.SpellControl[spellId].GetCombatInfo(Unit.Troop);
        if (info.Range != 0)
        {
            combatMap.UnitSelection.RangedPathHexSprite.Range = info.Range == -1 ? WholeMapRange : info.Range.TruncateToUInt16();

            combatMap.UnitSelection.RangedPathHexSprite.Selection = combatMap.UnitSelection;
            _ = combatMap.DynamicFixedVisibleHexSprite.AddChild(combatMap.UnitSelection.RangedPathHexSprite);
        }

        int result = spellId.Value;
        for (int i = 0, last = combatMap.UnitSelection.MoveSettingsList.Count - 1; i <= last; i++)
        {
            MoveSettings moveSettings = combatMap.UnitSelection.MoveSettingsList[i];
            moveSettings.Path.Clear();
        }

        combatMap.UnitSelection.RangedPath.Clear();
        switch (engine.GamePack.SpellControl[spellId].BattleEffect)
        {
            case BattleEffectType.ScreenNESW:
            case BattleEffectType.SacredWrath:
            case BattleEffectType.Tremors:
            case BattleEffectType.HighPrayer:
            case BattleEffectType.ShockWave:
                _ = AbilityRangedTacticalBattle(0, 0);
                result = -1;
                Unselect();
                break;
            case BattleEffectType.None:
            case BattleEffectType.Arrow:
            case BattleEffectType.Rock:
            case BattleEffectType.Comet:
            case BattleEffectType.Touch:
            case BattleEffectType.Breath:
            case BattleEffectType.CometBall:
            case BattleEffectType.Effect:
            case BattleEffectType.FBExplosion:
            case BattleEffectType.ScreenNS:
            case BattleEffectType.Ray:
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
            case BattleEffectType.SWComet:
            case BattleEffectType.Dispel:
            case BattleEffectType.WallSmoke:
            case BattleEffectType.Blood:
            case BattleEffectType.AltArrow:
            case BattleEffectType.Geyser:
            case BattleEffectType.GeyserWater:
            case BattleEffectType.HailImpact:
            case BattleEffectType.Cloud:
            case BattleEffectType.CloudPuff:
            case BattleEffectType.HitGround:
            case BattleEffectType.HitWater:
            case BattleEffectType.PrayerGlow:
            case BattleEffectType.Resurrect:
            case BattleEffectType.FrostBeam:
            case BattleEffectType.Frost:
            case BattleEffectType.MindDecay:
            case BattleEffectType.DecayLeg:
            case BattleEffectType.DecayComet:
            case BattleEffectType.SacFlame:
            case BattleEffectType.Winds:
            case BattleEffectType.SacFire:
            case BattleEffectType.BreathDam:
            default:
                break;
        }

        engine.CombatMap.UnitSelection.UpdateMoveCursor();
        engine.CombatMap.OnUnitChanged(this);
        return result;
    }

    // AoWTC.pas:3895
    public void CreateTacticalBattleAbilityList()
    {
        Abilities.Clear();
        CombatAbilityCount = 0;
        GamePack gamePack = Engine.GamePack;
        foreach (CatalogSlot<Ability?> abilityRow in CatalogSequence.Range(gamePack.AbilityControl.Abilities, first: 1, last: AbilityIdExtensions.LastOriginalAbility))
        {
            int slot = abilityRow.Slot;
            if (Unit.GetAbilityEnabled(AbilityId.FromInt32(slot)))
            {
                CombatAbilityRef ability = new()
                {
                    Ability = AbilityId.FromInt32(slot)
                };
                if (gamePack.AbilityControl[AbilityId.FromInt32(slot)].GetControlType(Unit.Troop).Contains(AbilityControlTypes.CombatAction) && gamePack.AbilityControl[AbilityId.FromInt32(slot)].GetCombatMode(Unit.Troop) != CombatMode.Melee)
                {
                    Abilities.Insert(CombatAbilityCount, item: ability);
                    CombatAbilityCount += 1;
                }
                else
                {
                    Abilities.Add(ability);
                }
            }
        }
    }

    // AoWTC.pas:3910
    public void ListAbilities(DelphiStringCollection names, DelphiStringCollection? types, DelphiStringCollection? sources)
    {
        names.Clear();
        types?.Clear();

        sources?.Clear();

        GameEngine engine = Engine;
        for (int i = 0, last = Abilities.Count - 1; i <= last; i++)
        {
            CombatAbilityRef ability = Abilities[i];
            _ = names.AddObject(engine.GamePack.AbilityControl[ability.Ability].GetName(Unit.Troop), item: IntToObject(Abilities[i].Ability.Value));
            if (types is not null)
            {
                CombatAbilityRef ability2 = Abilities[i];
                AbilityType abilityType = engine.GamePack.AbilityControl[ability2.Ability].GetAbilityType();
                _ = types.Add(AbilityRules.TranslateResourceString(engine, text: GameTables.AbilityTypeTexts[(int)abilityType]));
            }

            if (sources is not null)
            {
                CombatAbilityRef ability2 = Abilities[i];
                _ = sources.Add(engine.GamePack.AbilityControl[ability2.Ability].GetSourceName(Unit.Troop));
            }
        }
    }

    // AoWTC.pas:3935
    public bool AbilityTouchMoveTacticalBattle(MovePath path)
    {
        sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Unit.Player);
        GameEngine engine = Engine;
        if (engine.StrategicMap.TokenManager.PlayerReady(PlayerId.FromOriginal(playerNumber)) && path.Count > 0)
        {
            if (path.Count > 1)
            {
                TokenEvent? tokenEvent = CreateTacticalBattleAbilityTouchMoveTokenEvent(Unit, path, abilityId: AbilityId.FromInt32(SelectedAbility));
                if (tokenEvent is not null)
                {
                    sbyte tokenPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Unit.Player);
                    Engine.StrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(tokenPlayerNumber)).AddEvent(tokenEvent);
                    return true;
                }
            }
            else
            {
                AbilityCombatInfo abilityInfo = engine.GamePack.AbilityControl[AbilityId.FromInt32(SelectedAbility)].GetCombatInfo(Unit.Troop, info: default);
                if (abilityInfo.TargetTypes.Contains(CombatTargetTypes.Friend))
                {
                    PathStep stepForY = path[0];
                    _ = AbilityRangedTacticalBattle(path[0].Location.X.TruncateToUInt16(), stepForY.Location.Y.TruncateToUInt16());
                }
            }
        }

        return false;
    }

    // AoWTC.pas:3952
    public bool AbilityRangedTacticalBattle(int x, int y)
    {
        sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Unit.Player);
        if (Engine.StrategicMap.TokenManager.PlayerReady(PlayerId.FromOriginal(playerNumber)))
        {
            CombatAbilityRangedTokenEvent? tokenEvent = CreateTacticalBattleAbilityRangedTokenEvent(Unit, x, y, abilityId: AbilityId.FromInt32(SelectedAbility), spellId: SelectedSpell);
            if (tokenEvent is not null)
            {
                sbyte tokenPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Unit.Player);
                Engine.StrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(tokenPlayerNumber)).AddEvent(tokenEvent);
                return true;
            }
        }

        return false;
    }

    private static ImmutableArray<AbilityId> StatusAbilities { get; } = [AbilityId.Charmed, AbilityId.Dominated, AbilityId.Seduced, AbilityId.Stunned, AbilityId.Cursed, AbilityId.Entangled, AbilityId.Frozen, AbilityId.Poisoned, AbilityId.Webbed, AbilityId.Vertigo, AbilityId.Possessed, AbilityId.FireAura, AbilityId.Burning, AbilityId.TurnedUndead];

    public static void OriginalUnitAssert(string message, string fileName, int lineNumber) => Assert(false, message, file: fileName, line: lineNumber);

    private static TacticalBattleMeleeMoveTokenEvent? CreateTacticalBattleMeleeMoveTokenEvent(TacticalBattleUnit unit, MovePath path)
    {
        TacticalBattleMeleeMoveTokenEvent tokenEvent = new(null) { Holder = unit };
        _ = tokenEvent.Setup(unit, path);

        return tokenEvent;
    }

    private static CombatAbilityTouchMoveTokenEvent? CreateTacticalBattleAbilityTouchMoveTokenEvent(TacticalBattleUnit unit, MovePath path, AbilityId abilityId)
    {
        CombatAbilityTouchMoveTokenEvent tokenEvent = new(null) { Holder = unit };
        _ = tokenEvent.Setup(unit, path);
        tokenEvent.AbilityId = abilityId;

        return tokenEvent;
    }

    private static CombatAbilityRangedTokenEvent? CreateTacticalBattleAbilityRangedTokenEvent(TacticalBattleUnit unit, int x, int y, AbilityId abilityId, int spellId)
    {
        return new CombatAbilityRangedTokenEvent(null)
        {
            Holder = unit,
            SourceX = unit.UnitHexSprite.HexX.TruncateToUInt16(),
            SourceY = unit.UnitHexSprite.HexY.TruncateToUInt16(),
            TargetX = x,
            TargetY = y,
            AbilityId = abilityId,
            SpellId = spellId,
        };
    }

    public enum SpriteAction : byte
    {
        Move = 0, MeleeHit = 1, MeleeMiss = 2, Ability = 3, Hit = 4, Killed = 5, StepUp = 6, StepBack = 7, Busy = 8, RoundAttack = 9, RoundAttackHit = 10, FreeStruck = 11, BreathAttack = 12
    }
}
