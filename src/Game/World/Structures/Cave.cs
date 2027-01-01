// Translated from Cave.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.World.Structures;

// { ot=1 }
// Entrance
public partial class Cave(CustomNode? owner) : Structure(owner), IFieldLink
{
    // The up entrance draws the down entrance's terrain image plus this block.
    private const int UpEntranceImageOffset = 30;

    // Cave.pas:160
    public new const int ClassId = 131_966;

    public CaveEntrance Entrance { get; private set; } = CaveEntrance.Down;

    // Cave.pas:134
    public override void Dispose()
    {
        CaveEntrance oldEntrance = Entrance;
        Entrance = CaveEntrance.Idle;
        if (Status.Contains(MapObjectStatuses.PlacedOnMap) && Owner is not null)
        {
            if (!EditMode)
            {
                Cave? partner;
                if (oldEntrance == CaveEntrance.Up)
                {
                    partner = DestinationLevel(oldEntrance)?.GetField(StoredHexX, StoredHexY).FindOwnedChild<Cave>(ClassId);
                    if (partner is not null && partner.Entrance == CaveEntrance.Down)
                    {
                        partner.Dispose();
                    }
                }
                else
                {
                    partner = DestinationLevel(oldEntrance)?.GetField(StoredHexX, StoredHexY).FindOwnedChild<Cave>(ClassId);
                    if (partner is not null && partner.Entrance == CaveEntrance.Up)
                    {
                        partner.Dispose();
                    }
                }
            }
        }

        base.Dispose();
    }

