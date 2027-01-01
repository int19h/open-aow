// Translated from SmokeCloud.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Draw;

using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.World;

// Player, TurnsRemaining, Drifting, Direction, Updated, VisibleForSeatedPlayer,
// Enchantment
public class SmokeCloud : MultiHexMapObject, IFieldViewer, ITurnCycle, ISeatedPlayerView
{
    public SmokeCloud(CustomNode? owner) : base(owner)
    {
        Enchantment = new SmokeCloudEnchantment(null)
        {
            Holder = CreationHolder(),
            Cloud = this
        };
        _visibleForSeatedPlayer = false;
        Drifting = false;
    }

    // SmokeCloud.pas:187
    public new const int ClassId = 135_746;

    public PlayerId? Player { get; set; } = PlayerId.Independent;
    // Null stays for ever, and the save holds 0 for it. A number counts down, and the cloud ends at the turn after 1.
    public int? TurnsRemaining { get; set; }
    public bool Drifting { get; set; }

    // The cloud of a spell ends with its enchantment. Its count starts below 1, goes further down and never ends the
    // cloud. The save holds the count, so it is a number and not null.
    public const int SpellTurnsRemaining = -1;

    private int _direction;
    private bool _updated;
    private bool _visibleForSeatedPlayer;

    public SmokeCloudEnchantment Enchantment { get; }

    // SmokeCloud.pas:181
    public override void Dispose()
    {
        base.Dispose();
        Enchantment.Dispose();
    }

