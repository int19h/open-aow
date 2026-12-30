// Translated from AoWE.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Terrain;
using Aow.Rtl.Host;

namespace Aow.Game.Combat;

internal enum CombatSound
{
    MeleeHit = 0,
    MeleeMiss = 1,
    Damage = 2,
    Death = 3,
}

// Troop. Party. Disabled. WallCombatFeaturesValue. Inherited: FID.
// FPosition. FStatus. FControlMode
public class CombatUnit : CombatObject
{
    // Combat.pas:1084
    public new const int ClassId = 131_745;

    // Combat.pas:1071
    public CombatUnit(CustomNode? owner) : base(owner) => ControlMode = CombatObjectControlModes.ConquerObject;

    // The troop the unit fights for. Null before SetUnit and after Dispose, for which a reader asks
    // TroopOrNull.
    [AllowNull]
    public Troop Troop { get; private set; }
    public Troop? TroopOrNull => Troop;

    private bool _holdsBattlePin;

    private CombatParty? _party;

    public bool Disabled { get; set; }

    public WallCombatFeatures WallCombatFeaturesValue { get; private set; }

    // Combat.pas:1078
    public override void Dispose()
    {
        SetUnit(null);
        base.Dispose();
    }

    // Combat.pas:1382
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        // Deliberate deviation (docs/specs/deviations.md, issue 439): under the binary mask 0x41 at
        // AoWEPACK.dpl 0x5572527C (Combat.pas:1386), TTranslateStorageStream enters the load
        // branch with the uninitialized local U declared at Combat.pas:1383 and replaces FUnit
        // with whatever it visited. The port keeps the in-place visit on TranslatePersister as a
        // fix of that original bug.
        if (persister.Loading)
        {
            Troop? troop = default;
            troop = persister.Created("Troop", objectValue: troop);
            SetUnit(troop);
        }
        else
        {
            Troop? persisted = persister.Created("Troop", objectValue: Troop);
            if (!ReferenceEquals(persisted, Troop))
            {
                SetUnit(persisted);
            }
        }