    // Cave.pas:244
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Entrance = persister.Enum("Entrance", value: Entrance);
    }

    // Cave.pas:273
    public override FootprintCell<OverlayType> GetOverlay(int index)
    {
        // The overlay answer follows the terrain list's coverage: keep wherever the terrain list covers
        // the hexagon, outside elsewhere.
        FootprintCell<TerrainType> terrain = base.Resource.TerrainList.Terrain[index];
        return terrain.IsCovered ? FootprintCell<OverlayType>.Keep : FootprintCell<OverlayType>.Outside;
    }

    IReadOnlyList<FieldLink> IFieldLink.Links => DestinationLevel(Entrance)?.GetField(StoredHexX, StoredHexY) is { } exit && exit.TryGetTerrain() is not null
        ? [new FieldLink(new MapCoordinate(HexX, Y: HexY, MapLevel: HexLevel), Target: exit.MapCoordinate, IsFree: false)]
        : [];

    // Cave.pas:257
    public override void MoveExclusive(in HexSpriteSenderInfo info)
    {
        if (info.HexNumber == 0)
        {
            // The original reads the destination of an entrance that has none (deviations.md section 120).
            if (DestinationLevel(Entrance) is not { } destination)
            {
                return;
            }

            MapField field = destination.GetField(StoredHexX, StoredHexY);
            // Issue 548 (docs/specs/deviations.md section 45): a destination with no terrain is not a candidate.
            // ExecuteExternalMove treats a cost of -1 as the source points, so the call is skipped instead.
            if (field.TryGetTerrain() is not null)
            {
                ((MoveControl)info.Sender).ExecuteExternalMove(info.MapField, target: field, movePoints: ((MoveControl)info.Sender).MovePointTable.AtOffset(1 + (MovePointTable.OverlayCount * field.TerrainNumber) + field.OverlayType.ToOriginal()));
            }
        }
    }

    // The level an entrance leads to, or null for an idle entrance and for one that leads off the map
    // (deviations.md section 120).
    private MapLevel? DestinationLevel(CaveEntrance entrance)
    {
        MapContainer container = Engine.StrategicMap.MapContainer;
        int? level = entrance switch
        {
            CaveEntrance.Up => HexLevel - 1,
            CaveEntrance.Down => HexLevel + 1,
            CaveEntrance.Idle or _ => null,
        };
        return level is { } index && index >= 0 && index < container.LevelCount ? container[index] : null;
    }

    // Cave.pas:279
    public override void Activate()
    {
        base.Activate();
        Owner.UpdateMapField();
    }

    // Cave.pas:285
    public override void Deactivate()
    {
        base.Deactivate();
        Status &= ~MapObjectStatuses.Activated;
        Owner.UpdateMapField();
    }

    // Cave.pas:250
    public override void UpdateMapField(in HexSpriteMapFieldInfo info)
    {
        if (info.HexNumber == 0)
        {
            info.MapField.FieldFlags = info.MapField.FieldFlags | MapField.MoveExclusiveFlag;
        }
    }

    // Cave.pas:204
    public override bool CanPlace(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
        // The original has no lower bound, so it permits an upward cave on level 0 (deviations.md section 121).
        => base.CanPlace(mapContainer, hexX, hexY, hexLevel) && (Entrance == CaveEntrance.Up
            ? hexLevel > 0 || GateSwitches.EmulateOriginalBugs
            : hexLevel + 1 < mapContainer.LevelCount);

    // Cave.pas:211
    public override bool PlaceHex(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        bool result = base.PlaceHex(mapContainer, hexX, hexY, hexLevel);
        if (result)
        {
            if (!EditMode)
            {
                if (Entrance == CaveEntrance.Down)
                {
                    Cave? up = mapContainer.GetField(hexX, hexY, hexLevel + 1).FindOwnedChild<Cave>(ClassId);
                    if (up is null)
                    {
                        up = base.Resource.CreateResourceUser<Cave>();
                        up.Entrance = CaveEntrance.Up;
                        result = up.PlaceHex(mapContainer, hexX, hexY, (hexLevel + 1).TruncateToSByte());
                    }
                    else
                    {
                        result = up.Entrance == CaveEntrance.Up;
                    }

                    // { Original destroys an existing partner when its entrance direction is wrong. }
                    if (!result)
                    {
                        up.Dispose();
                    }
                    else
                    {
                        OverrideTerrain();
                    }
                }
                else
                {
                    Cave? down = mapContainer.GetField(hexX, hexY, hexLevel - 1).FindOwnedChild<Cave>(ClassId);
                    if (down is null)
                    {
                        down = base.Resource.CreateResourceUser<Cave>();
                        down.Entrance = CaveEntrance.Down;
                        result = down.PlaceHex(mapContainer, hexX, hexY, (hexLevel - 1).TruncateToSByte());
                    }
                    else
                    {
                        result = down.Entrance == CaveEntrance.Down;
                    }

                    if (!result)
                    {
                        down.Dispose();
                    }
                    else
                    {
                        OverrideTerrain();
                    }
                }
            }
        }

        return result;
    }

    // Cave.pas:199
    public override int GetTerrainTypeImage(TerrainType? terrainType) => Entrance == CaveEntrance.Down ? terrainType.ToOriginal() : terrainType.ToOriginal() + UpEntranceImageOffset;

    // Cave.pas:163
    public override LibraryImage? GetTopBorderImage()
    {
        return Entrance == CaveEntrance.Up
            ? base.Resource.ImageSequenceList is not null && base.Resource.ImageSequenceList.ItemOrNull(33) is not null
                ? base.Resource.ImageSequenceList.ImageSequences[33].GetPreviewImage()
                : null
            : base.GetTopBorderImage();
    }

    // Cave.pas:175
    public override LibraryImage? GetMiddleBorderImage()
    {
        return Entrance == CaveEntrance.Up
            ? base.Resource.ImageSequenceList is not null && base.Resource.ImageSequenceList.ItemOrNull(34) is not null
                ? base.Resource.ImageSequenceList.ImageSequences[34].GetPreviewImage()
                : null
            : base.GetMiddleBorderImage();
    }

    // Cave.pas:187
    public override LibraryImage? GetBottomBorderImage()
    {
        return Entrance == CaveEntrance.Up
            ? base.Resource.ImageSequenceList is not null && base.Resource.ImageSequenceList.ItemOrNull(35) is not null
                ? base.Resource.ImageSequenceList.ImageSequences[35].GetPreviewImage()
                : null
            : base.GetBottomBorderImage();
    }

    // Cave.pas:412
    public override void ArmyPlaced(ArmyHexSprite placedArmySprite)
    {
        base.ArmyPlaced(placedArmySprite);
        ArmyHexSprite? armyHexSprite = placedArmySprite;
        if (armyHexSprite is not null && DestinationLevel(Entrance) is { } destination)
        {
            int visibilityRange = armyHexSprite.Army.VisibilityRange();
            int hexY = armyHexSprite.HexY;
            int hexX = armyHexSprite.HexX;
            _ = destination.ExploreArea(hexX, hexY, armyHexSprite.Army.Player, radius: visibilityRange);
        }
    }

    // Cave.pas:292
    public int EnterMovePoints(Army army, TroopSelection units)
    {
        MapField? field = DestinationLevel(Entrance)?.GetField(HexX, HexY);
        // Cave.pas returns the Integer from MoveOnMovePoints. A blank destination is impassable.
        // The original indexes that terrain and reads off the table.
        return field is null || field.TryGetTerrain() is null
            ? -1
            : army.MoveOnMovePoints(units, terrainType: field.TerrainNumber, overlayType: field.OverlayType.ToOriginal());
    }

    // Cave.pas:300
    public TroopSelection CanEnterSelection(UnitCollection units)
    {
        MapField? field = DestinationLevel(Entrance)?.GetField(HexX, HexY);
        if (field is null || field.TryGetTerrain() is null)
        {
            return default;
        }

        List<Troop> selected = [];
        for (int unitIndex = 0, last = units.Count - 1; unitIndex <= last; unitIndex++)
        {
            Troop? troop = units[unitIndex];
            if (troop.MovePointCost(terrainType: field.TerrainNumber, overlayType: field.OverlayType.ToOriginal()) <= troop.MovePoints)
            {
                selected.Add(troop);
            }
        }

        return TroopSelection.Of(units, selected: selected);
    }

    // Cave.pas:317
    public bool CanEnter(PlayerId? player)
    {
        ArmyHexSprite? armyHexSprite = Owner.FindArmyHexSprite();
        return armyHexSprite is not null && player == armyHexSprite.Army.Player && !CanEnterSelection(armyHexSprite.Army.Units).IsEmpty;
    }

    // Cave.pas:325
    public bool Enter()
    {
        ArmyHexSprite? armyHexSprite = Owner.FindArmyHexSprite();
        bool result;
        if (armyHexSprite is not null && CanEnter(armyHexSprite.Army.Player))
        {
            TroopSelection selection = CanEnterSelection(armyHexSprite.Army.Units);
            int destinationMapLevel = 0;
            MovePath path = [];
            switch (Entrance)
            {
                case CaveEntrance.Down:
                    destinationMapLevel = (HexLevel + 1).TruncateToSByte();
                    break;
                case CaveEntrance.Up:
                    destinationMapLevel = (HexLevel - 1).TruncateToSByte();
                    break;
                case CaveEntrance.Idle:
                default:
                    break;
            }
            _ = path.AddMapCoordinate(y: HexY, x: HexX, mapLevel: destinationMapLevel);
            int enterMovePoints = EnterMovePoints(armyHexSprite.Army, units: selection);
            path.List[0] = path.List[0] with { MoveCost = (sbyte)enterMovePoints };
            _ = path.AddMapCoordinate(mapLevel: HexLevel, y: HexY, x: HexX);
            int hexY3 = HexY;
            int hexX = HexX;
            MapField field = Engine.StrategicMap.MapContainer.GetField(hexX, hexY3, destinationMapLevel);
            bool condition = field.GetMoveAction(armyHexSprite.Army.Player) != MoveAction.Attack || PlayerIdExtensions.ToOriginal(field.GetPlayer()) <= 0;
            if (!condition)
            {
                sbyte player = (sbyte)PlayerIdExtensions.ToOriginal(field.GetPlayer());
                DiplomaticRelation diplomaticRelation = Engine.StrategicMap.Players.GetDiplomaticRelation(armyHexSprite.Army.Player, otherPlayer: PlayerId.FromOriginal(player));
                condition = diplomaticRelation.AllowsAttack;
            }

            if (condition)
            {
                if (PlayerIdExtensions.ToOriginal(field.GetPlayer()) > -1 && field.GetPlayer() != armyHexSprite.Army.Player)
                {
                    if (!Engine.StrategicMap.Players[armyHexSprite.Army.Player].IsBusy)
                    {
                        // { Original passes action before mode. }
                        TokenEvent? eventValue = ArmyHexSprite.CreateArmyMoveTokenEvent(armyHexSprite, units: selection, path, action: MoveAction.Attack, mode: ArmyMoveModes.None);
                        if (eventValue is not null)
                        {
                            Engine.StrategicMap.TokenManager.GetTokenControl(armyHexSprite.Army.Player).AddEvent(eventValue);
                            result = true;
                        }
                        else
                        {
                            result = false;
                        }
                    }
                    else
                    {
                        result = false;
                    }
                }
                else
                {
                    result = ArmyHexSprite.MoveArmy(armyHexSprite, units: selection, path, mode: ArmyMoveModes.None, force: false);
                }

                if (result && (byte)PlayerIdExtensions.ToOriginal(Engine.StrategicMap.SeatedPlayer) == (byte)PlayerIdExtensions.ToOriginal(armyHexSprite.Army.Player))
                {
                    Engine.StrategicMap.ViewLevel(destinationMapLevel);
                    Engine.StrategicMap.SelectedArmy.Select(armyHexSprite);
                }
            }
            else
            {
                // { Original only warns the seated player. }
                if (armyHexSprite.Army.Player == Engine.StrategicMap.SeatedPlayer)
                {
                    sbyte player = (sbyte)PlayerIdExtensions.ToOriginal(field.GetPlayer());
                    Player? playerPlayerRace = Engine.StrategicMap.Players[player];
                    string raceNamesPlural = AbilityRules.TranslateResourceString(Engine, text: GameTables.RaceNamesPluralTexts[playerPlayerRace.RequiredRace]);
                    string messageText = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.NoWarDeclaredFormat), arguments: [raceNamesPlural]);
                    Engine.StrategicMap.ShowMessage(messageText);
                }

                result = false;
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // Cave.pas:388
    public bool Enter(PlayerId? player)
    {
        if (CanEnter(player))
        {
            // CanEnter has found the army.
            ArmyHexSprite armyHexSprite = Owner.FindArmyHexSprite()!;
            if (!CanEnterSelection(armyHexSprite.Army.Units).IsAllOf(armyHexSprite.Army))
            {
                EnterCaveEventLog log = new(null, holder: CreationHolder()) { Cave = this };
                string splitOnEnterCaveWarning = AbilityRules.TranslateResourceString(Engine, text: s_splitOnEnterCaveWarningText);
                log.Message.Text = splitOnEnterCaveWarning;
                log.Buttons = MessageEventLogButtons.YesNo;
                _ = log.Execute(true, trigger: ExecuteTrigger.User, done: null);
                return true;
            }
            else
            {
                return Enter();
            }
        }
        else
        {
            return false;
        }
    }

    private static readonly string s_splitOnEnterCaveWarningText = "Entering the cave will split your party. Do you wish to continue?";

    public new class Resource : StructureResource
    {
        public Resource(CustomNode? owner) : base(owner)
        {
            TerrainBound = false;
            ConnectRoads = true;
        }

        // Cave.pas:436
        public new const int ClassId = 131_967;

        // Cave.pas:439
        public override int ResourceUserClassId() => Cave.ClassId;

        // Cave.pas:433
        public override string ResourceEditName() => AbilityRules.TranslateResourceString(Engine, text: s_caveText);

        private static readonly string s_caveText = "Cave";

    }
}

public enum CaveEntrance : byte
{
    Up = 0, Down = 1, Idle = 2
}
