// Translated from Crops.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;

using Aow.Game.Session;

using Aow.Game.World.Map;

using Aow.Game.World.Terrain;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.World.Structures;

// Income, ChangingCrops, IncomeSource
public class PlayerCropStructure : PlayerStructure
{

    public PlayerCropStructure(CustomNode? owner) : base(owner)
    {
        _changingCrops = false;
        _incomeSource = new PlayerStructureIncomeSource(null) { Holder = CreationHolder() };
        _incomeSource.Setup(this);
    }

    // Crops.pas:284
    public new const int ClassId = 131_918;

    public override PlayerCropStructureResource Resource => GetResource<PlayerCropStructureResource>();

    // Crops.pas:294. The original subtracts this negative number and so raises the relation (deviations.md section 335).
    private const int TrampleRelationChange = -5;

    public int Income { get; private set; }

    private bool _changingCrops;
    private readonly PlayerStructureIncomeSource _incomeSource;

    // Crops.pas:278
    public override void Dispose()
    {
        base.Dispose();
        _incomeSource.Dispose();
    }

    // Crops.pas:528
    public override void NeighbourTerrainChanged(int hexNumber, in HexSpriteTerrainInfo info)
    {
        if (((HexSpriteMapStatuses.Editting | HexSpriteMapStatuses.Activated) & ~Engine.StrategicMap.Status) == HexSpriteMapStatuses.None && !_changingCrops)
        {
            UpdateCrops();
        }
    }

    // Crops.pas:534
    public override void Remove()
    {
        if (!EditMode)
        {
            SetCropCount(0);
        }

        base.Remove();
    }

    // Crops.pas:357
    public override void Activate()
    {
        base.Activate();
        if (Player is { } player)
        {
            Engine.StrategicMap.Players[player].RegisterIncomeSource(_incomeSource);
        }

        if (!EditMode)
        {
            LinkToCrops();
            UpdateCrops();
        }
    }

    // Crops.pas:372
    public override void Deactivate()
    {
        if (Player is { } player)
        {
            Engine.StrategicMap.Players[player].UnregisterIncomeSource(_incomeSource);
        }

        base.Deactivate();
    }

    // Crops.pas:560
    public override bool CanPlace(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        bool result = base.CanPlace(mapContainer, hexX, hexY, hexLevel);
        if (result && !EditMode)
        {
            MapLevel mapLevel = mapContainer[hexLevel];
            int cropIndex = Resource.CropLocations.Count;
            while (result && cropIndex != 0)
            {
                cropIndex -= 1;
                (int cropHexX, int cropHexY) = HexGeometry.CenterHexNumberToHex(hexX, hexY, hexNumber: Resource.CropLocations[cropIndex]);
                int neighbourHexX = cropHexX;
                int neighbourHexY = cropHexY;
                int hexNumber = 0;
                while (result && hexNumber != HexGeometry.RadiusToHexNumber(2))
                {
                    if (neighbourHexX >= 0 && neighbourHexX < mapLevel.Width && neighbourHexY >= 0 && neighbourHexY < mapLevel.Height)
                    {
                        result = mapLevel.GetField(neighbourHexX, neighbourHexY).FindNoneTransparentHexSprite(typeof(PlayerCropStructure)) is null;
                    }

                    hexNumber += 1;
                    (neighbourHexX, neighbourHexY) = HexGeometry.CenterHexNumberToHex(cropHexX, cropHexY, hexNumber);
                }
            }
        }

        return result;
    }

    // Crops.pas:586
    public override bool PlaceHex(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        bool result = base.PlaceHex(mapContainer, hexX, hexY, hexLevel);
        if (result)
        {
            if (!EditMode)
            {
                UpdateCrops();
            }
        }

        return result;
    }

    // Crops.pas:325
    public override void NewTurn(PlayerId player)
    {
        base.NewTurn(player);
        if (Player == player)
        {
            if (CropsEnabled())
            {
                RegrowCrops();
            }
        }
    }

    // Crops.pas:342
    public override void SetPlayer(PlayerId? player)
    {
        if (player != Player)
        {
            if (Player is not null)
            {
                Engine.StrategicMap.Players[Player].UnregisterIncomeSource(_incomeSource);
            }

            base.SetPlayer(player);
            UpdateCrops();
            if (Player is not null)
            {
                Engine.StrategicMap.Players[Player].RegisterIncomeSource(_incomeSource);
            }
        }
    }

