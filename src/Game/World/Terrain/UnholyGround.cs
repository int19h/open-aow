// Translated from UnHolyG.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Combat;

using Aow.Game.Draw;
using Aow.Game.Draw.Animations;

using Aow.Game.Events;

using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.World.Terrain;

// Mode, Player, Duration, OriginalOverlay
public class UnholyGround(CustomNode? owner) : ImageLibraryTerrainMapObject(owner), IArmyPresenceObserver, IFieldHazard, ITurnCycle
{

    // UnHolyG.pas:93
    public new const int ClassId = 131_985;

    public UnholySummonings Mode { get; set; }

    public PlayerId? Player { get; set; } = PlayerId.Independent;
    // Null stays for ever, as the 0 of a new object does.
    public int? Duration { get; set; } = 0;
    // The overlay of the field before the spell. Null when it had none. The original starts with the overlay 0.
    public OverlayType? OriginalOverlay { get; set; } = OverlayType.Mountain;

    // UnHolyG.pas:204
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Player = persister.OptionalPlayer("Player", value: Player, fallback: -1, width: IdWidth.SByte);
        Duration = CountDomain.Duration(persister, field: "Duration", value: Duration, objectName: "UnholyGround");
        OriginalOverlay = persister.KeptOverlay("OriginalOverlay", value: OriginalOverlay, objectName: nameof(UnholyGround));
    }

    // UnHolyG.pas:243
    public virtual void StartTurnAfterChildren(PlayerId? player) => NewTurn(player ?? PlayerId.FromInt32(PlayerId.NoneValue));

    // UnHolyG.pas:249
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        if (!Mode.Contains(UnholySummonings.Summoning))
        {
            base.Show(pixelXSurface, pixelYSurface, lockedSurface);
        }
    }

    // UnHolyG.pas:190
    public override bool PlaceOnMap()
    {
        bool result = base.PlaceOnMap();
        if (result)
        {
            int hexY = HexY;
            int hexX = HexX;
            UpdateMapFields(Owner.Owner, hexX, hexY);
        }

        return result;
    }

    // UnHolyG.pas:196
    public override void RemoveFromMap()
    {
        MapLevel level = Owner.Owner;
        base.RemoveFromMap();
        UpdateMapFields(level, StoredHexX, StoredHexY);
    }

    public virtual void ArmyArrived(ArmyHexSprite sprite, MapFieldVisit visit)
    {
        if (base.Resource.TerrainList.Terrain[visit.HexNumber].Value is not null)
        {
            ArmyPlaced(sprite);
        }
    }

    public virtual bool? Endangers(ArmyHexSprite sprite, MapFieldVisit visit)
    {
        if (base.Resource.TerrainList.Terrain[visit.HexNumber].Value is not null)
        {
            if (CanDoDamage(sprite.Army.Units))
            {
                return true;
            }
        }
        return null;
    }

    public override void RestoreTerrain(MapFieldVisit visit)
    {
        // The original leaves out player 0 (deviations.md section 125).
        if (base.Resource.TerrainList.Terrain[visit.HexNumber].Value is not null && EndsEarly(Player, daysRemaining: Duration))
        {
            RestoreTerrain();
        }
    }

    // UnHolyG.pas:212
    public override int CanMoveOver(in HexSpriteSenderInfo info)
    {
        return base.Resource.TerrainList.Terrain[info.HexNumber].Value is not null
            ? !CanDoDamage(((MoveControl)info.Sender).Settings.Units.Units) ? 1 : 0
            : 1;
    }

    // UnHolyG.pas:184
    public override void UpdateMapField(in HexSpriteMapFieldInfo info)
    {
        if (base.Resource.TerrainList.Terrain[info.HexNumber].Value is not null)
        {
            info.MapField.FieldFlags = info.MapField.FieldFlags | MapField.MoveOverFlag;
        }
    }

    // UnHolyG.pas:96
    public void TriggerArmyDamage(ArmyHexSprite army)
    {
        int damaged = 0;
        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
        ArmyEventLog log = new(null, holder: CreationHolder())
        {
            ArmyText = AbilityRules.TranslateResourceString(Engine, text: s_unholyGroundDamageText),
        };
        string unholyGroundDamage = AbilityRules.TranslateResourceString(Engine, text: s_unholyGroundDamageText);
        _ = log.ArmyMessages.Add(unholyGroundDamage);
        log.ArmyIcon = 2;
        Army? armyLocal = army.Army;
        for (int i = 0, last = armyLocal.Units.Count - 1; i <= last; i++)
        {
            Troop? troop = armyLocal.Units[i];
            bool condition = troop.GetAlignment() != Alignment.Unaligned;
            if (condition)
            {
                Alignment alignment = troop.GetAlignment();
                condition = AlignmentTables.PureGoodAlignments.Contains(alignment.ToFlag());
            }

            if (condition && !troop.GetAbilityEnabled(AbilityId.Flying))
            {
                int damage = troop.ExecuteDamageRole(4, damage: 3, damageTypes: DamageTypes.Death);
                if (damage > troop.GetHitPoints())
                {
                    damage = troop.GetHitPoints();
                }

                if (damage != 0)
                {
                    troop.SetHitPoints((sbyte)(troop.GetHitPoints() - damage));
                    damaged += 1;
                }

                log.DamageValues.Add(damage.TruncateToByte());
                log.DamageTypes.Add(((int)DamageType.Death).TruncateToByte());
            }
            else
            {
                log.DamageValues.Add(0);
                log.DamageTypes.Add(((int)DamageType.Death).TruncateToByte());
            }
        }

        log.Player = armyLocal.Player;
        // The original asks the hex for its army, which can be another one (deviations.md section 220).
        log.ArmyView.Setup(armyLocal, units: TroopSelection.All(armyLocal));

        log.ValidateGameOver();
        if (damaged != 0)
        {
            EventLog.DistributeLocationEventLog(y: HexY, mapLevel: HexLevel, x: HexX, log: log, player: log.Player, execute: true);
        }

        army.Army.Validate();
    }

    // UnHolyG.pas:142
    public void ArmyPlaced(ArmyHexSprite army)
    {
        if (!Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            TriggerArmyDamage(army);
        }
    }

    // UnHolyG.pas:147
    public void RestoreTerrain()
    {
        MapField? field = Owner;
        OverlayType? overlay = OriginalOverlay;
        Dispose();
        // The original asks "above 0", so the overlay 0, a mountain, does not come back either.
        if (overlay is { } kept and not OverlayType.Mountain)
        {
            Engine.StrategicMap.PlaceTerrain(field.HexX, field.HexY, mapLevel: field.HexLevel, terrainType: field.TryGetTerrain(), overlayType: kept);
        }
    }

    // UnHolyG.pas:157
    public void NewTurn(PlayerId player)
    {
        ArmyHexSprite? army = Owner.FindArmyHexSprite();
        if (army is not null && player == army.Army.Player)
        {
            TriggerArmyDamage(army);
        }

        if (player == Player && Duration is { } days && days > 0)
        {
            Duration = CountDomain.StepDownByte(days);
            if (Duration == 0)
            {
                RestoreTerrain();
            }
        }
    }

    // UnHolyG.pas:169
    public bool CanDoDamage(UnitCollection units)
        => units.FindLastIndex(Harms) >= 0;

    internal static bool Harms(Troop troop)
        => !troop.ImmunityTypes.Contains(DamageTypes.Death)
            && troop.GetAlignment() != Alignment.Unaligned
            && AlignmentTables.PureGoodAlignments.Contains(troop.GetAlignment().ToFlag())
            && !troop.GetAbilityEnabled(AbilityId.Flying);

    public FieldHazards HazardsOn(MapFieldVisit visit) => base.Resource.TerrainList.Terrain[visit.HexNumber].Value is not null ? FieldHazards.UnholyGround : FieldHazards.None;

    // UnHolyG.pas:254
    public void ShowSummonAnimation(Animation animation, int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        int hexLevel = animation.HexLevel;
        int hexY = animation.HexY;
        int hexX = animation.HexX;
        StrategicMap strategicMap = Engine.StrategicMap;
        MapField field = strategicMap.MapContainer.GetField(hexX, hexY, hexLevel);
        if (this == field.FindOwnedChild(ClassId) && Engine.AnimationDetail != 0 && animation.FrameCounter == 0)
        {
            bool condition = PlayerIdExtensions.ToOriginal(strategicMap.SeatedPlayer) == animation.Tag;
            if (!condition)
            {
                int hexLevel2 = HexLevel;
                int hexY2 = HexY;
                int hexX2 = HexX;
                condition = strategicMap.WatchingTerrain(hexX2, hexY2, mapLevel: hexLevel2, radius: 0);
            }

            if (condition)
            {
                _ = Engine.GamePack.SpellControl[SpellId.EvilWoods].CastSounds.Play(0);
            }
        }
    }

    // UnHolyG.pas:265
    public void NewFrameSummonAnimation(Animation animation, int frameCounter)
    {
        int hexLevel = animation.HexLevel;
        int hexY = animation.HexY;
        int hexX = animation.HexX;
        MapField field = Engine.StrategicMap.MapContainer.GetField(hexX, hexY, hexLevel);
        if (this == field.FindOwnedChild(ClassId) && frameCounter == 9)
        {
            Mode &= ~UnholySummonings.Summoning;
        }
    }

    private static readonly string s_unholyGroundDamageText = "Unholy Ground Damage";

    public new class Resource(CustomNode? owner) : ImageLibraryTerrainMapObjectResource(owner)
    {

        // UnHolyG.pas:278
        public new const int ClassId = 131_986;

        // UnHolyG.pas:283
        public override int ResourceUserClassId() => UnholyGround.ClassId;

        // UnHolyG.pas:273
        public override string ResourceEditName() => AbilityRules.TranslateResourceString(Engine, text: s_unholyGroundText);

        private static readonly string s_unholyGroundText = "Unholy Ground";

    }
}