    // SmokeCloud.pas:206
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Player = persister.OptionalPlayer(name: "Player", value: Player, width: IdWidth.UnsignedByte, fallback: 0);
        TurnsRemaining = persister.Int32("TurnsRemaining", value: TurnsRemaining ?? 0) is not 0 and int turns ? turns : null;
        Drifting = persister.Boolean("Drifting", value: Drifting);
        _direction = persister.Byte("Direction", value: _direction.TruncateToByte());
        persister.Object("Enchantment", persistable: Enchantment);
    }

    // SmokeCloud.pas:373
    public virtual void StartTurnAfterChildren(PlayerId? player)
    {
        if (PlayerIdExtensions.ToOriginal(player) == PlayerIdExtensions.ToOriginal(Player) && !_updated)
        {
            UpdateCloud();
        }
    }

    // SmokeCloud.pas:373
    public virtual void CompleteTurnStartAfterChildren(PlayerId? player)
    {
        if (PlayerIdExtensions.ToOriginal(player) == PlayerIdExtensions.ToOriginal(Player))
        {
            _updated = false;
        }
    }

    // SmokeCloud.pas:382
    public virtual void UpdateVisibleForSeatedPlayerAfterChildren() => UpdateVisibleForSeatedPlayer();

    // SmokeCloud.pas:190
    public override int GetShowPriority() => base.GetShowPriority() + PackShowPriority(CloudLevelRaise, row: 0, column: 0);

    // SmokeCloud.pas:300
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        if (_visibleForSeatedPlayer || Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            base.Show(pixelXSurface, pixelYSurface, lockedSurface);
        }
    }

    // SmokeCloud.pas:266
    public override bool PlaceOnMap()
    {
        bool result = base.PlaceOnMap();
        if (result)
        {
            UpdateMapFields(Owner.Owner, StoredHexX, StoredHexY);
        }

        return result;
    }

    // SmokeCloud.pas:272
    public override void RemoveFromMap()
    {
        MapLevel level = Owner.Owner;
        base.RemoveFromMap();
        UpdateMapFields(level, StoredHexX, StoredHexY);
    }

    public virtual bool IsConcealing(MapFieldVisit visit)
            => base.Resource.TerrainList.Terrain[visit.HexNumber].IsCovered
                && Status.Contains(MapObjectStatuses.Activated);

    public virtual void PlayerChanged(int radius, MapFieldVisit visit)
    {
        if (base.Resource.TerrainList.Terrain[visit.HexNumber].IsCovered)
        {
            UpdateVisibleForSeatedPlayer();
        }
    }

    public override void ClearTerrain(MapFieldVisit visit)
    {
        if (Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            base.ClearTerrain(visit);
        }
    }

    // SmokeCloud.pas:281
    public override void Activate()
    {
        base.Activate();
        if (_direction == 0)
        {
            _direction = (Engine.StrategicMap.Random(HexGeometry.NeighborCount) + 1).TruncateToByte();
        }

        SmokeCloudEnchantment smokeCloudEnchantment = Enchantment;
        if (PlayerIdExtensions.ToOriginal(smokeCloudEnchantment.PlayerIndex) > 0 && !smokeCloudEnchantment.EnchantmentStatus.Contains(GlobalEnchantmentStatuses.Activated))
        {
            _ = smokeCloudEnchantment.Activate(smokeCloudEnchantment.PlayerIndex);
        }
        UpdateConcealment(hexY: HexY, hexX: HexX, hexLevel: HexLevel);
        UpdateVisibleForSeatedPlayer();
    }

    // SmokeCloud.pas:292
    public override void Deactivate()
    {
        base.Deactivate();
        if (PlayerIdExtensions.ToOriginal(Enchantment.PlayerIndex) > 0)
        {
            _ = Enchantment.Deactivate(PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(Enchantment.PlayerIndex)));
        }
        UpdateConcealment(hexLevel: HexLevel, hexY: HexY, hexX: HexX);
    }

    // SmokeCloud.pas:238
    public override void UpdateMapField(in HexSpriteMapFieldInfo info)
    {
        // SmokeCloud.pas:206. Ring 3 runs from RadiusToHexNumber(3) up to the next ring.
        if (info.HexNumber >= HexGeometry.RadiusToHexNumber(3) && info.HexNumber < HexGeometry.RadiusToHexNumber(4))
        {
            info.MapField.FieldFlags = info.MapField.FieldFlags | MapField.PlayerChangeListenerFlag;
        }
    }

    // SmokeCloud.pas:193
    public override bool CanSelect(int pixelX, int pixelY)
    {
        // A sprite is picked on the map that the engine runs.
        if (base.Resource.Engine.HexSpriteMap!.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            (int hexX, int hexY) = HexGeometry.PixelToHex(pixelX, vertical: pixelY);
            int hexNumber = HexGeometry.DeltaHexToHexNumber(Owner.HexX, Owner.HexY, hexX, hexY);
            return hexNumber < base.Resource.TerrainList.Count && base.Resource.TerrainList.Terrain[hexNumber].IsCovered;
        }
        else
        {
            return false;
        }
    }

    // SmokeCloud.pas:216
    public void UpdateConcealment(int hexX, int hexY, int hexLevel)
    {
        MapLevel level = Engine.StrategicMap.MapContainer.MapLevels[hexLevel];
        HexNumberWalkData walk = new(hexX, hexY, radius: 0);
        while (base.Resource.TerrainList.Count > walk.HexNumber)
        {
            if (base.Resource.TerrainList.Terrain[walk.HexNumber].IsCovered && walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && level.Height > walk.Y)
            {
                MapField mapField = level.GetField(walk.X, walk.Y);
                ArmyHexSprite? armyHexSprite = mapField.FindArmyHexSprite();
                armyHexSprite?.Army.Update();
            }

            walk.Advance();
        }
    }

    // SmokeCloud.pas:253
    public void UpdateVisibleForSeatedPlayer()
    {
        int hexLevel = HexLevel;
        int hexY = HexY;
        int hexX = HexX;
        StrategicMap strategicMap = Engine.StrategicMap;
        bool isVisible = strategicMap.Visible(hexX, hexY, mapLevel: hexLevel, radius: 3) || Enchantment.PlayerIndex == strategicMap.SeatedPlayer;
        if (_visibleForSeatedPlayer ^ isVisible)
        {
            _visibleForSeatedPlayer = isVisible;
            strategicMap.GlobalMagicControl.TriggerChangedEvent();
        }
    }

    // SmokeCloud.pas:306
    public bool ValidMoveDirection(int direction)
    {
        MapLevel level = Owner.Owner;
        int cloudHexY = HexY;
        (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(HexX, cloudHexY, hexNumber: direction);
        (hexX, hexY) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: direction);
        return hexX >= 10 && hexY >= 10 && level.Width >= hexX + 10 && level.Height >= hexY + 10;
    }

    // SmokeCloud.pas:317
    public void UpdateCloud()
    {
        if (TurnsRemaining != 1)
        {
            _updated = true;
            // A cloud without a count has nothing to step.
            TurnsRemaining -= 1;
            if (Drifting)
            {
                int direction = 0;
                List<byte> directions = [];
                bool isValid = false;
                directions.Add(_direction.TruncateToByte());
                directions.Add(_direction != 1 ? (_direction - 1).TruncateToByte() : (byte)HexGeometry.NeighborCount);

                directions.Add(_direction != HexGeometry.NeighborCount ? (_direction + 1).TruncateToByte() : (byte)1);

                while (directions.Count != 0 && !isValid)
                {
                    direction = directions[Engine.StrategicMap.Random(directions.Count)];
                    isValid = ValidMoveDirection(direction);
                    if (!isValid)
                    {
                        _ = directions.Remove(direction.TruncateToByte());
                    }
                }
                if (!isValid)
                {
                    int tries = 20;
                    while (!isValid && tries != 0)
                    {
                        direction = Engine.StrategicMap.Random(HexGeometry.NeighborCount) + 1;
                        isValid = ValidMoveDirection(direction);
                        tries -= 1;
                    }
                }

                if (isValid)
                {
                    _direction = direction.TruncateToByte();
                    int hexLevel = HexLevel;
                    int cloudHexY = HexY;
                    (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(HexX, cloudHexY, hexNumber: direction);
                    (hexX, hexY) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: direction);
                    Disconnect();
                    UpdateConcealment(StoredHexX, StoredHexY, hexLevel.TruncateToSByte());
                    StoredHexX = hexX.TruncateToSByte();
                    StoredHexY = hexY.TruncateToSByte();
                    Owner = Engine.StrategicMap.MapContainer.GetField(hexX, hexY, hexLevel);
                    Connect();
                    UpdateConcealment(StoredHexX, StoredHexY, hexLevel.TruncateToSByte());
                }
            }
        }
        else
        {
            Dispose();
        }
    }

    public new class Resource(CustomNode? owner) : MultiHexMapObjectResource(owner)
    {

        // SmokeCloud.pas:385
        public new const int ClassId = 135_747;

        // SmokeCloud.pas:391
        public override int ResourceUserClassId() => SmokeCloud.ClassId;

        // SmokeCloud.pas:388
        public override string ResourceEditName() => AbilityRules.TranslateResourceString(Engine, text: GameText.SmokeCloudText);

    }
}