    // Crops.pas:440
    public virtual bool CanPlaceCrop(MapField field)
    {
        bool result;
        if (!IsRazed)
        {
            ArmyHexSprite? armyHexSprite = field.FindArmyHexSprite();
            result = armyHexSprite is null || Engine.StrategicMap.Players.GetDiplomaticRelation(armyHexSprite.Army.Player, otherPlayer: Player) != DiplomaticRelation.War;
            if (result)
            {
                HexSprite? hexSprite = field.FindMaxLevelNoneTransparentHexSprite();
                result = hexSprite is null || hexSprite.Level < StructureSpriteLevel;
            }

            if (result)
            {
                // A field without a terrain yet takes no crop: the original reads -1 there while a map is torn
                // down (Crops.pas:440).
                return field.TryGetTerrain() is TerrainType terrain && (terrain is (>= Map.TerrainType.Grass and <= Map.TerrainType.Steppe) or Map.TerrainType.Dirt || (terrain == Map.TerrainType.Wasteland && GetRace() == RaceNumber.Undead));
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // Crops.pas:320
    public virtual bool CropsEnabled() => !IsRazed && !Building;

    // Crops.pas:314
    public virtual void RegrowCrops()
    {
        if (GetCropCount() < Resource.CropLocations.Count)
        {
            SetCropCount(GetCropCount() + 1);
        }
    }

    /// <summary>The gold of one crop field each day.</summary>
    public const int CropIncome = 2;

    public override int PayWithoutWork(int cropCount) => cropCount * CropIncome;

    // Crops.pas:326
    public virtual void UpdateIncome()
    {
        if (!IsRazed && !Building)
        {
            SetIncome(CountDomain.FitByte(checked(GetCropCount() * CropIncome)));
        }
        else
        {
            SetIncome(0);
        }
    }

    // Crops.pas:401
    public virtual void UpdateCrops()
    {
        if (!EditMode && Status.Contains(MapObjectStatuses.Activated))
        {
            if (Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
            {
                if (CropsEnabled())
                {
                    SetCropCount(Resource.CropLocations.Count);
                }
            }

            UpdateCropSettings();
            UpdateIncome();
        }
    }

    // Crops.pas:413
    public virtual int? GetRace() => PlayerIdExtensions.ToOriginal(Player) > 0 ? Engine.StrategicMap.Players[Player].PlayerRace : null;

    // Crops.pas:339
    public virtual void CropsChanged() => UpdateIncome();

    // Crops.pas:290
    public virtual void CropTrampled(PlayerId? player)
    {
        if (player != Player && PlayerIdExtensions.ToOriginal(Player) > 0 && PlayerIdExtensions.ToOriginal(player) > 0)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            int? raceIndex = strategicMap.Players[Player].PlayerRace;
            int playerRelationValue = strategicMap.Races.GetRace(raceIndex).GetPlayerRelationValue(player);
            int relationChange = GateSwitches.EmulateOriginalBugs ? -TrampleRelationChange : TrampleRelationChange;
            strategicMap.Races.GetRace(raceIndex).SetPlayerRelationValue(player, relationValue: playerRelationValue + relationChange);
        }
    }

    // Crops.pas:302
    public void SetIncome(int income)
    {
        if (income != Income && Status.Contains(MapObjectStatuses.Activated))
        {
            Income = income;
            if (Player is { } player)
            {
                Engine.StrategicMap.Players[player].UpdateIncome();
            }
        }
    }

    // Crops.pas:382
    public void UpdateCropSettings()
    {
        MapLevel mapLevel = Owner.Owner;
        for (int i = Resource.CropLocations.Count - 1; i >= 0; i--)
        {
            (int x, int y) = HexGeometry.CenterHexNumberToHex(StoredHexX, StoredHexY, hexNumber: Resource.CropLocations[i]);
            if (x >= 0 && mapLevel.Width > x && y >= 0 && mapLevel.Height > y)
            {
                Crop? crop = mapLevel.GetField(x, y).FindOwnedChild<Crop>(Crop.ClassId);
                crop?.UpdateSettings();
            }
        }
    }

    // Crops.pas:420
    public int GetCropCount() => CropFields.Count();

    /// <summary>The fields where a crop of this place grows.</summary>
    public IEnumerable<MapCoordinate> CropFields
        => LandForCrops.Where(place => Owner.Owner.GetField(place.X, place.Y).FindChild<Crop>(Crop.ClassId)?.CropOwner == this);

    /// <summary>The fields where a crop of this place can grow.</summary>
    public IEnumerable<MapCoordinate> LandForCrops
        => (Resource.CropLocationsOrNull ?? []).Select(number => HexGeometry.CenterHexNumberToHex(StoredHexX, StoredHexY, hexNumber: number))
            .Where(place => place.X >= 0 && place.Y >= 0 && place.X < Owner.Owner.Width && place.Y < Owner.Owner.Height)
            .Select(place => new MapCoordinate(place.X, Y: place.Y, MapLevel: HexLevel));

    // Crops.pas:463
    public void SetCropCount(int cropCount)
    {
        if (Status.Contains(MapObjectStatuses.PlacedOnMap) && !_changingCrops)
        {
            _changingCrops = true;
            using HeldLock changingCrops = new("crop change", release: () => _changingCrops = false);
            MapLevel mapLevel = Owner.Owner;
            List<Crop> crops = [];
            List<ushort> locations = [];
            // A structure removed after its resource died has no crop locations
            // left to release. The resource clears the list in its disposal.
            if (Resource.CropLocationsOrNull is { } cropLocations)
            {
                // The copy takes the hex numbers. The word list default is 0 and this list is not stored.
                locations.AddRange(cropLocations);
            }
            int i = locations.Count - 1;
            int x;
            int y;
            Crop? crop;
            for (; i >= 0; i -= 1)
            {
                (x, y) = HexGeometry.CenterHexNumberToHex(StoredHexX, StoredHexY, hexNumber: locations[i]);
                if (x >= 0 && x < mapLevel.Width && y >= 0 && y < mapLevel.Height)
                {
                    MapField field = mapLevel.GetField(x, y);
                    crop = field.FindOwnedChild<Crop>(Crop.ClassId);
                    if (crop is not null || !CanPlaceCrop(field))
                    {
                        if (crop is not null && crop.CropOwner == this)
                        {
                            crops.Add(crop);
                        }

                        locations.RemoveAt(i);
                    }
                }
                else
                {
                    locations.RemoveAt(i);
                }
            }

            if (crops.Count < cropCount)
            {
                Crop.Resource? resource = Resource.Engine.GamePack.MapObjectResourceList.FindChild<Crop.Resource>(Crop.Resource.ClassId);
                if (resource is not null)
                {
                    while (crops.Count != cropCount && locations.Count != 0)
                    {
                        i = Engine.StrategicMap.Random(locations.Count);
                        (x, y) = HexGeometry.CenterHexNumberToHex(StoredHexX, StoredHexY, hexNumber: locations[i]);
                        crop = resource.PlaceCrop(x.TruncateToSByte(), y.TruncateToSByte(), mapLevel: mapLevel.HexLevel.TruncateToSByte(), cropOwner: this);
                        if (crop is not null)
                        {
                            crops.Add(crop);
                            crop.SetCropOwner(this);
                        }

                        locations.RemoveAt(i);
                    }
                }
            }
            else
            {
                if (crops.Count > cropCount)
                {
                    while (crops.Count != cropCount && crops.Count != 0)
                    {
                        i = Engine.StrategicMap.Random(crops.Count);
                        (crops[i] ?? throw new NullReferenceException()).Dispose();
                        crops.RemoveAt(i);
                    }
                }
            }

            // The original clears the recursion guard only when the change works. Here a change that fails clears it
            // too, so the next one runs (deviations.md section 274).
            changingCrops.Dispose();
            CropsChanged();
        }
    }

    // Crops.pas:540
    public void LinkToCrops()
    {
        if (EditMode)
        {
            return;
        }

        MapLevel mapLevel = Owner.Owner;
        for (int i = Resource.CropLocations.Count - 1; i >= 0; i--)
        {
            (int x, int y) = HexGeometry.CenterHexNumberToHex(StoredHexX, StoredHexY, hexNumber: Resource.CropLocations[i]);
            if (x >= 0 && mapLevel.Width > x && y >= 0 && mapLevel.Height > y)
            {
                Crop? crop = mapLevel.GetField(x, y).FindChild<Crop>(Crop.ClassId);
                crop?.SetCropOwner(this);
            }
        }
    }

    // Crops.pas:287
    public override int GetIncome() => Income;
}