        Disabled = persister.Boolean("Disabled", value: Disabled);
    }

    // Combat.pas:1408
    public override (int CombatValue, int DamageValue) GetTargetCombatValueDamageValue(CombatObject target)
    {
        int damageValue;
        int combatValue;
        if (!Status.Contains(CombatObjectStatuses.Destroyed))
        {
            Troop troop = Troop;
            combatValue = 0;
            damageValue = 0;
            List<Ability> abilities = Engine.GamePack.AbilityControl.AbilitiesByType[(int)AbilityType.Combat];
            AbilityDamageValues values = default;
            int abilityValue;
            for (int i = abilities.Count - 1; i >= 0; i--)
            {
                Ability ability = abilities[i];
                if (troop.GetAbilityEnabled(ability.AbilityId))
                {
                    values = ability.TacticalBattleGetDamageValues(this, defender: target, damageValues: values);
                    if (values.SourceDamage > 0)
                    {
                        abilityValue = values.SourceDamage * values.SourceDamage / (values.TargetDamage + values.SourceDamage);
                        if (abilityValue <= 0)
                        {
                            abilityValue = 1;
                        }

                        if (abilityValue > combatValue)
                        {
                            combatValue = abilityValue;
                        }

                        if (values.SourceDamage > damageValue)
                        {
                            damageValue = values.SourceDamage;
                        }
                    }
                }
            }

            if (troop.GetAbilityEnabled(AbilityId.SpellCasting))
            {
                Ability ability = Engine.GamePack.AbilityControl[AbilityId.SpellCasting];
                values = ability.TacticalBattleGetDamageValues(this, defender: target, damageValues: values);
                if (values.SourceDamage > 0)
                {
                    abilityValue = values.SourceDamage * values.SourceDamage / (values.TargetDamage + values.SourceDamage);
                    if (abilityValue <= 0)
                    {
                        abilityValue = 1;
                    }

                    if (abilityValue > combatValue)
                    {
                        combatValue = abilityValue;
                    }

                    if (values.SourceDamage > damageValue)
                    {
                        damageValue = values.SourceDamage;
                    }
                }
            }
        }
        else
        {
            combatValue = 0;
            damageValue = 0;
        }
        return (combatValue, damageValue);
    }

    // Combat.pas:1450
    public override int GetTargetWallCombatValue(CombatObject target)
    {
        // A possessed unit leaves an entry without a unit. The original fails on it (deviations.md section 234).
        bool hasNoUnit = TroopOrNull is null && !GateSwitches.EmulateOriginalBugs;
        return !hasNoUnit && target is CombatUnit targetUnit && !target.Status.Contains(CombatObjectStatuses.Destroyed)
            ? Combat.CombatData.Players.GetPlayers(CombatPlayer!.Value).SideIndex == 1
                ? Troop.GetCombatValue(targetUnit.Troop, mode: 1)
                : Troop.GetCombatValue(targetUnit.Troop, mode: 2)
            : 0;
    }

    // Combat.pas:1554
    public override int GetTargetPriority()
    {
        if (TargetPriorityInvalid)
        {
            _ = base.GetTargetPriority();
            int commandingTargetPriority = CommandingTargetPriority();
            TargetPriority += commandingTargetPriority;
            return TargetPriority;
        }

        return TargetPriority;
    }

    // Combat.pas:1566
    public override int GetTargetStrength()
    {
        if (TargetStrengthInvalid)
        {
            _ = base.GetTargetStrength();
            int commandingTargetStrength = CommandingTargetStrength();
            TargetStrength += commandingTargetStrength;
            return TargetStrength;
        }

        return TargetStrength;
    }

    // Combat.pas:1136
    public override bool IsEnabled => TroopOrNull is { IsRetired: false } && ((CombatObjectStatuses.Destroyed | CombatObjectStatuses.Fled) & Status) == CombatObjectStatuses.None && !Disabled;

    // Narrow gate for a summon retired by DispelMagicCombatAction before its lethal damage runs:
    // checks Troop is non-null and retired while not Destroyed, Fled, or Disabled, leaving GetEnabled false.
    internal bool IsDamageableDispelledSummon()
        => TroopOrNull is { IsRetired: true } && ((CombatObjectStatuses.Destroyed | CombatObjectStatuses.Fled) & Status) == CombatObjectStatuses.None && !Disabled;

    internal virtual int ExecuteDispelledSummonDamageCore(int damage) => ExecuteDamage(damage);

    // Combat.pas:1142
    public override bool IsLocked() => Troop.GetAbilityEnabled(AbilityId.Frozen) || Troop.GetAbilityEnabled(AbilityId.Webbed) || Troop.GetAbilityEnabled(AbilityId.Stunned) || Troop.GetAbilityEnabled(AbilityId.Entangled) || Troop.GetAbilityEnabled(AbilityId.TurnedUndead);

    // Combat.pas:1459
    public override int GetAttack() => Troop.GetAttack();

    // Combat.pas:1462
    public override int GetDefense() => Troop.GetDefense();

    // Combat.pas:1465
    public override int GetResistance() => Troop.GetResistance();

    // Combat.pas:1468
    public override int GetDamage() => Troop.GetDamage();

    // Combat.pas:1471
    public override DamageTypes ImmunityTypes => Troop.ImmunityTypes | Combat.CombatData.ImmunityTypes;

    // Combat.pas:1474
    public override DamageTypes ProtectionTypes => Troop.ProtectionTypes;

    // Combat.pas:1282
    public override int Hits => TroopOrNull is not null ? Troop.Hits : 0;// { Direct field test retains the receiver. }// { No cast temporary. }

    // Combat.pas:1289
    public override int HitPoints => TroopOrNull is not null ? Troop.GetHitPoints() : 0;// { Direct field test retains the receiver. }// { No cast temporary. }

    // Combat.pas:1296
    public override void SetHitPoints(int hitPoints)
        // { Direct nil guard. }
        // { No cast temporary. }
        => TroopOrNull?.SetHitPoints((sbyte)hitPoints);

    // Combat.pas:1260
    public override Alignment GetAlignment() => Troop.GetAlignment();

    // Combat.pas:1257
    public override int Moves => Troop.Moves;

    // Combat.pas:1477
    public override int Experience => Troop.GetExperience();

    // Combat.pas:1480
    public override void SetExperience(int experience)
    {
        if (TroopOrNull is { IsRetired: false })
        {
            Troop.SetExperience(experience);
        }
    }

    // Combat.pas:1483
    public override int Level => CountDomain.WholeOrByte(Troop.UnitLevel);

    // Combat.pas:1095
    public override int GetVisibilityRange()
    {
        Troop? troop = TroopOrNull;
        int result;
        if (troop is not null)
        {
            int level = troop.GetAbilityLevel(AbilityId.Vision);
            result = level != 0 ? (level * 2) + 4 : 4;

            if (Combat.ExplorationSite == (byte)ExplorationSiteKind.Site && !Troop.GetAbilityEnabled(AbilityId.NightVision))
            {
                return (result + 1) / 2;
            }
        }
        else
        {
            return 0;
        }

        return result;
    }

    // Combat.pas:1266
    public override bool GetAbilityEnabled(AbilityId abilityId) => TroopOrNull is not null && Troop.GetAbilityEnabled(abilityId);

    // Combat.pas:1271
    public override void SetAbilityEnabled(AbilityId abilityId, bool enabled)
    {
        if (enabled)
        {
            Troop.AddOwnAbility(Engine.GamePack.AbilityControl[abilityId]);
        }
        else
        {
            Troop.RemoveOwnAbility(abilityId);
        }
    }

    // Combat.pas:1274
    public override int GetAbilityLevel(AbilityId abilityId) => Troop.GetAbilityLevel(abilityId);

    // Combat.pas:1263
    public override AbilityOwner? AbilityOwner => Troop;

    // Combat.pas:1178
    public override void Activate(Battle combat)
    {
        base.Activate(combat);
        UpdateParty();
        UpdateWallCombatFeatures();
    }

    // Combat.pas:1186
    public override void Deactivate()
    {
        base.Deactivate();
        UpdateParty();
    }

    // Combat.pas:1396
    public override void ObjectDestroyed(CombatObject combatObject)
    {
        base.ObjectDestroyed(combatObject);
        if (Disabled && combatObject is CombatUnit combatUnit)
        {
            Troop? troop = combatUnit.TroopOrNull;
            if (troop is not null && troop.IsTransporter() && combatUnit.Position >>> 4 == Position >>> 4)
            {
                DestroyObject();
            }
        }
    }

    // Combat.pas:1193
    public override void Initialize(Battle combat)
    {
        base.Initialize(combat);
        if (Troop is Leader)
        {
            combat.CombatData.InvolvedLeaders.Add(CombatPlayer!.Value);
        }
    }

    // Combat.pas:1200
    public override void Finalize(FinalizeMode mode)
    {
        if (!Status.Contains(CombatObjectStatuses.Destroyed) && TroopOrNull is { IsRetired: false } && !Troop.GetAbilityEnabled(AbilityId.CombatResurrected) && !Troop.GetAbilityEnabled(AbilityId.Decay))
        {
            CombatParty? party;
            if (mode != FinalizeMode.All)
            {
                if ((Position & 0xF) < UnitPositionControl.PositionCount)
                {
                    party = Combat.CombatData.Parties.ItemOrNull((byte)(Position >>> 4));
                    if (party is not null && party.PlayerIndex == CombatPlayer)
                    {
                        sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Player);
                        ArmyHexSprite? placed;
                        if (Engine.StrategicMap.Players[playerNumber].GameOverStatus == GameOverStatus.Lost)
                        {
                            placed = Troop.Place(party.Location.X, party.Location.Y, mapLevel: party.Location.MapLevel, player: PlayerId.Independent, mode: UnitPlaceModes.NeglectEmptyPlayerLocation);
                        }
                        else
                        {
                            sbyte placedPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Player);
                            placed = Troop.Place(party.Location.X, party.Location.Y, mapLevel: party.Location.MapLevel, player: PlayerId.FromOriginal(placedPlayerNumber), mode: UnitPlaceModes.NeglectEmptyPlayerLocation);
                        }

                        if (placed is not null)
                        {
                            Dispose();
                        }
                    }
                }
            }
            else
            {
                party = (Position & 0xF) < UnitPositionControl.PositionCount ? Combat.CombatData.Parties.ItemOrNull((byte)(Position >>> 4)) : null;

                if (party is null || party.Location.IsPlaced)
                {
                    sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Player);
                    ArmyHexSprite? placed;
                    if (Engine.StrategicMap.Players[playerNumber].GameOverStatus == GameOverStatus.Lost)
                    {
                        placed = Troop.Place(Combat.CombatData.Location.X, Combat.CombatData.Location.Y, mapLevel: Combat.CombatData.Location.MapLevel, player: PlayerId.Independent, mode: UnitPlaceModes.ScanArea);
                    }
                    else
                    {
                        sbyte placedPlayerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Player);
                        placed = Troop.Place(Combat.CombatData.Location.X, Combat.CombatData.Location.Y, mapLevel: Combat.CombatData.Location.MapLevel, player: PlayerId.FromOriginal(placedPlayerNumber), mode: UnitPlaceModes.ScanArea);
                    }

                    // The original ends a unit that finds no place. The battle returns it then (deviations.md section 260).
                    if (placed is not null || GateSwitches.EmulateOriginalBugs)
                    {
                        Dispose();
                    }
                }
                else
                {
                    if (party is not null && party.PlayerIndex != CombatPlayer)
                    {
                        sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Player);
                        _ = Troop.Place(Combat.CombatData.Location.X, Combat.CombatData.Location.Y, mapLevel: Combat.CombatData.Location.MapLevel, player: PlayerId.FromOriginal(playerNumber), mode: UnitPlaceModes.ScanArea);
                    }
                }
            }
        }
        else
        {
            Dispose();
        }
    }

    // Combat.pas:1494
    public override bool SupportCombatMode(CombatModes modes)
    {
        if (TroopOrNull is not { } troop || troop.GetHitPoints() <= 0)
        {
            return false;
        }

        foreach (Ability ability in troop.AvailableAbilities.Reversed)
        {
            if (troop.GetAbilityEnabled(ability.AbilityId) && modes.Contains(ability.GetCombatMode(troop).ToFlag()))
            {
                return true;
            }
        }

        return false;
    }

    // Combat.pas:1151
    public override WallCombatFeatures WallCombatFeatures() => WallCombatFeaturesValue;

    // Combat.pas:1247
    public override void PlaySfx(int sound)
    {
        switch (sound)
        {
            case (int)CombatSound.MeleeHit:
                int unitGraphicsResourceIndex = Troop.UnitGraphicsResourceIndex;
                UnitGraphicsResource? unitGraphicsResource = Engine.GamePack.UnitGraphicsResources[unitGraphicsResourceIndex];
                _ = unitGraphicsResource.SfxLibraries[2].Play(0);
                break;
            case (int)CombatSound.MeleeMiss:
                int resourceIndex = Troop.UnitGraphicsResourceIndex;
                UnitGraphicsResource? fUnitGraphicsResourcesUnitGraphicsResource = Engine.GamePack.UnitGraphicsResources[resourceIndex];
                _ = fUnitGraphicsResourcesUnitGraphicsResource.SfxLibraries[2].Play(1);
                break;
            case (int)CombatSound.Damage:
                int unitGraphicsResourceIndex2 = Troop.UnitGraphicsResourceIndex;
                UnitGraphicsResource? unitGraphicsResource2 = Engine.GamePack.UnitGraphicsResources[unitGraphicsResourceIndex2];
                _ = unitGraphicsResource2.SfxLibraries[3].Play(0);
                break;
            case (int)CombatSound.Death:
                int unitGraphicsResourceIndex3 = Troop.UnitGraphicsResourceIndex;
                UnitGraphicsResource? unitGraphicsResource3 = Engine.GamePack.UnitGraphicsResources[unitGraphicsResourceIndex3];
                _ = unitGraphicsResource3.SfxLibraries[4].Play(0);
                break;
            default:
                break;
        }
    }

    // Combat.pas:1115
    public override void NewTurn(CombatPlayerId combatPlayerIndex)
    {
        base.NewTurn(combatPlayerIndex);
        Troop? troop = TroopOrNull;
        if (troop is { IsRetired: false })
        {
            troop.TriggerNewCombatTurn(this, combatPlayer: combatPlayerIndex);
        }
    }

    // Combat.pas:1127
    public override void CombatDone()
    {
        base.CombatDone();
        Troop? troop = TroopOrNull;
        if (troop is { IsRetired: false })
        {
            troop.TriggerCombatDone(this);
        }
    }

    // Combat.pas:1604
    public override void Show(int frame, int direction, int x, int y, in LockedSurface surface)
    {
        UnitShowInfo info = default;
        Troop? troop = TroopOrNull;
        if (troop is not null)
        {
            info.Direction = (byte)direction;
            info.Overlays = UnitOverlayModes.HitPoints | UnitOverlayModes.Rank | UnitOverlayModes.Combat;
            info.Animation = UnitAnimation.StandStill;
            if (((CombatObjectStatuses.Destroyed | CombatObjectStatuses.Fled) & Status) != CombatObjectStatuses.None)
            {
                info.Frame = 0;
                info.Looped = false;
            }
            else
            {
                info.Frame = frame;
                info.Looped = true;
            }

            _ = troop.Show(x, y, lockedSurface: surface, info);
            if (Status.Contains(CombatObjectStatuses.Fled))
            {
                ImageDraw.Required(Engine.GamePack.CombatImages, index: 7).Show(x + 18, y + 10, lockedSurface: surface);
            }
        }
    }

    // Combat.pas:1628
    public override void ShowAttackAnimation(int frame, int direction, int x, int y, in LockedSurface surface)
    {
        UnitShowInfo info = default;
        // { Direct field receiver. }
        if (TroopOrNull is not null)
        {
            info.Direction = (byte)direction;
            info.Overlays = UnitOverlayModes.HitPoints | UnitOverlayModes.Rank | UnitOverlayModes.Combat;
            info.Animation = UnitAnimation.Attack;
            info.Frame = frame;
            info.Looped = false;
            _ = Troop.Show(x, y, lockedSurface: surface, info);
        }
    }

    // Combat.pas:1644
    public override void ShowHitAnimation(int frame, int direction, int x, int y, in LockedSurface surface)
    {
        UnitShowInfo info = default;
        // { Direct field receiver. }
        if (TroopOrNull is not null)
        {
            info.Direction = (byte)direction;
            info.Overlays = UnitOverlayModes.HitPoints | UnitOverlayModes.Rank | UnitOverlayModes.Combat;
            info.Animation = UnitAnimation.Hit;
            info.Frame = frame;
            info.Looped = false;
            _ = Troop.Show(x, y, lockedSurface: surface, info);
        }
    }

    // Combat.pas:1159
    public override DamageTypes ExecuteDamageEffectsRole(DamageTypes damageTypes) => Troop.ExecuteDamageEffectsRole(damageTypes);

    // Combat.pas:1544
    public override void Surrender()
    {
        if (HitPoints != 0)
        {
            SetHitPoints(0);
        }

        Status |= CombatObjectStatuses.Destroyed;
        ResetTargets();
        if (Troop is Leader)
        {
            Combat.CombatData.DefeatedLeaders.Add(CombatPlayer!.Value);
        }

        Combat.ObjectDestroyed(this);
        if (TroopOrNull is not null)
        {
            KillUnit();
        }
    }

    // Combat.pas:1525
    public override void DestroyObject()
    {
        if (HitPoints != 0)
        {
            SetHitPoints(0);
        }

        Status |= CombatObjectStatuses.Destroyed;
        Troop? troop = TroopOrNull;
        if (troop is not null && !GateSwitches.EmulateOriginalBugs && troop.GetAbilityEnabled(AbilityId.Possessed))
        {
            // Only the body dies. The original asks the abilities from the last to the first, and which of them it
            // still asks after the spirit is back depends on their numbers (deviations.md section 233).
            Engine.GamePack.AbilityControl[AbilityId.Possessed].CombatObjectDestroyed(this);
        }
        else if (troop is not null)
        {
            // This walk asks the whole catalog, because a callback can change the unit. A possessed unit leaves its
            // Incarnate behind, and from then on the original asks the Incarnate.
            foreach (CatalogSlot<Ability?> row in CatalogSequence.Reverse(Engine.GamePack.AbilityControl.Abilities))
            {
                if (row.Entry is { } ability && Troop.GetAbilityEnabled(ability.AbilityId))
                {
                    ability.CombatObjectDestroyed(this);
                }
            }
        }

        if (Status.Contains(CombatObjectStatuses.Destroyed))
        {
            ResetTargets();
            if (Troop is Leader)
            {
                Combat.CombatData.DefeatedLeaders.Add(CombatPlayer!.Value);
            }

            Combat.ObjectDestroyed(this);
            if (TroopOrNull is not null)
            {
                KillUnit();
            }
        }
    }

    // Combat.pas:1154
    public override DamageTypes ExecuteDamageEffects(DamageTypes damageTypes)
        => TroopOrNull is { IsRetired: false } ? Troop.ExecuteCombatDamageEffects(Combat, damageTypes) : DamageTypes.None;

    // Combat.pas:1486
    public override string IdString()
    {
        string result = Combat.CombatData.Players.GetPlayers(CombatPlayer!.Value).SideIndex == 0 ? "A" : "D";
        if (TroopOrNull is not null)
        {
            string name = Troop.GetName();
            return $"{result}({((int)Position).ToString(CultureInfo.InvariantCulture)})={name}";
        }
        else
        {
            return $"{result}({((int)Position).ToString(CultureInfo.InvariantCulture)})";
        }
    }

    // Combat.pas:1358
    // A departing troop leaves play here when it can retire and has no owner once the party lets
    // go: a troop killed in the battle, one the battle created or decayed, or a logbook or viewer
    // copy. RetireForLeavePlay retires it while this unit still holds its battle pin, so the pin
    // release disposes it once, or a later operation pin does. A second battle unit still naming
    // the troop keeps it. A predictor that still names the troop does not keep it. A transfer holds
    // SuspendLeavePlay so the troop stays in play. A survivor back on a map army has an owner and
    // stays.
    public virtual void SetUnit(Troop? troop)
    {
        Troop? previousTroop = TroopOrNull;
        if (previousTroop != troop)
        {
            if (previousTroop is not null)
            {
                CombatParty? party = _party;
                if (party is not null && !previousTroop.IsDisposed && previousTroop.Owner == party.Army)
                {
                    previousTroop.SetOwner(null);
                }

                if (previousTroop is { IsDisposed: false, Owner: null })
                {
                    previousTroop.RetireForLeavePlay(heldBattlePin: true);
                }

                bool holdsPin = _holdsBattlePin;
                _holdsBattlePin = false;
                Troop = null;
                previousTroop.ReleaseBattlePin(holdsPin);
            }

            if (troop is not null)
            {
                InstallTroop(troop);
            }
        }
    }

    // The install half of SetUnit. The battle pin comes before the party army add, so a retirement
    // while the troop joins the party army waits for this unit. A throw gives the battle pin back.
    private void InstallTroop(Troop troop)
    {
        _holdsBattlePin = troop.AddBattlePin();
        Troop = troop;
        try
        {
            CombatParty? party = _party;
            if (party is not null && !Status.Contains(CombatObjectStatuses.Destroyed) && !troop.IsRetired)
            {
                _ = party.Army.AddUnit(troop);
            }
        }
        catch
        {
            bool holdsPin = _holdsBattlePin;
            _holdsBattlePin = false;
            Troop = null;
            troop.ReleaseBattlePin(holdsPin);
            throw;
        }
    }

    // Combat.pas:1522
    public virtual void KillUnit() => Troop.Killed();

    // Combat.pas:1087
    public void Setup(byte id, int side, Troop? troop, byte position, CombatPlayerId combatPlayerIndex)
    {
        Id = id;
        Position = position;
        SetCombatPlayer(combatPlayerIndex);
        SetUnit(troop);
    }

    // Combat.pas:1164
    public void UpdateWallCombatFeatures()
    {
        Troop? troop = TroopOrNull;
        if (troop is not null && !Status.Contains(CombatObjectStatuses.Destroyed))
        {
            WallCombatFeaturesValue = troop.GetWallCombatFeatures();
            // Issue 409 (docs/specs/deviations.md section 8): wall passing in a battle is the wall's own rule
            // on the battle location's terrain, which the fast battle's siege registration and wall checks
            // read here. The original takes abilities 1, 165, 36 and 66 on any terrain (Unit.PAS:181-184),
            // and the gate's emulation keeps that.
            if (!GateSwitches.EmulateOriginalBugs && CombatOrNull is not null)
            {
                WallCombatFeaturesValue &= ~Game.Combat.WallCombatFeatures.WallPassing;
                if (CityWall.CanCross(troop, terrainNumber: Combat.CombatData.TerrainAndOverlayTypes[0]))
                {
                    WallCombatFeaturesValue |= Game.Combat.WallCombatFeatures.WallPassing | Game.Combat.WallCombatFeatures.Participate;
                }
            }

            if (Troop.GetAbilityEnabled(AbilityId.SpellCasting) && Engine.GamePack.AbilityControl.GetAbility<SpellCastingAbility>(AbilityId.SpellCasting).CanCastBreachWallSpell(Troop))
            {
                WallCombatFeaturesValue |= Game.Combat.WallCombatFeatures.WallBreaching;
            }
        }
        else
        {
            WallCombatFeaturesValue = Game.Combat.WallCombatFeatures.None;
        }
    }

    // Combat.pas:1303
    public void SetParty(CombatParty? party)
    {
        if (party != _party)
        {
            if (_party is not null && TroopOrNull is { IsDisposed: false })
            {
                Troop.SetOwner(null);
            }

            _party = party;
            CombatParty? currentParty = _party;
            if (currentParty is not null && TroopOrNull is { IsDisposed: false, IsRetired: false })
            {
                Troop.SetOwner(currentParty.Army);
                // The owner change above keeps the party.
                _party!.Army.UpdateFormation();
            }
        }
    }

    // Combat.pas:1319
    public void UpdateParty()
    {
        CombatParty? party;
        if (Status.Contains(CombatObjectStatuses.Activated))
        {
            // As in the original the party of an active unit is read without a test.
            party = Combat.CombatData.Parties.ItemOrNull((byte)(Position >>> 4));
            if (CombatPlayer != party!.PlayerIndex || Status.Contains(CombatObjectStatuses.Destroyed) || TroopOrNull is { IsRetired: true })
            {
                party = null;
            }
        }
        else
        {
            party = null;
        }

        SetParty(party);
    }

    // Combat.pas:1512
    public void SetStatus(CombatObjectStatuses status)
    {
        if (status.Contains(CombatObjectStatuses.Fled) && !Status.Contains(CombatObjectStatuses.Fled))
        {
            Status = status;
            Combat.CheckTerminate();
        }
        else
        {
            Status = status;
        }
    }

    // Combat.pas:1578
    public int CommandingTargetPriority()
    {
        int result = 0;
        for (int i = 0; i < CombatAbilityTables.CommandingPriorityAbilityIds.Length; i++)
        {
            if (GetAbilityEnabled(CombatAbilityTables.CommandingPriorityAbilityIds[i]))
            {
                CommandAbilityData? data = Engine.GamePack.AbilityControl.GetAbility<CommandAbility>(CombatAbilityTables.CommandingPriorityAbilityIds[i]).GetData(Troop);
                if (data is not null)
                {
                    result += data.CommandingTargetPriority(Combat);
                }
            }
        }

        return result;
    }

    // Combat.pas:1591
    public int CommandingTargetStrength()
    {
        int result = 0;
        for (int i = 0; i < CombatAbilityTables.CommandingStrengthAbilityIds.Length; i++)
        {
            if (GetAbilityEnabled(CombatAbilityTables.CommandingStrengthAbilityIds[i]))
            {
                CommandAbilityData? data = Engine.GamePack.AbilityControl.GetAbility<CommandAbility>(CombatAbilityTables.CommandingStrengthAbilityIds[i]).GetData(Troop);
                if (data is not null)
                {
                    result += data.CommandingTargetStrength(Combat);
                }
            }
        }

        return result;
    }
}
