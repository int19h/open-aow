// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.World.Terrain;

// { Interface declaration run owned by P1. }
// Mode, TurnsLeft, Age, _showPriority, Player, ExplosionFrame
public class Fire(CustomNode? owner) : ImageLibraryTerrainMapObject(owner), IArmyPresenceObserver, IFieldHazard, ITurnCycle, IMasteryWatcher
{

    public new const int ClassId = 132_990;

    private Modes _mode = Modes.Expandable;

    // Structur.PAS:3584. A new fire burns for this many turns.
    private const int InitialTurns = 3;

    public int TurnsLeft { get; set; } = InitialTurns;
    public int Age { get; set; }

    // Structur.PAS:3362. $68000000 packs the structure band above the pixel fields.
    private int _showPriority = PackShowPriority(StructureSpriteLevel, row: 0, column: 0);

    public PlayerId? Player { get; set; } = PlayerId.Independent;

    private int _explosionFrame;

    // Structur.PAS:3368
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        TurnsLeft = CountDomain.RequireLoaded(
            persister,
            field: "TurnsLeft",
            value: persister.UnsignedByte("TurnsLeft", value: TurnsLeft),
            minimum: CountDomain.FireMinimum,
            maximum: CountDomain.FireMaximum,
            objectName: "Fire");
        _mode = persister.Set("Mode", value: _mode);
        Player = persister.OptionalPlayer(name: "Player", value: Player, width: IdWidth.UnsignedByte, fallback: 0);
        Age = persister.Byte("Age", value: Age.TruncateToByte());
    }

    // Structur.PAS:3672
    public virtual void StartTurnAfterChildren(PlayerId? player)
    {
        if (PlayerIdExtensions.ToOriginal(player) == PlayerIdExtensions.ToOriginal(Player))
        {
            NewTurn();
        }
    }

    // Structur.PAS:3680
    public virtual void CompleteTurnStartAfterChildren(PlayerId? player)
    {
        if (PlayerIdExtensions.ToOriginal(player) == PlayerIdExtensions.ToOriginal(Player))
        {
            NewTurnDone();
        }
    }

    // Structur.PAS:3681
    public virtual void NotifyMasterySpellCastAfterChildren(PlayerId? caster, MagicSphere sphere)
    {
        if (sphere == MagicSphere.Water)
        {
            WaterMasteryCast();
        }
    }

    // Structur.PAS:3411
    public override FootprintCell<TerrainType> GetTerrain(int index)
    {
        FootprintCell<TerrainType> result = base.Resource.TerrainList.GetTerrain(index);
        return result.Value is not null ? FootprintCell<TerrainType>.Keep : result;
    }

    // Structur.PAS:3417
    public override int GetShowPriority() => _showPriority;

    // Structur.PAS:3472
    public override void Connect()
    {
        CalculateShowPriority(Owner);
        base.Connect();
    }

    // Structur.PAS:3517
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        if (_explosionFrame != 0)
        {
            int frame = Engine.StrategicMap.Frame - _explosionFrame;
            // SetupExplosion found the sequence before it set the frame.
            if (frame >= 0 && frame < base.Resource.ImageSequenceList![20]!.TotalSequenceFrames)
            {
                (int x, int y) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
                _ = base.Resource.ImageSequenceList.Show(20, x - pixelXSurface, y - pixelYSurface, frame, lockedSurface);
            }
            else
            {
                if (frame is < -1_000 or >= 0)
                {
                    _explosionFrame = 0;
                    base.Show(pixelXSurface, pixelYSurface, lockedSurface);
                }
            }
        }
        else
        {
            base.Show(pixelXSurface, pixelYSurface, lockedSurface);
        }
    }

    // Structur.PAS:3478
    public override bool PlaceOnMap()
    {
        bool result = base.PlaceOnMap();
        if (result)
        {
            Owner.UpdateMapField();
        }

        return result;
    }

    // Structur.PAS:3484
    public override void RemoveFromMap()
    {
        MapField? mapField = OwnerOrNull;
        if (mapField is not null)
        {
            base.RemoveFromMap();
            mapField.UpdateMapField();
        }
    }

    public override void ClearTerrain(MapFieldVisit visit)
    {
        if (Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            base.ClearTerrain(visit);
        }
    }

    public virtual void ArmyArrived(ArmyHexSprite sprite, MapFieldVisit visit)
    {
        if (base.Resource.TerrainList.GetTerrain(visit.HexNumber).Value is not null)
        {
            ArmyPlaced(sprite);
        }
    }

    public virtual bool? Endangers(ArmyHexSprite sprite, MapFieldVisit visit)
    {
        if (base.Resource.TerrainList.GetTerrain(visit.HexNumber).Value is not null)
        {
            if (!sprite.Army.ImmunityTypes(TroopSelection.All(sprite.Army)).Contains(DamageTypes.Fire))
            {
                return true;
            }
        }
        return null;
    }

    // Structur.PAS:3570
    public override int CanMoveOver(in HexSpriteSenderInfo info)
    {
        return base.Resource.TerrainList.GetTerrain(info.HexNumber).Value is not null
            ? !CanDoDamage(((MoveControl)info.Sender).Settings.Units) ? 1 : 0
            : 1;
    }

    // Structur.PAS:3564
    public override void UpdateMapField(in HexSpriteMapFieldInfo info)
    {
        if (base.Resource.TerrainList.GetTerrain(info.HexNumber).Value is not null)
        {
            info.MapField.FieldFlags = info.MapField.FieldFlags | MapField.MoveOverFlag;
        }
    }

    // Structur.PAS:3509
    public override void MakeVisible(VisibilityList visibilityList)
    {
        if (!Status.Contains(MapObjectStatuses.Visible) && _explosionFrame != 0 && Engine.StrategicMap.Frame == _explosionFrame)
        {
            int hexX = HexX;
            _ = AudioPlayback.PlaySample(AbilityRules.ExplosionSfx[(hexX + Engine.StrategicMap.Frame) % 2]);
        }

        base.MakeVisible(visibilityList);
    }

    // Structur.PAS:3497
    public override bool CanPlace(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        bool result = base.CanPlace(mapContainer, hexX, hexY, hexLevel);
        if (result)
        {
            int classId = EngineClass.ClassId;
            return mapContainer.GetField(hexX, hexY, hexLevel).FindOwnedChild(classId) is null;
        }

        return result;
    }

    // Structur.PAS:3435
    public override bool PlaceHex(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        CalculateShowPriority(mapContainer.GetField(hexX, hexY, hexLevel));
        return base.PlaceHex(mapContainer, hexX, hexY, hexLevel);
    }

    // Structur.PAS:3441
    public override TerrainType GetMostFrequentMapFieldTerrainType(MapLevel mapLevel, int hexX, int hexY, TerrainType? defaultValue)
    {
        Span<byte> counts = stackalloc byte[128];
        // Without a default the count starts at water, and water is the answer where no field has a terrain.
        TerrainType result = defaultValue ?? Map.TerrainType.Water;
        TerrainList terrains = base.Resource.TerrainList;
        counts.Clear();
        HexNumberWalkData walk = new(hexX, hexY, radius: 0);
        while (walk.HexNumber < terrains.Count)
        {
            if (base.Resource.TerrainList.GetTerrain(walk.HexNumber).Value is not null && walk.X >= 0 && walk.Y >= 0 && walk.X < mapLevel.Width && walk.Y < mapLevel.Height)
            {
                // A field without a terrain yet does not count (MAPOBJ.PAS:1146 skips the -1).
                if (mapLevel.GetField(walk.X, walk.Y).TryGetTerrain() is TerrainType fieldTerrain)
                {
                    int terrainNumber = fieldTerrain.ToOriginal();
                    counts[terrainNumber] = (byte)(counts[terrainNumber] + 1);
                    if (counts[terrainNumber] > counts[(int)result])
                    {
                        result = fieldTerrain;
                    }
                }
            }

            walk.Advance();
        }

        if (defaultValue is { } preferred)
        {
            if (counts[(int)result] == counts[(int)preferred])
            {
                return preferred;
            }
        }

        return result;
    }

    // Structur.PAS:3422
    public void CalculateShowPriority(MapField mapField)
    {
        (int x, int y) = HexGeometry.HexToPixel(mapField.HexX, mapField.HexY);
        HexSprite? hexSprite = mapField.FindMaxLevelNoneTransparentHexSprite();
        _showPriority = PackShowPriority(StructureSpriteLevel, row: y + 36, column: x) + 16;
        if (hexSprite != this && hexSprite is not null)
        {
            if (hexSprite.GetShowPriority() >= _showPriority)
            {
                _showPriority = hexSprite.GetShowPriority() + 1;
            }
        }
    }

    // Structur.PAS:3503
    public void SetupExplosion(int delay)
    {
        // The fire resources of the game set all have image sequences.
        if (base.Resource.ImageSequenceList!.ItemOrNull(20) is not null)
        {
            _explosionFrame = delay + Engine.StrategicMap.Frame;
        }
    }

    // Structur.PAS:3539
    public void TriggerDamage() => Owner.Visit<IFireTarget>((target, visit) => target.Burn(this, visit: visit));

    // Structur.PAS:3549
    public bool CanDoDamage(UnitUserList units)
        => units.FindLastIndex(Harms) >= 0;

    internal static bool Harms(Troop troop) => !troop.ImmunityTypes.Contains(DamageTypes.Fire);

    public FieldHazards HazardsOn(MapFieldVisit visit) => base.Resource.TerrainList.GetTerrain(visit.HexNumber).Value is not null ? FieldHazards.Fire : FieldHazards.None;

    // Structur.PAS:3584
    public void ArmyPlaced(ArmyHexSprite armyHexSprite)
    {
        if (!Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            armyHexSprite.Army.TriggerFireDamage();
        }
    }

    // Structur.PAS:3622
    public void NewTurn()
    {
        if (Age < 99)
        {
            Age = (Age + 1).TruncateToByte();
        }
    }

    // Structur.PAS:3561
    public void NewTurnDone()
    {
        if (Age > 0)
        {
            MapLevel mapLevel = Owner.Owner;
            int hexY = HexY;
            int hexX = HexX;
            HexNumberWalkData walk = new(hexX, hexY, radius: 1);
            while (walk.Radius == 1)
            {
                // The original asks for Y > 0, so its fire never spreads into row 0 (deviations.md section 124).
                int firstRow = GateSwitches.EmulateOriginalBugs ? 1 : 0;
                if (walk.X >= 0 && walk.X < mapLevel.Width && walk.Y >= firstRow && walk.Y < mapLevel.Height)
                {
                    int chance = MapField.IgnitionChance(mapLevel.GetField(walk.X, walk.Y));
                    if (chance > Engine.StrategicMap.Random(1_000))
                    {
                        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
                        int hexLevel = HexLevel;
                        Fire? fire = Engine.GamePack.FireControl.PlaceFire(walk.X, walk.Y, mapLevel: hexLevel, fireType: FireType.Large);
                        if (fire is not null)
                        {
                            fire.Player = Player;
                            fire.TurnsLeft = InitialTurns;
                        }
                    }
                }

                walk.Advance();
            }
        }

        if (TurnsLeft != 0)
        {
            TurnsLeft = CountDomain.StepDownByte(TurnsLeft);
            if (TurnsLeft != 0)
            {
                TriggerDamage();
            }
            else
            {
                Dispose();
            }
        }
        else
        {
            TriggerDamage();
        }
    }

    // Structur.PAS:3667
    public void WaterMasteryCast()
    {
        if (TurnsLeft != 0)
        {
            Dispose();
        }
    }

    [Flags]
    public enum Modes : byte
    {
        None = 0,
        Expandable = 1 << 0,
    }

    // FireType
    public new class Resource(CustomNode? owner) : ImageLibraryTerrainMapObjectResource(owner)
    {
        public new const int ClassId = 132_991;

        public FireType FireType { get; private set; }

        // Structur.PAS:3685
        // FireType
        public override void Dispose()
        {
            if (EngineOrNull is not null && !Engine.GamePack.Status.Contains(HexSpriteSetStatuses.Destroying))
            {
                Engine.GamePack.FireControl.UnregisterFireResource(this);
            }

            base.Dispose();
        }

        // Structur.PAS:3707
        public override void PersistFields(IPersister persister)
        {
            base.PersistFields(persister);
            FireType = persister.Enum("FireType", value: FireType);
        }

        // Structur.PAS:3713
        public override void AttachToEngineAfterChildren(GameEngine engine)
        {
            base.AttachToEngineAfterChildren(engine);
            Engine.GamePack.FireControl.RegisterFireResource(this);
        }

        // Structur.PAS:3702
        public override int ResourceUserClassId() => Fire.ClassId;

        // Structur.PAS:3692
        public override string ResourceEditName() => AbilityRules.TranslateResourceString(Engine, text: GameTables.FireText);

    }
}
