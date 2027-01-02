// Translated from City.pas.
using System.Collections.Immutable;
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.AI;
using Aow.Game.AI.Groups;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiFormat;
using static Aow.Rtl.DelphiRounding;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;
using CombatWall = Aow.Game.Combat.WallType;

namespace Aow.Game.World.Structures;

// Mode, Race, Name, WallType, UpgradeLevel, Production, _flagId, EnchantmentList,
// Enchantments, _overlay, EnchantmentsVisible, WallBackImage, WallFrontImage, CityImage,
// DefendersMode
public partial class City : PlayerCropStructure, INegotiationParty, IBattleFieldInfoSource
{
    public City(CustomNode? owner, EngineObject holder) : base(owner)
    {
        Holder = holder;
        Production = new CityProductionControl(null)
        {
            Holder = CreationHolder(),
            City = this
        };
        _defendersMode = DefendersGenerateMode.Average;
        Race = RandomRace;
        Name = AbilityRules.TranslateResourceString(Engine, text: s_noNameText);
        UpgradeLevel = 1;
        Overlay = new CityOverlayHexSprite(null)
        {
            Holder = CreationHolder(),
            City = this
        };
        _enchantmentList = new GlobalEnchantmentList(null) { Holder = CreationHolder() };
        EnchantmentsVisible = false;
    }

    // City.pas:849
    public new const int ClassId = 131_336;

    public Modes Mode { get; set; }

    /// <summary>The race number of a city that takes a random race of the map on the first day.</summary>
    public const int RandomRace = -1;

    // The race number of a city that takes the first race in the history of the campaign. Lower numbers name the
    // later places.
    private const int FirstHistoryRace = -3;

    // A stored wall of this code is not a kind yet. The new day rolls one of the kinds below it.
    private const int UndecidedWall = (int)CombatWall.Stone + 1;

    // Flag images of one upgrade. A race number fits in the band, and the next level starts this many images later.
    private const int FlagImagesPerUpgrade = 64;

    // The city scanner word stores the race code at bit 16. A structure stores the same code at bit 8.
    private const int CityScannerRaceBit = 16;

    private const int ScannerSizeBit = 22;

    // The relation a race loses when someone razes its city.
    private const int RazeRelationChange = -30;

    // The number of a race, or one of the codes above until the first day.
    public int Race { get; private set; }
    public string Name { get; private set; } = "";
    public int WallType { get; set; }
    public int UpgradeLevel { get; private set; }

    public override string ToString() => Describe(() =>
    {
        string location = Owner is null ? "no-owner" : string.Create(CultureInfo.InvariantCulture, handler: $"({Owner.HexX},{Owner.HexY} L{Owner.HexLevel})");
        return string.Create(CultureInfo.InvariantCulture, handler: $"City {(string.IsNullOrEmpty(Name) ? "<no name>" : Name)} P{PlayerIdExtensions.ToOriginal(Player)} {location}");
    });

    public CityProductionControl Production { get; }

    private byte _flagId;
    private readonly GlobalEnchantmentList _enchantmentList;

    public CityEnchantmentIds Enchantments { get; private set; }

    public CityOverlayHexSprite Overlay { get; }

    public bool EnchantmentsVisible { get; private set; }
    public LibraryImage? WallBackImage { get; private set; }
    public LibraryImage? WallFrontImage { get; private set; }
    public LibraryImage? CityImage { get; private set; }

    private DefendersGenerateMode _defendersMode;

    // City.pas:839
    public override void Dispose()
    {
        if (Visible)
        {
            _ = Engine.StrategicMap.DynamicVisibleHexSprite.RemoveChild(Overlay);
        }

        Overlay.Dispose();
        base.Dispose();
        Production.Dispose();
        _enchantmentList.Dispose();
    }

    // City.pas:2157
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Name = persister.String("Name", value: Name);
        Race = persister.UnsignedByte(name: "Race", value: Race);
        WallType = persister.RawByte("WallType", value: WallType.TruncateToByte());
        // City.pas:783 sets the upgrade level to 1. An absent member reads as 0, which is outside
        // 1 to 4, so a live city the file does not store keeps the level it already holds.
        int storedUpgradeLevel = persister.Byte("UpgradeLevel", value: UpgradeLevel.TruncateToByte());
        UpgradeLevel = CountDomain.PresentOrCurrent(persister, field: "UpgradeLevel", stored: storedUpgradeLevel, current: UpgradeLevel);
        if (persister.Loading)
        {
            LevelCap.Require(field: "UpgradeLevel", value: UpgradeLevel, objectName: Name.Length > 0 ? Name : "City");
        }
        persister.Object("Production", persistable: Production);
        // A quake passes, so no save stores it, and a save that has it loads with the city at rest
        // (deviations.md section 183).
        Modes storedMode = persister.Set("Mode", value: Mode & ~Modes.TownQuake);
        if (persister.Loading)
        {
            Mode = storedMode & ~Modes.TownQuake;
        }

        _defendersMode = persister.Enum("DefendersMode", value: _defendersMode);
        persister.Object("EnchantmentList", persistable: _enchantmentList);
    }

    // City.pas:2194
    public override void PlayersChangedAfterChildren()
    {
        base.PlayersChangedAfterChildren();
        if (Race >= 0)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            if (strategicMap.Races.FindRace(Race) is null || !strategicMap.Races.GetRace(Race).Enabled)
            {
                Race = RandomRace;
                UpdateImages();
            }
        }
    }

    // City.pas:2203
    public override void UpdateVisibleForSeatedPlayerAfterChildren()
    {
        base.UpdateVisibleForSeatedPlayerAfterChildren();
        UpdateVisibleForSeatedPlayer();
    }

    // City.pas:2065
    public override void TerrainChanged(in HexSpriteTerrainInfo info)
    {
        base.TerrainChanged(info);
        UpdateImages();
    }

    // City.pas:2132
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        (int x, int y) = HexGeometry.HexToPixel(StoredHexX, StoredHexY);
        pixelXSurface = x - pixelXSurface;
        pixelYSurface = y - pixelYSurface;
        if (!Mode.Contains(Modes.Razed) || Building)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            if ((strategicMap.Status.Contains(HexSpriteMapStatuses.Editting) || !Fogged || !strategicMap.FogEnabled) && _flagId != NoFlag && (base.Resource.Claimed || (_flagId & IndependentFlag) == 0))
            {
                // The engine holds the map that draws the city.
                PlayerStructureResource cityResource = base.Resource;
                if (cityResource.FlagType <= 1)
                {
                    Engine.GamePack.FlagControl.ShowFlag(cityResource.FlagX + pixelXSurface, cityResource.FlagY + pixelYSurface, frameOffset: cityResource.Engine.HexSpriteMap!.Frame + x, _flagId, lockedSurface);
                }
                else
                {
                    Engine.GamePack.FlagControl.ShowStructureFlag(cityResource.FlagX + pixelXSurface, cityResource.FlagY + pixelYSurface, frameOffset: cityResource.Engine.HexSpriteMap!.Frame + x, _flagId, lockedSurface);
                }
            }
        }

        if (Mode.Contains(Modes.TownQuake))
        {
            pixelXSurface = pixelXSurface + PresentationRandom.Draw(5) - 2;
            pixelYSurface = pixelYSurface + PresentationRandom.Draw(5) - 2;
        }

        if (!Mode.Contains(Modes.Razed))
        {
            GetResource<Resource>().ShowCity(pixelXSurface, pixelYSurface, lockedSurface, city: this);
        }
        else
        {
            base.Resource.Show(pixelXSurface, pixelYSurface, lockedSurface, structure: this);
        }
    }

    // City.pas:2170
    public override bool PlaceOnMap()
    {
        bool result = base.PlaceOnMap();
        if (result)
        {
            UpdateMapFields(Owner.Owner, StoredHexX, StoredHexY);
        }

        return result;
    }

    // City.pas:2176
    public override void RemoveFromMap()
    {
        MapLevel mapLevel = Owner.Owner;
        base.RemoveFromMap();
        UpdateMapFields(mapLevel, StoredHexX, StoredHexY);
    }

    public override void AddScannerIcon(ScannerIconQuery query, MapFieldVisit visit)
    {
        if (Resource.TerrainList.Terrain[visit.HexNumber].Value is not null)
        {
            if (visit.HexNumber == 0)
            {
                StrategicMap strategicMap = Engine.StrategicMap;
                if ((!strategicMap.FogEnabled || !Fogged) && PlayerIdExtensions.ToOriginal(Player) >= 0)
                {
                    if (Player == PlayerId.Independent)
                    {
                        query.Value += ScannerIconQuery.IndependentCode << CityScannerRaceBit;
                    }
                    else
                    {
                        Player? player = strategicMap.Players[Player];
                        query.Value += (RaceNumber.ToOriginal(player.PlayerRace) + 1) << CityScannerRaceBit;
                    }
                }
                else
                {
                    query.Value += ScannerIconQuery.NoRaceCode << CityScannerRaceBit;
                }

                query.Value += (GetResource<Resource>().Size - 1) << ScannerSizeBit;
            }
        }
        else
        {
            base.AddScannerIcon(query, visit: visit);
        }
    }

    public virtual BattleFieldStrength GetBattleFieldStrength(in BattleFieldInfo info, MapFieldVisit visit)
        => Resource.TerrainList.Terrain[visit.HexNumber].Value is not null ? GetBattleFieldStrength(in info) : default;

    public virtual bool? InitializeCombat(Battle battle, ArmyHexSprite attacker, MapFieldVisit visit)
    {
        if (Resource.TerrainList.Terrain[visit.HexNumber].Value is not null)
        {
            InitializeCombat(battle, army: attacker);
            return true;
        }

        return null;
    }

    public override void PlayerChanged(int radius, MapFieldVisit visit)
    {
        base.PlayerChanged(radius, visit: visit);
        if (Resource.TerrainList.Terrain[visit.HexNumber].Value is not null)
        {
            UpdateVisibleForSeatedPlayer();
        }
    }

    public override int? GetWallType(MapField field, MapFieldVisit visit)
            => Resource.TerrainList.Terrain[visit.HexNumber].Value is not null
                && WallType != (int)CombatWall.None
                && !Mode.Contains(Modes.WarMode)
                && !IsRazed
                && this == field.FindNoneTransparentHexSprite(typeof(City))
                ? (byte)WallType
                : null;

    public override bool IsMagicShieldActive(MapFieldVisit visit)
            => Resource.TerrainList.Terrain[visit.HexNumber].Value is not null
                && Enchantments.Contains(CityEnchantmentIds.AntiMagicShell);

    public virtual bool IncomingNegotiateRequest(NegotiateRequestEventLog request, MapFieldVisit visit)
            => Resource.TerrainList.Terrain[visit.HexNumber].Value is not null && IncomingNegotiateRequest(request);

    public virtual bool? IncomingNegotiateOffer(NegotiateTokenEvent offer, MapFieldVisit visit)
            => Resource.TerrainList.Terrain[visit.HexNumber].Value is not null && IncomingNegotiateOffer(offer) ? true : null;

    public virtual sbyte? GetIndependentRelation(MapFieldVisit visit)
    {
        if (Resource.TerrainList.Terrain[visit.HexNumber].Value is not null && Player == PlayerId.Independent)
        {
            sbyte relation = (sbyte)GetIndependentRelation();
            return relation == RelationCode.None ? null : relation;
        }

        return null;
    }

    public override ProductionControl? GetProductionControl(MapFieldVisit visit)
            => Resource.TerrainList.Terrain[visit.HexNumber].Value is not null ? Production : null;

    // City.pas:2124
    public override void Deactivate()
    {
        UnregisterEnchantments();
        if (Player is not null)
        {
            _ = Engine.StrategicMap.Players[Player].ProductionControls.Remove(Production);
        }

        Production.Deactivate();
        base.Deactivate();
    }

    // City.pas:2184
    public override void UpdateMapField(in HexSpriteMapFieldInfo info)
    {
        base.UpdateMapField(info);
        if (Resource.TerrainList.GetTerrain(info.HexNumber).Value is not null)
        {
            info.MapField.FieldFlags = info.MapField.FieldFlags | MapField.BattleFieldInfoFlag;
        }
    }

    // City.pas:1246
    public override void MakeVisible(VisibilityList visibilityList)
    {
        if (!Status.Contains(MapObjectStatuses.Visible))
        {
            base.MakeVisible(visibilityList);
            if (((CityEnchantmentIds.GoldRush | CityEnchantmentIds.AntiMagicShell | CityEnchantmentIds.Warmonger) & Enchantments) != CityEnchantmentIds.None)
            {
                Overlay.MakeVisible(visibilityList);
            }
        }
    }

    // City.pas:1787
    public override FootprintCell<TerrainType> GetValidTerrainType(MapLevel mapLevel, int hexX, int hexY) => GetMostFrequentMapFieldTerrainType(mapLevel, hexX, hexY, defaultValue: null);

    // City.pas:2422
    public override LibraryImage? GetTopBorderImage()
    {
        LibraryImage? result = GetTopCityActionImage(ActiveOrder);
        result ??= Race != RandomRace
            ? HexLevel == 0
                ? Engine.GamePack.RaceResources.GetRaceResource(Race).ImageLibrary.GetSafe(40)
                : Engine.GamePack.RaceResources.GetRaceResource(Race).ImageLibrary.GetSafe(43)
            : null;

        if (Mode.Contains(Modes.Razed))
        {
            int index = 42;
            return Resource.ImageSequenceList?.ItemOrNull(index)?.GetPreviewImage();
        }

        return result;
    }

    // City.pas:2449
    public override LibraryImage? GetMiddleBorderImage()
    {
        LibraryImage? result = GetMiddleCityActionImage(ActiveOrder);
        result ??= Race != RandomRace
            ? HexLevel == 0
                ? Engine.GamePack.RaceResources.GetRaceResource(Race).ImageLibrary.GetSafe(41)
                : Engine.GamePack.RaceResources.GetRaceResource(Race).ImageLibrary.GetSafe(44)
            : null;

        if (Mode.Contains(Modes.Razed))
        {
            int index = 43;
            return Resource.ImageSequenceList?.ItemOrNull(index)?.GetPreviewImage();
        }

        return result;
    }

    // City.pas:2476
    public override LibraryImage? GetBottomBorderImage()
    {
        LibraryImage? result = GetBottomCityActionImage(ActiveOrder);
        result ??= Race >= 0
            ? HexLevel == 0
                ? Engine.GamePack.RaceResources.GetRaceResource(Race).ImageLibrary.GetSafe(42)
                : Engine.GamePack.RaceResources.GetRaceResource(Race).ImageLibrary.GetSafe(45)
            : null;

        if (Mode.Contains(Modes.Razed))
        {
            int index = 44;
            return Resource.ImageSequenceList?.ItemOrNull(index)?.GetPreviewImage();
        }

        return result;
    }

    // City.pas:2080
    public override string GetName() => Name;

    // City.pas:1623
    public override void SetRazed(bool isRazed)
    {
        if (isRazed != IsRazed)
        {
            Production.ExecuteDeleteProductions();
            if (isRazed)
            {
                SetPlayer(null);
            }

            Mode = isRazed ? Mode | Modes.Razed : Mode & ~Modes.Razed;

            ApplyStoredTerrainImage();
            ResetEnchantments();
            UpdateImages();
            UpdateCrops();
            Update();
            SetWallType(0);
        }
    }

    // City.pas:1618
    public override bool IsRazed => Mode.Contains(Modes.Razed);

    // City.pas:1111
    public override void SetupRazeDefenderAIGroup(UnitUserList armies, UnitUserList units)
    {
        if (Engine.StrategicMap.Random(8) == 0)
        {
            int unitsToIndependentRelation = UnitList.UnitsToIndependentRelation(units, defaultRelation: 5);
            // The manager registers a class for the refuge behavior, so it makes a group.
            AIGroup group = Engine.StrategicMap.AIGroupManager.CreateGroup(PlayerId.Independent, relation: unitsToIndependentRelation, behavior: GroupBehavior.Refuge);
            _ = group.AddUnits(units.Units);
        }
        else
        {
            base.SetupRazeDefenderAIGroup(armies, defenders: units);
        }
    }

    // City.pas:1134
    public override DefenseRequirements? GetDefenseRequirements(PlayerId? player)
    {
        if ((Mode & (Modes.WarMode | Modes.Razed)) == Modes.None)
        {
            BattleFieldInfo info = BattleFieldInfo.SetupBattleFieldInfo(player, relation: 0, requests: BattleFieldInfoRequests.None, damageTypes: AbilityRules.AllDamageTypes & ~DamageTypes.Wall);
            info.Requests |= BattleFieldInfoRequests.IgnorePassiveIndependents;
            int hexLevel = HexLevel;
            int hexY = HexY;
            int hexX = HexX;
            info = Engine.StrategicMap.RetrieveBattleFieldInfo(hexX, hexY, hexLevel, radius: 10, info);
            DefenseRequirements requirements = new() { Strength = info.Strength };
            int maximum = Round(Size * 5_000);
            int minimum = Round((double)(Size * 5_000) * Engine.StrategicMap.Players[player].AIControl.DefenseStrengthMultiplier);
            Status relation = player != PlayerId.Independent ? Engine.StrategicMap.Races.GetRace(Race).GetPlayerRelation(player) : Session.Status.Friendly;

            // { Original condition makes this neutral-player adjustment unreachable. }
            if (!relation.IsWellDisposed && player == Player && Player == PlayerId.Independent)
            {
                maximum = Round(maximum) + 7_500;
                minimum = maximum;
            }

            if (requirements.Strength < minimum)
            {
                requirements.Strength = minimum;
            }

            if (maximum < requirements.Strength)
            {
                requirements.Strength = maximum;
            }

            return requirements;
        }

        return null;
    }

    // City.pas:1123
    public override DefensePriority GetDefensePriority()
    {
        DefensePriority result;
        if ((Mode & (Modes.WarMode | Modes.Razed)) == Modes.None)
        {
            result = Size == 1 ? DefensePriority.Low : DefensePriority.Average;

            if (Production.Status == ProductionControlStatus.Producing && result == DefensePriority.Low)
            {
                result = DefensePriority.Average;
            }

            bool isHostile = Player != PlayerId.Independent;
            if (isHostile)
            {
                Status playerRelation = Engine.StrategicMap.Races.GetRace(Race).GetPlayerRelation(Player);
                isHostile = playerRelation.IsIllDisposed;
            }

            if (isHostile)
            {
                return DefensePriority.High;
            }
        }
        else
        {
            return DefensePriority.None;
        }

        return result;
    }

    // City.pas:1713
    public override void NewDay()
    {
        base.NewDay();
        if (Race < 0)
        {
            if (Race < RandomRace && Engine.StrategicMap.GameType == GameType.Campaign)
            {
                // A game of the campaign type runs with the engine's campaign.
                int historyIndex = FirstHistoryRace - Race;
                if (historyIndex >= 0 && historyIndex < Engine.Campaign!.RaceHistory.Count)
                {
                    SetRace(Engine.Campaign!.RaceHistory[historyIndex].TruncateToSByte());
                }
                else
                {
                    SetRace(Engine.StrategicMap.Races.GetRandomRace() ?? RandomRace);
                }
            }
            else
            {
                SetRace(Engine.StrategicMap.Races.GetRandomRace() ?? RandomRace);
            }
        }

        if (Engine.StrategicMap.Day == 1)
        {
            Production.UnitProductions.Clear();
            SetUpgradeLevel(UpgradeLevel);
            GenerateDefenders();
            if (WallType == UndecidedWall)
            {
                WallType = Engine.StrategicMap.Random(UndecidedWall).TruncateToByte();
                UpdateImages();
            }
        }

        CheckRebellion();
        if (Overlay.Mode == CityOverlayHexSprite.OverlayMode.ShowRazeAnimation)
        {
            Overlay.Mode = CityOverlayHexSprite.OverlayMode.Idle;
        }
    }

    // City.pas:1705
    public override void NewTurn(PlayerId player)
    {
        base.NewTurn(player);
        if (!Mode.Contains(Modes.WarMode))
        {
            Production.NewTurn(player);
        }

        if (player == Player)
        {
            if (Engine.StrategicMap.Players[player].PlayerType != PlayerType.Human)
            {
                UpdateAIMigration();
            }
        }
    }

    // City.pas:1335
    public override void ArmyPlaced(ArmyHexSprite placedArmySprite)
    {
        base.ArmyPlaced(placedArmySprite);
        if (Enchantments.Contains(CityEnchantmentIds.FountainOfLife))
        {
            _ = ExecuteFountainOfLife();
        }

        if (Enchantments.Contains(CityEnchantmentIds.AntiMagicShell))
        {
            Overlay.PlayFadeShellAnimation();
        }
    }

    // City.pas:1342
    public override void ArmyRemoved(ArmyHexSprite armyHexSprite)
    {
        base.ArmyRemoved(armyHexSprite);
        _ = UpdatePlayer();
    }

    // City.pas:886
    public override void BuildingDone()
    {
        UpgradeLevel = 1;
        WallType = 0;
        SetRace(RaceNumber.ToOriginal(Engine.StrategicMap.Players[BuildingPlayer].PlayerRace));
        base.BuildingDone();
    }

    // City.pas:1604
    public override bool GenerateRazeDefenders(PlayerId? player, UnitList units)
    {
        GenerateRebelUnits(units);
        return true;
    }

    // City.pas:1610
    public override bool ExecuteRaze(PlayerId? player)
    {
        bool result = base.ExecuteRaze(player);
        if (result)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            int playerRelationValue = strategicMap.Races.GetRace(Race).GetPlayerRelationValue(player);
            strategicMap.Races.GetRace(Race).SetPlayerRelationValue(player, relationValue: playerRelationValue + RazeRelationChange);
        }

        return result;
    }

    // City.pas:2611
    public override string GetCurrentActivityText()
    {
        if (Production.Queue.Count == 0)
        {
            return AbilityRules.TranslateResourceString(Engine, text: GameText.ProducingMerchandiseText);
        }
        else
        {
            ProductionItem? queue = Production.Queue[0];
            return Production.GetProductionNameProgressive(queue);
        }
    }

    // City.pas:876
    public override bool ValidateMap(DelphiStringCollection messages)
    {
        bool result = base.ValidateMap(messages);
        if (CompareText(b: AbilityRules.TranslateResourceString(Engine, text: s_noNameText), a: Name) == 0 || IsEmpty(Name))
        {
            _ = messages.Add($"{AbilityRules.TranslateResourceString(Engine, text: GameText.WarningText)}: {AbilityRules.TranslateResourceString(Engine, text: s_noNameSpecifiedText)}");
            return false;
        }

        return result;
    }

    // City.pas:1162
    public override AITargetData UpdateAITarget(in AITargetInfo info, AITargetData data)
    {
        if (!Mode.Contains(Modes.Razed))
        {
            switch (info.Mode)
            {
                case AITargetMode.Attack:
                case AITargetMode.Raid:
                    if (info.Player != Player)
                    {
                        int priority = data.Priority;
                        if (PlayerIdExtensions.ToOriginal(Player) > 0)
                        {
                            if (AbilityRules.ValidAttackRelation(info.Player, info.IndependentRelation, targetPlayer: Player, targetIndependentRelation: Race, engine: Engine))
                            {
                                priority = 100 + ((Size - 1) * 10);
                            }
                        }
                        else
                        {
                            if (Player == PlayerId.Independent)
                            {
                                Status playerRelation = Engine.StrategicMap.Races.GetRace(Race).GetPlayerRelation(info.Player);
                                if (playerRelation.IsWellDisposed)
                                {
                                    if (JoinAmount(info.Player) is { } amount)
                                    {
                                        data = data with { Cost = amount, TargetType = AITargetType.Negotiate };
                                        priority = 100 + ((Size - 1) * 10);
                                    }
                                    else
                                    {
                                        priority = 100 + ((Size - 1) * 10);
                                    }
                                }
                                else
                                {
                                    priority = 100 + ((Size - 1) * 10);
                                }
                            }
                            else
                            {
                                if (Mode.Contains(Modes.WarMode) && priority != 0)
                                {
                                    priority = 100 + ((Size - 1) * 10);
                                }
                            }
                        }

                        if (priority > data.Priority)
                        {
                            data = data with { Priority = priority };
                        }
                    }

                    break;
                case AITargetMode.Produce:
                    if (info.Player == Player)
                    {
                        data = data with { Priority = data.Priority | AITargetData.OwnProduce };
                    }

                    break;
                case AITargetMode.Fortify:
                    bool isFriendly = info.Player == Player;
                    if (isFriendly)
                    {
                        Status playerRelation = Engine.StrategicMap.Races.GetRace(Race).GetPlayerRelation(info.Player);
                        isFriendly = playerRelation.IsWellDisposed;
                    }

                    if (isFriendly && ActiveAction != CityAction.Migrate)
                    {
                        int size = Size;
                        int priority = 500 + (size * 100) + (WallType * 45);
                        if (Enchantments.Contains(CityEnchantmentIds.AntiMagicShell))
                        {
                            priority += 150;
                        }

                        if (HexLevel != 0)
                        {
                            priority += 50;
                        }

                        data = data with { Priority = priority };
                    }

                    break;
                case AITargetMode.Defend:
                    if (info.Player == Player)
                    {
                        int size = Size;
                        data = data with { Priority = 50 + (size * 20) };
                    }

                    break;
                case AITargetMode.Recruit:
                case AITargetMode.Hunt:
                case AITargetMode.GuardArea:
                case AITargetMode.AttackArmies:
                default:
                    break;
            }
        }

        return data;
    }

    // City.pas:867
    public override void Update()
    {
        if (UpdateCount == 0)
        {
            UpdateIncome();
            base.Update();
        }
    }

    // City.pas:852
    public override bool CanDoubleClick() => Engine.StrategicMap.SeatedPlayer == Player && !IsRazed && !Building;

    // City.pas:1639
    public override (int Cost, int Time) RebuildInfo => (Size * 25, Size + 1);

    // City.pas:1092
    public override void SetPlayer(PlayerId? player)
    {
        if (player != Player)
        {
            Production.PlayerChanged();
            ResetEnchantments();
            int removedProduction = -999;
            if (Player is not null)
            {
                removedProduction = Engine.StrategicMap.Players[Player].ProductionControls.Remove(Production);
            }

            if (FindEngine()?.Hooks.LoadProbe is { } playerProbe)
            {
                playerProbe($"city-player day={Engine.StrategicMap.Day} city={HexX},{HexY},{HexLevel} from={PlayerIdExtensions.ToOriginal(Player)} to={PlayerIdExtensions.ToOriginal(player)} removed={removedProduction}");
            }

            base.SetPlayer(player);
            // The original ends only a migration and lets a looting run on for the new owner (deviations.md
            // section 360). The end comes after the change, because the relation that it pays back updates the
            // army in the city, and the army asks for the owner of the city.
            if (!GateSwitches.EmulateOriginalBugs && ActiveAction is CityAction.Migrate or CityAction.Loot)
            {
                Production.ExecuteDeleteProduction(0);
            }
            else if (ActiveAction == CityAction.Migrate)
            {
                Production.ExecuteCancelProduction();
                Production.Queue.GetItemOrNull(0)?.Dispose();
            }

            ValidateAICityAction();
            UpdateAIMigration();
            if (Player is not null)
            {
                int addedProduction = Engine.StrategicMap.Players[Player].ProductionControls.Add(Production);
                if (FindEngine()?.Hooks.LoadProbe is { } addProbe)
                {
                    addProbe($"city-add day={Engine.StrategicMap.Day} city={HexX},{HexY},{HexLevel} player={PlayerIdExtensions.ToOriginal(Player)} slot={addedProduction}");
                }
            }
        }
    }

    // City.pas:2071
    public override void UpdateFlagId()
    {
        _flagId = !Status.Contains(MapObjectStatuses.EditMode) && (!Mode.Contains(Modes.Razed) || Building) && !Mode.Contains(Modes.WarMode)
            ? PlayerIdExtensions.ToOriginal(Player) > 0
                ? (byte)(RaceNumber.ToOriginal(Engine.StrategicMap.Players[Player].PlayerRace) + ((UpgradeLevel - 1) * FlagImagesPerUpgrade))
                : (byte)(IndependentFlag + ((UpgradeLevel - 1) * FlagImagesPerUpgrade))
            : NoFlag;
    }

    // City.pas:1792
    public override int VisibilityRange()
    {
        int result = 6;
        return UndergroundOrEnemyWaterMastery()
            ? (result + 1) >>> 1
            : result;
    }

    // City.pas:2225
    public override void FinalizeCombat(Battle combat)
    {
        if (combat.CombatResult.IsWonByAttacker)
        {
            CombatData combatData = combat.CombatData;
            SetPlayer(combatData.Players.GetPlayers(combatData.AttackerPlayer).Player);

            _ = UpdatePlayer();
        }
    }

    // City.pas:2214
    public override string GetCombatEventText(Battle combat)
    {
        if (!IsRazed)
        {
            if (combat.CombatResult.IsWonByAttacker)
            {
                string cityBattleWon = AbilityRules.TranslateResourceString(Engine, text: s_cityBattleWonFormat);
                string name = GetName();
                return Format(cityBattleWon, args: [name]);
            }
            else
            {
                if (combat.CombatResult == CombatResult.Defeat)
                {
                    string cityBattleLost = AbilityRules.TranslateResourceString(Engine, text: s_cityBattleLostFormat);
                    string name = GetName();
                    return Format(cityBattleLost, args: [name]);
                }
                else
                {
                    if (combat.CombatResult != CombatResult.CannotBreachWall)
                    {
                        string cityBattleDrawn = AbilityRules.TranslateResourceString(Engine, text: s_cityBattleDrawnFormat);
                        string name = GetName();
                        return Format(cityBattleDrawn, args: [name]);
                    }
                }
            }
        }

        return "";
    }

    // City.pas:1062
    public override void StructureCaptured(PlayerId? oldPlayer, PlayerId? newPlayer)
    {
        if (!IsRazed && !Building && oldPlayer == PlayerId.Independent && !Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting) && Status.Contains(MapObjectStatuses.Activated) && !base.Resource.Claimed)
        {
            CityProductionEventLog log = new(null, holder: CreationHolder()) { Player = newPlayer };
            string editName = EditName();
            log.Text = Format(AbilityRules.TranslateResourceString(Engine, text: GameText.StructureCapturedFormat), args: [editName]);
            log.Location = new MapCoordinate(HexX, HexY, HexLevel);
            EventLog.DistributeLocationEventLog(y: HexY, mapLevel: HexLevel, x: HexX, log: log, player: Player, execute: false);
        }
    }

    // City.pas:2271
    public override MoveAction GetMoveAction(PlayerId? player, MoveAction action)
    {
        MoveAction result = action;
        if (Player == PlayerId.Independent)
        {
            if (action is MoveAction.Normal or MoveAction.Attack && !IsRazed && !Mode.Contains(Modes.WarMode))
            {
                return JoinAmount(player) is not null ? MoveAction.Negotiate : MoveAction.Attack;
            }
        }
        else
        {
            if (Player != player && Player is not null)
            {
                return MoveAction.Attack;
            }
        }

        return result;
    }

    // City.pas:1285
    public override bool UpdatePlayer()
    {
        if (!(Mode.Contains(Modes.Razed) && !Building))
        {
            bool multiplePlayers = false;
            PlayerId? player = null;
            int count = TerrainCount;
            MapLevel mapLevel = Owner.Owner;
            HexNumberWalkData walk = new(StoredHexX, StoredHexY, radius: 0);
            while (walk.HexNumber < count && !multiplePlayers)
            {
                if (Resource.TerrainList.GetTerrain(walk.HexNumber).Value is not null && walk.X >= 0 && walk.Y >= 0 && walk.X < mapLevel.Width && walk.Y < mapLevel.Height)
                {
                    ArmyHexSprite? army = mapLevel.GetField(walk.X, walk.Y).FindArmyHexSprite();
                    if (army is not null)
                    {
                        if (player is null)
                        {
                            player = army.Army.Player;
                        }
                        else
                        {
                            multiplePlayers = army.Army.Player != player;
                        }
                    }
                }

                walk.Advance();
            }

            if (multiplePlayers)
            {
                if (!Mode.Contains(Modes.WarMode))
                {
                    Mode |= Modes.WarMode;
                    SetPlayer(null);
                    UpdateFlagId();
                    Update();
                }
            }
            else
            {
                if (Mode.Contains(Modes.WarMode))
                {
                    Mode &= ~Modes.WarMode;
                    SetPlayer(player ?? PlayerId.Independent);
                    UpdateFlagId();
                    Update();
                }
                else
                {
                    if (player is not null)
                    {
                        SetPlayer(player);
                    }
                }
            }
        }

        return true;
    }

    // City.pas:1728
    public override void UpdateIncome()
    {
        if (!IsRazed && ActiveAction != CityAction.Migrate && !Building)
        {
            SetIncome(CountDomain.FitByte(checked((GetCropCount() * CropIncome) + SizeIncome)));
            if (ProducesMerchandise)
            {
                SetIncome(CountDomain.FitByte(WithTrade(Income)));
            }

            if (Enchantments.Contains(CityEnchantmentIds.GoldRush))
            {
                SetIncome(CountDomain.FitByte(checked(Income * 2)));
            }
        }
        else
        {
            SetIncome(0);
        }
    }

    // City.pas:1741
    public override void UpdateCrops()
    {
        if (!EditMode)
        {
            int? count = IsRazed
                ? 0
                : Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting)
                    ? base.Resource.CropLocations.Count
                    : null;

            if (count is { } cropCount)
            {
                SetCropCount(cropCount);
            }

            UpdateCropSettings();
            UpdateIncome();
        }
    }

    // City.pas:2108
    // Null while the race of the city is random.
    public override int? GetRace() => RaceNumber.FromOriginal(Race);

    // City.pas:1211
    public override void CropTrampled(PlayerId? player)
    {
        if (player != Player && player != PlayerId.Independent)
        {
            int? race = PlayerIdExtensions.ToOriginal(Player) > 0 ? Engine.StrategicMap.Players[Player].PlayerRace : GetRace();

            StrategicMap strategicMap = Engine.StrategicMap;
            int playerRelationValue = strategicMap.Races.GetRace(race).GetPlayerRelationValue(player);
            strategicMap.Races.GetRace(race).SetPlayerRelationValue(player, relationValue: playerRelationValue + -5);
        }
    }

    // City.pas:2097
    public virtual void SetRace(int race)
    {
        if (race != Race)
        {
            Race = race;
            if (Race >= 0)
            {
                SetDefaultProductions();
            }

            UpdateCrops();
            UpdateImages();
        }
    }

    // City.pas:857
    public CityAction ActiveAction => ActiveOrder?.CityAction ?? CityAction.None;

    /// <summary>
    /// The city makes goods for its income. A city without an order does it too, and so does one with an order that
    /// names no action.
    /// </summary>
    public bool ProducesMerchandise => ActiveAction is CityAction.None or CityAction.Trade;

    // The order the city carries out, null when it produces nothing.
    public ProductionOrder? ActiveOrder => Production.Status == ProductionControlStatus.Producing ? Production.Queue[0].Order : null;

    // City.pas:894
    public void UpdateActiveEnchantments()
    {
        Enchantments = CityEnchantmentIds.None;
        for (int i = _enchantmentList.Count - 1; i >= 0; i--)
        {
            CityEnchantment enchantment = _enchantmentList.GetChild<CityEnchantment>(i);
            Enchantments |= enchantment.CityEnchantmentId.ToFlag();
        }
    }

    // City.pas:902
    public void RegisterEnchantments()
    {
        for (int i = _enchantmentList.Count - 1; i >= 0; i--)
        {
            GlobalEnchantment enchantment = _enchantmentList[i];
            _ = _enchantmentList[i].Activate(enchantment.PlayerIndex);
        }

        UpdateActiveEnchantments();
    }

    // City.pas:910
    public void UnregisterEnchantments()
    {
        for (int i = _enchantmentList.Count - 1; i >= 0; i--)
        {
            GlobalEnchantment enchantment = _enchantmentList[i];
            _ = _enchantmentList[i].Deactivate(PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(enchantment.PlayerIndex)));
        }
    }

    // City.pas:917
    public void ResetEnchantments()
    {
        UnregisterEnchantments();
        _enchantmentList.Clear();
        Enchantments = CityEnchantmentIds.None;
    }

    // City.pas:924
    public int AICityEnchantmentUpkeepPriority(CityEnchantmentId id)
    {
        return id switch
        {
            CityEnchantmentId.FountainOfLife => (Size * 25) + 600,
            CityEnchantmentId.GoldRush => (Size * 25) + 600,
            CityEnchantmentId.AntiMagicShell => (Size * 25) + 700,
            CityEnchantmentId.Warmonger => (Size * 25) + 600,
            _ => 0,
        };
    }

    // City.pas:935
    public void ActivateEnchantment(CityEnchantment enchantment)
    {
        enchantment.Owner = _enchantmentList;
        _ = enchantment.Activate(enchantment.PlayerIndex);
        Enchantments |= enchantment.CityEnchantmentId.ToFlag();
        if (enchantment.CityEnchantmentId == CityEnchantmentId.FountainOfLife)
        {
            _ = ExecuteFountainOfLife();
        }

        if (enchantment.CityEnchantmentId == CityEnchantmentId.GoldRush)
        {
            UpdateIncome();
        }

        if (enchantment.CityEnchantmentId == CityEnchantmentId.AntiMagicShell)
        {
            Overlay.PlaySetupShellAnimation();
        }
    }

    // City.pas:945
    public void DeactivateEnchantment(CityEnchantment enchantment)
    {
        enchantment.Owner = null;
        _ = enchantment.Deactivate(PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(enchantment.PlayerIndex)));
        UpdateActiveEnchantments();
        if (enchantment.CityEnchantmentId == CityEnchantmentId.GoldRush)
        {
            UpdateIncome();
        }

        enchantment.Dispose();
        Update();
    }

    // City.pas:955
    public void ListEnhancementsInfo(DelphiStringCollection list)
    {
        _ = list.Add(Format(AbilityRules.TranslateResourceString(Engine, text: s_upgradeLevelFormat), args: [UpgradeLevel.ToString(CultureInfo.InvariantCulture)]));
        if (WallType == (int)CombatWall.Wood)
        {
            _ = list.Add(AbilityRules.TranslateResourceString(Engine, text: GameText.WoodenWallText));
        }

        if (WallType == (int)CombatWall.Stone)
        {
            _ = list.Add(AbilityRules.TranslateResourceString(Engine, text: GameText.StoneWallText));
        }

        if (Enchantments.Contains(CityEnchantmentIds.FountainOfLife))
        {
            _ = list.Add(PortMessage.Format(PortText.CityEnchantment, arguments: [AbilityRules.TranslateResourceString(Engine, text: GameText.FountainOfLifeText)]));
        }

        if (Enchantments.Contains(CityEnchantmentIds.GoldRush))
        {
            _ = list.Add(PortMessage.Format(PortText.CityEnchantment, arguments: [AbilityRules.TranslateResourceString(Engine, text: GameText.GoldRushText)]));
        }

        if (Enchantments.Contains(CityEnchantmentIds.AntiMagicShell))
        {
            _ = list.Add(PortMessage.Format(PortText.CityEnchantment, arguments: [AbilityRules.TranslateResourceString(Engine, text: GameText.AntiMagicShellText)]));
        }

        if (Enchantments.Contains(CityEnchantmentIds.Warmonger))
        {
            _ = list.Add(PortMessage.Format(PortText.CityEnchantment, arguments: [AbilityRules.TranslateResourceString(Engine, text: GameText.WarmongerText)]));
        }
    }

    // City.pas:970
    public void StartTownQuake() => Mode |= Modes.TownQuake;

    // City.pas:973
    public void StopTownQuake() => Mode &= ~Modes.TownQuake;

    // City.pas:976
    public void ExecuteAnarchy()
    {
        Mode |= Modes.Anarchy;
        try
        {
            CheckRebellion();
        }
        finally
        {
            Mode &= ~Modes.Anarchy;
        }
    }

    // City.pas:983
    public bool ExecuteFountainOfLife()
    {
        ArmyHSList armies = new(null)
        {
            Holder = CreationHolder()
        };
        _ = ListArmies(armies);
        bool result = false;
        bool playSound = false;
        for (int i = 0, last = armies.Count - 1; i <= last; i++)
        {
            if (armies[i].Army.HealUnits(TroopSelection.All(armies[i].Army)))
            {
                StrategicMap strategicMap = Engine.StrategicMap;
                if (strategicMap.VisibleForPlayer(armies[i].HexX, armies[i].HexY, armies[i].HexLevel, player: strategicMap.SeatedPlayer))
                {
                    ImageSequenceAnimation animation = new(null) { Holder = CreationHolder() };
                    animation.SetImageSequence(Engine.GamePack.AbilityControl[AbilityId.Healing].ImageSequences.ImageSequences[0]);
                    animation.AnimationLevel = ForegroundSpriteLevel;
                    _ = Engine.StrategicMap.PlaceHex(animation, armies[i].HexX, armies[i].HexY, mapLevel: armies[i].HexLevel);
                    playSound = playSound
                        || armies[i].Army.Player == Engine.StrategicMap.SeatedPlayer
                        || Engine.StrategicMap.Watching(armies[i].HexX, armies[i].HexY, mapLevel: armies[i].HexLevel, radius: 1);
                }

                result = true;
            }
        }

        if (playSound)
        {
            _ = Engine.GamePack.AbilityControl[AbilityId.Healing].SfxLibrary.Play(0);
        }

        armies.Dispose();
        return result;
    }

    // City.pas:1015
    public void UpdateAIMigration()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Day != 0 && !strategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            if (PlayerIdExtensions.ToOriginal(Player) > 0)
            {
                bool canMigrate = strategicMap.Players[Player].PlayerType != PlayerType.Human && ((Modes.WarMode | Modes.Razed) & Mode) == Modes.None;
                if (canMigrate)
                {
                    canMigrate = ProducesMerchandise;
                }

                bool wantsMigration = canMigrate;
                if (wantsMigration)
                {
                    Status playerRelation = strategicMap.Races.GetRace(Race).GetPlayerRelation(Player);
                    wantsMigration = !playerRelation.IsWellDisposed;
                }

                if (wantsMigration)
                {
                    MigrationList selection = CreateMigrationSelection();
                    int bestValue = 0;
                    int? bestIndex = null;
                    for (int itemIndex = 0, last = selection.Count - 1; itemIndex <= last; itemIndex++)
                    {
                        MigrationItem itemRelation = selection[itemIndex];
                        int candidateValue;
                        if (itemRelation.Relation.IsWellDisposed)
                        {
                            MigrationItem itemRace = selection[itemIndex];
                            bool passed = Engine.StrategicMap.Players.RaceToPlayer(itemRace.Race) is null;
                            if (!passed)
                            {
                                MigrationItem migrationItem = selection[itemIndex];
                                Player? player = Engine.StrategicMap.Players[Player];
                                passed = migrationItem.Race == player.PlayerRace;
                            }

                            candidateValue = passed ? 10 : 5;
                        }
                        else
                        {
                            candidateValue = 0;
                        }

                        candidateValue += selection[itemIndex].Time;
                        if (candidateValue > bestValue || (candidateValue == bestValue && Engine.StrategicMap.Random(2) == 1))
                        {
                            bestValue = candidateValue;
                            bestIndex = itemIndex;
                        }
                    }

                    if (bestIndex is { } chosenIndex)
                    {
                        Production.ExecuteDeleteProductions();
                        ProductionItem item = new(null)
                        {
                            Holder = CreationHolder(),
                            Order = new Migrate(selection[chosenIndex].Race)
                        };
                        Production.ExecuteAddProduction(item);
                        item.Dispose();
                    }

                    selection.Dispose();
                }
            }
            else
            {
                bool losesProduction = Player == PlayerId.Independent;
                if (losesProduction)
                {
                    CityAction activeAction = ActiveAction;
                    losesProduction = activeAction is CityAction.Migrate or CityAction.Loot;
                }

                if (losesProduction)
                {
                    Production.ExecuteDeleteProductions();
                }
            }
        }
    }

    // City.pas:1081
    public void ValidateAICityAction()
    {
        bool isUnproductive = PlayerIdExtensions.ToOriginal(Player) > 0 && Engine.StrategicMap.Players[Player].PlayerType != PlayerType.Human && ((Modes.WarMode | Modes.Razed) & Mode) == Modes.None;
        if (isUnproductive)
        {
            isUnproductive = !ProducesMerchandise;
        }

        if (isUnproductive)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            Status playerRelation = strategicMap.Races.GetRace(Race).GetPlayerRelation(Player);
            bool contains = !playerRelation.IsWellDisposed;
            if (contains)
            {
                bool isMigratingToFriend = false;
                if (ActiveOrder is Migrate migrate)
                {
                    Status migrationRelation = strategicMap.Races.GetRace(migrate.Race).GetPlayerRelation(Player);
                    isMigratingToFriend = migrationRelation.IsWellDisposed;
                }

                contains = !isMigratingToFriend;
            }

            bool cancel = contains;
            if (cancel)
            {
                Production.ExecuteDeleteProductions();
            }
        }
    }

    // City.pas:1222
    public bool MoveArmiesOutOfCity(MoveOutOfCitySelections selection)
    {
        bool result = true;
        int count = TerrainCount;
        MapLevel mapLevel = Owner.Owner;
        // { This eliminated copy preserves the original saved registers. }
        HexNumberWalkData walk = new(StoredHexX, StoredHexY, radius: 0);
        while (walk.HexNumber < count && result)
        {
            if (Resource.TerrainList.GetTerrain(walk.HexNumber).Value is not null && walk.X >= 0 && walk.Y >= 0 && walk.X < mapLevel.Width && walk.Y < mapLevel.Height)
            {
                ArmyHexSprite? army = mapLevel.GetField(walk.X, walk.Y).FindArmyHexSprite();
                if (army is not null && (!selection.Contains(MoveOutOfCitySelections.SkipOwnPlayer) || army.Army.Player != Player))
                {
                    result = army.Place(mapLevel: HexLevel, x: walk.X.TruncateToSByte(), y: walk.Y.TruncateToSByte(), mode: ArmyPlaceModes.Safe | ArmyPlaceModes.ScanArea);
                }
            }

            walk.Advance();
        }

        return result;
    }

    // City.pas:1256
    public int Size => GetResource<Resource>().Size;

    private int SizeIncome => Size * 5;

    public override int PayWithoutWork(int cropCount) => WithTrade((cropCount * CropIncome) + SizeIncome);

    // City.pas:1348
    public int UpgradeCost()
    {
        int size = Size;
        return UpgradePrices[size - 1];
    }

    // City.pas:1351
    public int UpgradeTime() => 3;

    // City.pas:1356
    public Verdict CanUpgrade(bool queue)
    {
        int level = UpgradeLevel;
        if (queue)
        {
            level += Production.Queue.Count(item => item.Order is Upgrade);
        }
        return level < Size
            ? Verdict.Allow
            : new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: s_maxUpgradeLevelReachedText));
    }

    // City.pas:1371
    public bool Upgrade(bool queue)
    {
        if (CanUpgrade(queue).IsAllowed && !Engine.StrategicMap.Players[Player].IsBusy)
        {
            ProductionItem item = new(null)
            {
                Holder = CreationHolder(),
                Order = new Upgrade()
            };
            _ = Production.Produce(item, isQueued: queue);
            item.Dispose();
            return true;
        }
        else
        {
            return false;
        }
    }

    // City.pas:1386. A stone wall has no further price.
    public int? FortifyCost()
    {
        switch (WallType)
        {
            case (byte)CombatWall.None:
                int sizeForWood = Size;
                return WoodWallPrices[sizeForWood - 1];
            case (byte)CombatWall.Wood:
                int sizeForStone = Size;
                return StoneWallPrices[sizeForStone - 1];
            default:
                return null;
        }
    }

    // City.pas:1395
    public int FortifyTime() => 2;

    // City.pas:1400
    public Verdict CanFortify(bool queue)
    {
        int level = WallType;
        if (queue)
        {
            level += Production.Queue.Count(item => item.Order is Fortify);
        }
        // City.pas:1387. Stone is the last wall, so a queued fortify that reaches it stops.
        return level != (int)CombatWall.Stone
            ? Verdict.Allow
            : new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: MaxFortifyLevelReachedText));
    }

    // City.pas:1415
    public bool Fortify(bool queue)
    {
        if (CanFortify(queue).IsAllowed && !Engine.StrategicMap.Players[Player].IsBusy)
        {
            ProductionItem item = new(null)
            {
                Holder = CreationHolder(),
                Order = new Fortify()
            };
            _ = Production.Produce(item, isQueued: queue);
            item.Dispose();
            return true;
        }
        else
        {
            return false;
        }
    }

    // City.pas:1440
    public Verdict CanProduce(int index, bool queue) => Production.CanProduceUnit(index, isQueued: queue);

    // City.pas:1445
    public bool Produce(int index, bool queue) => Production.ProduceUnit(index, isQueued: queue);

    // City.pas:1450
    public int ResearchCost(int index) => Production.UnitResearchGold(index);

    // City.pas:1460
    public Verdict CanResearch(int index, bool queue) => Production.CanResearchUnit(index, isQueued: queue);

    // City.pas:1465
    public bool Research(int index, bool queue) => Production.ResearchUnit(index, isQueued: queue);

    // City.pas:1470
    public Verdict CanTrade(bool queue) => Verdict.Allow;

    // City.pas:1475
    public bool Trade(bool queue)
    {
        if (CanTrade(queue).IsAllowed && !Engine.StrategicMap.Players[Player].IsBusy)
        {
            ProductionItem item = new(null)
            {
                Holder = CreationHolder(),
                Order = queue ? new Trade(1) : new Trade(-1)
            };

            _ = Production.Produce(item, isQueued: queue);
            item.Dispose();
            return true;
        }
        else
        {
            return false;
        }
    }

    // City.pas:1491
    public int LootTime() => Size;

    // City.pas:1496
    public Verdict CanLoot() => Mode.Contains(Modes.Razed) ? new Verdict.Refused() : Verdict.Allow;

    // City.pas:1499
    public bool Loot()
    {
        if (CanLoot().IsAllowed && !Engine.StrategicMap.Players[Player].IsBusy)
        {
            ProductionItem item = new(null)
            {
                Holder = CreationHolder(),
                Order = new Loot()
            };
            _ = Production.Produce(item, isQueued: false);
            item.Dispose();
            return true;
        }
        else
        {
            return false;
        }
    }

    // City.pas:1514
    // A race the city cannot take has no migration time.
    public int? MigrationTime(int race)
    {
        if (CanMigrate(race).IsAllowed)
        {
            if (race != Race)
            {
                int? radius = null;
                MapLevel mapLevel = Owner.Owner;
                HexNumberWalkData walk = new(StoredHexX, StoredHexY, radius: 1);
                while (walk.Radius <= 20 && radius is null)
                {
                    if (walk.X >= 0 && walk.Y >= 0 && walk.X < mapLevel.Width && walk.Y < mapLevel.Height)
                    {
                        City? city = mapLevel.GetField(walk.X, walk.Y).FindNoneTransparentHexSprite<City>();
                        if (city is not null && city.Race == race)
                        {
                            radius = walk.Radius;
                        }
                    }

                    walk.Advance();
                }

                return radius is { } distance ? (distance / 10) + 3 : 5;
            }
            else
            {
                return 0;
            }
        }
        else
        {
            return null;
        }
    }

    // City.pas:1544
    public Verdict CanMigrate(int race)
    {
        bool result;
        if (Race != race)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            result = RaceInCity(race, player: Player, strategicMap: strategicMap);
            // The scan starts at the last player and stops before slot 0.
            int otherPlayers = strategicMap.Players.Count - 1;
            result = result || (otherPlayers >= 1 && Enumerable.Range(1, count: otherPlayers).Reverse().Any(index =>
                strategicMap.Players.GetDiplomaticRelation(PlayerId.FromOriginal((sbyte)index), otherPlayer: Player) == DiplomaticRelation.Alliance
                && RaceInCity(race, player: PlayerId.FromOriginal((sbyte)index), strategicMap: strategicMap)));
        }
        else
        {
            return new Verdict.Refused(AbilityRules.TranslatePortText(PortText.CityHasRaceAlready));
        }

        return result ? Verdict.Allow : new Verdict.Refused(AbilityRules.TranslatePortText(PortText.NoCityHasRace));
    }

    // City.pas:1561
    public bool Migrate(int race)
    {
        if (CanMigrate(race).IsAllowed && !Engine.StrategicMap.Players[Player].IsBusy)
        {
            ProductionItem item = new(null)
            {
                Holder = CreationHolder(),
                Order = new Migrate(race)
            };
            _ = Production.Produce(item, isQueued: false);
            item.Dispose();
            return true;
        }
        else
        {
            return false;
        }
    }

    // City.pas:1577
    public MigrationItem? CreateMigrationItem(int race)
    {
        return CanMigrate(race).IsAllowed && MigrationTime(race) is { } time
            ? new MigrationItem(null)
            {
                Holder = CreationHolder(),
                Race = race,
                Time = time,
                Relation = Engine.StrategicMap.Races.GetRace(race).GetPlayerRelation(Player)
            }
            : null;
    }

    // City.pas:1589
    public MigrationList CreateMigrationSelection()
    {
        MigrationList result = new(null) { Holder = CreationHolder() };
        for (int raceNumber = 0, last = Engine.StrategicMap.Races.Count - 1; raceNumber <= last; raceNumber++)
        {
            if (Engine.StrategicMap.Races.GetRace(raceNumber).Enabled)
            {
                MigrationItem? item = CreateMigrationItem(raceNumber.TruncateToSByte());
                if (item is not null && !item.Relation.IsIllDisposed)
                {
                    item.Owner = result;
                }
                else
                {
                    item?.Dispose();
                }
            }
        }

        return result;
    }

    /// <summary>The city rebels when a number from 0 to 99 is not above this, or never for null.</summary>
    private static int? RebellionRollOf(CivilStatus status) => status switch
    {
        CivilStatus.Unruly => 50,
        CivilStatus.Unrest => 10,
        CivilStatus.Stable or CivilStatus.Content or CivilStatus.Cheerful or CivilStatus.Oppressed or CivilStatus.Slavery or _ => null,
    };

    /// <summary>The chance in percent that the city leaves its player on a day, as its people are now.</summary>
    public int RebellionChance => Player == PlayerId.Independent || IsRazed || RebellionRollOf(GetCivilStatus()) is not { } roll ? 0 : roll + 1;

    // City.pas:1645
    public void CheckRebellion()
    {
        if (Player != PlayerId.Independent)
        {
            if (RebellionRollOf(GetCivilStatus()) is { } roll && !IsRazed)
            {
                if (roll >= Engine.StrategicMap.Random(100))
                {
                    _ = MoveArmiesOutOfCity(MoveOutOfCitySelections.None);
                    CityRebellionEventLog log = new(null, holder: CreationHolder())
                    {
                        Player = Player,
                        CityName = GetName(),
                        Location = new MapCoordinate(HexX, HexY, HexLevel),
                    };
                    EventLog.DistributeLocationEventLog(y: HexY, mapLevel: HexLevel, x: HexX, log: log, player: Player, execute: false);
                    SetPlayer(PlayerId.Independent);
                    UnitList units = new(null)
                    {
                        Holder = CreationHolder()
                    };
                    GenerateRebelUnits(units);
                    for (int i = units.Count - 1; i >= 0; i--)
                    {
                        _ = units[i].Place(HexX, HexY, mapLevel: HexLevel, player: PlayerId.Independent, mode: UnitPlaceModes.None);
                    }

                    units.Dispose();
                    Production.ExecuteDeleteProductions();
                }
            }
        }
    }

    // City.pas:1672. Weak is one step of gold. Each level above weak adds the same step.
    private const int DefenderBudgetStep = 25;

    // City.pas:1681
    public void GenerateDefenders()
    {
        if (!IsRazed && _defendersMode != DefendersGenerateMode.None && !Mode.Contains(Modes.WarMode) && Player == PlayerId.Independent)
        {
            ArmyHSList armies = new(null)
            {
                Holder = CreationHolder()
            };
            _ = ListArmies(armies);
            if (_defendersMode == DefendersGenerateMode.Random)
            {
                _defendersMode = (DefendersGenerateMode)(Engine.Random.Next(3) + (int)DefendersGenerateMode.Weak);
            }

            int defenderValue = (((int)_defendersMode - (int)DefendersGenerateMode.Weak) * DefenderBudgetStep) + DefenderBudgetStep;
            defenderValue += (Size - 1) * defenderValue / 2;
            for (int i = 0, last = armies.Count - 1; i <= last; i++)
            {
                defenderValue -= armies[i].Army.ObtainValue(TroopSelection.All(armies[i].Army));
            }

            if (defenderValue > 0)
            {
                Engine.Random.Seed = Engine.StrategicMap.Random(1_048_575);
                RaceResource? raceResource = Engine.GamePack.RaceResources.GetRaceResource(Race);
                int hexLevel = HexLevel;
                int hexY = HexY;
                _ = AbilityRules.PlaceRandomUnits(HexX, hexY, mapLevel: hexLevel, player: PlayerId.Independent, unitIndexes: raceResource.UnitIndexes, level: UpgradeLevel, budget: defenderValue, types: UnitTypes.Humanoid | UnitTypes.Creature, engine: Engine);
            }

            armies.Dispose();
        }
    }

    // City.pas:1755
    public void ListIncomeInfo(DelphiStringCollection names, DelphiStringCollection values)
    {
        int income = Size * 5;
        _ = names.Add(AbilityRules.TranslateResourceString(Engine, text: GameText.BaseIncomeText));
        _ = values.Add(income.ToString(CultureInfo.InvariantCulture));
        income += GetCropCount() * 2;
        int cropCount = GetCropCount();
        _ = names.Add(Format(AbilityRules.TranslatePlural(Engine, text: s_cropFieldsFormat, count: cropCount), args: [cropCount.ToString(CultureInfo.InvariantCulture)]));
        _ = values.Add((GetCropCount() * 2).ToString(CultureInfo.InvariantCulture));
        if (ProducesMerchandise)
        {
            _ = names.Add(AbilityRules.TranslateResourceString(Engine, text: GameText.ProducingMerchandiseText));
            _ = values.Add(Round(income * 0.25).ToString(CultureInfo.InvariantCulture));
            income += Round(income * 0.25);
        }

        if (Enchantments.Contains(CityEnchantmentIds.GoldRush))
        {
            _ = names.Add(AbilityRules.TranslateResourceString(Engine, text: GameText.GoldRushText));
            _ = values.Add(income.ToString(CultureInfo.InvariantCulture));
        }
    }

    // City.pas:1800
    public void SetDefaultProductions()
    {
        Production.UnitProductions.Clear();
        if (Race >= 0)
        {
            SetUpgradeLevel(UpgradeLevel);
        }
    }

    // City.pas:1816
    public void ListCivilStatusInfo(DelphiStringCollection list)
    {
        if (Player != PlayerId.Independent && Race >= 0)
        {
            Status playerRelation = Engine.StrategicMap.Races.GetRace(Race).GetPlayerRelation(Player);
            string status = AbilityRules.TranslateResourceString(Engine, text: GameTables.StatusTexts[(int)playerRelation]);
            _ = list.Add(Format(AbilityRules.TranslateResourceString(Engine, text: s_raceRelationFormat), args: [status]));
            if (TerrainType.Value is { } penaltyTerrain && RaceTerrain[Race].Penalty.Contains(penaltyTerrain.ToFlag()))
            {
                string terrainPenaltyX = AbilityRules.TranslateResourceString(Engine, text: s_terrainPenaltyFormat);
                string terrainType = Engine.GamePack.TerrainTypes[penaltyTerrain.ToOriginal()];
                _ = list.Add(Format(terrainPenaltyX, args: [terrainType]));
            }

            if (TerrainType.Value is { } bonusTerrain && RaceTerrain[Race].Bonus.Contains(bonusTerrain.ToFlag()))
            {
                string terrainBonusX = AbilityRules.TranslateResourceString(Engine, text: s_terrainBonusFormat);
                string terrainType = Engine.GamePack.TerrainTypes[bonusTerrain.ToOriginal()];
                _ = list.Add(Format(terrainBonusX, args: [terrainType]));
            }

            CombatPredictor predictor = new(this);
            ArmyHSList armies = new(null)
            {
                Holder = CreationHolder()
            };
            _ = ListArmies(armies);
            for (int i = 0, last = armies.Count - 1; i <= last; i++)
            {
                for (int j = 0, lastJ = armies[i].Army.Units.Count - 1; j <= lastJ; j++)
                {
                    Troop? troop = armies[i].Army.Units[j];
                    if (troop.MoraleValue <= 40)
                    {
                        predictor.AddOpponent(troop, behindWall: 0);
                    }
                    else
                    {
                        predictor.AddUnit(troop);
                    }
                }
            }

            UnitList units = new(null) { Holder = CreationHolder() };
            GenerateRebelUnits(units);
            units.MarkScopeTemporaries();
            for (int j = 0, last = units.Count - 1; j <= last; j++)
            {
                predictor.AddOpponent(units[j], behindWall: 0);
            }

            if (predictor.Execute() == CombatResult.Victory)
            {
                if (predictor.GetSuperiority() / 4 >= 75)
                {
                    string strong = AbilityRules.TranslateResourceString(Engine, text: s_strongText);
                    _ = list.Add(Format(AbilityRules.TranslateResourceString(Engine, text: s_occupationForcesFormat), args: [strong]));
                }
                else
                {
                    string average = AbilityRules.TranslateResourceString(Engine, text: s_averageText);
                    _ = list.Add(Format(AbilityRules.TranslateResourceString(Engine, text: s_occupationForcesFormat), args: [average]));
                }
            }
            else
            {
                string weak = AbilityRules.TranslateResourceString(Engine, text: s_weakText);
                _ = list.Add(Format(AbilityRules.TranslateResourceString(Engine, text: s_occupationForcesFormat), args: [weak]));
            }

            // The predictor borrows the scope rebels, so it lets go before the list discards them.
            predictor.Dispose();
            units.Dispose();
            armies.Dispose();
        }
    }

    // City.pas:1861
    public CivilStatus GetCivilStatus()
    {
        if (Player != PlayerId.Independent && !Mode.Contains(Modes.WarMode))
        {
            Status relation = Mode.Contains(Modes.Anarchy)
                ? Session.Status.Hostile
                : Engine.StrategicMap.Races.GetRace(Race).GetPlayerRelation(Player);

            int score = relation switch
            {
                Session.Status.Hostile => -35,
                Session.Status.Wary => -25,
                Session.Status.Neutral => 0,
                Session.Status.Polite => 15,
                Session.Status.Friendly => 25,
                _ => 0,
            };
            score = score + (WallType * 5) + (UpgradeLevel * 5);
            if (Race >= 0)
            {
                if (TerrainType.Value is { } penaltyTerrain && RaceTerrain[Race].Penalty.Contains(penaltyTerrain.ToFlag()))
                {
                    score += -10;
                }

                if (TerrainType.Value is { } bonusTerrain && RaceTerrain[Race].Bonus.Contains(bonusTerrain.ToFlag()))
                {
                    score += 10;
                }

                CombatPredictor predictor = new(this);
                int armyValue = 0;
                ArmyHSList armies = new(null)
                {
                    Holder = CreationHolder()
                };
                _ = ListArmies(armies);
                for (int i = 0, last = armies.Count - 1; i <= last; i++)
                {
                    for (int j = 0, lastJ = armies[i].Army.Units.Count - 1; j <= lastJ; j++)
                    {
                        Troop? troop = armies[i].Army.Units[j];
                        if (troop.MoraleValue <= 40)
                        {
                            predictor.AddOpponent(troop, behindWall: 0);
                            // { Original anarchy counts disloyal defenders twice. }
                            if (Mode.Contains(Modes.Anarchy))
                            {
                                predictor.AddOpponent(troop, behindWall: 0);
                            }
                        }
                        else
                        {
                            armyValue += troop.GetObtainValue();
                            predictor.AddUnit(troop);
                        }
                    }
                }

                armies.Dispose();
                UnitList? units = null;
                if (relation.IsIllDisposed)
                {
                    units = new(null) { Holder = CreationHolder() };
                    GenerateRebelUnits(units);
                    units.MarkScopeTemporaries();
                    for (int i = 0, last = units.Count - 1; i <= last; i++)
                    {
                        predictor.AddOpponent(units[i], behindWall: 0);
                        if (Mode.Contains(Modes.Anarchy))
                        {
                            predictor.AddOpponent(units[i], behindWall: 0);
                        }
                    }

                    int bonus;
                    if (predictor.Execute() == CombatResult.Victory)
                    {
                        bonus = predictor.GetSuperiority() / 4;
                        bonus = bonus >= 75 ? 75 : bonus >= 26 ? 50 : 25;
                    }
                    else
                    {
                        bonus = 0;
                    }

                    score += bonus;
                }
                else
                {
                    if (relation.IsWellDisposed)
                    {
                        armyValue /= Size * 10;
                        if (armyValue > 10)
                        {
                            armyValue = 10;
                        }

                        score += armyValue;
                    }
                }

                // The predictor borrows the scope rebels, so it lets go before the list discards them.
                predictor.Dispose();
                units?.Dispose();
                return score < -30
                    ? CivilStatus.Unruly
                    : score < -10
                        ? CivilStatus.Unrest
                        : score < 10
                            ? CivilStatus.Stable
                            : score < 30
? relation.IsIllDisposed
                                    ? CivilStatus.Oppressed
                                    : CivilStatus.Content
: relation.IsIllDisposed
                                    ? CivilStatus.Slavery
                                    : CivilStatus.Cheerful;
            }
            else
            {
                return CivilStatus.Stable;
            }
        }
        else
        {
            return CivilStatus.Stable;
        }
    }

    // City.pas:1985
    public void SetUpgradeLevel(int level)
    {
        if (level > Size)
        {
            level = Size;
        }

        if (level < 1)
        {
            level = 1;
        }

        UpgradeLevel = level;
        if (Race >= 0)
        {
            RaceResource? raceResource = Engine.GamePack.RaceResources.GetRaceResource(Race);
            foreach (CatalogSlot<int> unitRow in CatalogSequence.Reverse(raceResource.UnitIndexes.Items))
            {
                int slot = unitRow.Slot;
                if (raceResource.UnitIndexes.Items[slot] != -1)
                {
                    int unitIndex = raceResource.UnitIndexes.Items[slot];
                    if (Production.UnitProductions.IndexOf(unitIndex) == -1)
                    {
                        int unitIndexForResource = raceResource.UnitIndexes.Items[slot];
                        UnitResource? unitResource = Engine.GamePack.UnitResources[unitIndexForResource];
                        int unitLevel = UnitLevelToCityLevel(unitResource.Level);
                        if (unitLevel != -1 && unitLevel <= UpgradeLevel)
                        {
                            bool researched = unitLevel == 1 && !(raceResource.SpecialUnitIndexes.Count >= 4 && raceResource.UnitIndexes.Items[slot] == raceResource.SpecialUnitIndexes.Items[3]);
                            int unitIndexForAdd = raceResource.UnitIndexes.Items[slot];
                            Production.UnitProductions.Add(unitIndexForAdd, isResearched: researched);
                        }
                    }
                }
            }

            Production.UnitProductions.SortChildren<UnitProduction>(CompareCityProductions);
        }
    }

    // City.pas:2085
    public void SetName(string name)
    {
        Name = name;
        Update();
    }

    // City.pas:2091
    public void SetWallType(int wallType)
    {
        WallType = wallType;
        UpdateImages();
    }

    // City.pas:2206
    public void InitializeCombat(Battle combat, ArmyHexSprite army)
    {
        if (Player == PlayerId.Independent)
        {
            int enemiesIndependentRelation = GetEnemiesIndependentRelation(army.Army.Player);
            combat.CombatData.Players.GetPlayers(combat.CombatData.DefenderPlayer).IndependentRelation = enemiesIndependentRelation.TruncateToByte();
        }

        int hexLevel = army.HexLevel;
        int hexY = army.HexY;
        int hexX = army.HexX;
        combat.InitializeDefaultArmies(army.Army, hexX, hexY, mapLevel: hexLevel);
    }

    // City.pas:2234
    public int ObtainValue
    {
        get
        {
            int sizeForUpgrade = Size;
            int result = UpgradePrices[sizeForUpgrade - 1] * UpgradeLevel;
            if (WallType == (int)CombatWall.Wood)
            {
                int sizeForWood = Size;
                result += WoodWallPrices[sizeForWood - 1];
            }

            if (WallType == (int)CombatWall.Stone)
            {
                int sizeForWood = Size;
                int sizeForStone = Size;
                return result + WoodWallPrices[sizeForWood - 1] + StoneWallPrices[sizeForStone - 1];
            }

            return result;
        }
    }

    // City.pas:2241. The gems for which the city joins the player, and null when it does not join.
    public int? JoinAmount(PlayerId? player)
    {
        int? result = 0;
        ArmyHSList armies = new(null)
        {
            Holder = CreationHolder()
        };
        _ = ListArmies(armies);
        int i = armies.Count;
        if (i != 0)
        {
            bool canJoin = true;
            while (i != 0 && canJoin)
            {
                i -= 1;
                Army? army = armies[i].Army;
                TroopSelection selection = army.GetCanJoinUnits(player);
                canJoin = selection.IsAllOf(army);
                if (canJoin)
                {
                    result += army.JoinAmount(player, units: TroopSelection.All(army));
                }
            }

            if (canJoin)
            {
                result += TownJoinAmount(player);
            }
            else
            {
                result = null;
            }
        }
        else
        {
            Status playerRelation = Engine.StrategicMap.Races.GetRace(Race).GetPlayerRelation(player);
            result = playerRelation.IsWellDisposed ? 0 : null;
        }

        armies.Dispose();
        return result;
    }

    /// <summary>The part of the price for the town itself. A town without an army asks for nothing.</summary>
    internal int TownJoinAmount(PlayerId? player)
    {
        int quarterObtainValue = ObtainValue / 4;
        Status relation = Engine.StrategicMap.Races.GetRace(Race).GetPlayerRelation(player);
        return JoinPercentByStatus[(int)relation] * quarterObtainValue / 100;
    }

    // City.pas:2282
    public bool IncomingNegotiateRequest(NegotiateRequestEventLog request)
    {
        if (Player == PlayerId.Independent && !Mode.Contains(Modes.WarMode))
        {
            if (JoinAmount(request.Player) is { } amount)
            {
                request.Object = NegotiateObject.City;
                string name = GetName();
                request.Text = Format(AbilityRules.TranslateResourceString(Engine, text: s_cityJoinHeaderFormat), args: [name]);
                request.Gold = amount;
                if (request.Gold == 0)
                {
                    string cityFreeJoin = AbilityRules.TranslateResourceString(Engine, text: s_cityFreeJoinText);
                    request.JoinMessage.Text = cityFreeJoin;
                }
                else
                {
                    string message = Format(AbilityRules.TranslatePlural(Engine, text: s_cityTributeJoinFormat, count: request.Gold), args: [request.Gold.ToString(CultureInfo.InvariantCulture)]);
                    request.JoinMessage.Text = message;
                }

                return true;
            }
            else
            {
                return false;
            }
        }
        else
        {
            return false;
        }
    }

    // City.pas:2302
    public bool IncomingNegotiateOffer(NegotiateTokenEvent offer)
    {
        if (offer.Object == NegotiateObject.City)
        {
            int? amount = JoinAmount(offer.Player);
            if (offer.Offer == NegotiateTokenEvent.NegotiateOffer.OfferBribe && amount <= offer.Gold)
            {
                if (Engine.StrategicMap.Players[offer.Player].Gems >= offer.Gold)
                {
                    SetPlayer(offer.Player);
                    ArmyHSList armies = new(null)
                    {
                        Holder = CreationHolder()
                    };
                    _ = ListArmies(armies);
                    for (int i = 0, last = armies.Count - 1; i <= last; i++)
                    {
                        if (armies[i].Army.Player == PlayerId.Independent)
                        {
                            armies[i].Army.SetPlayer(offer.Player);
                        }
                    }

                    armies.Dispose();
                    LocationTextEventLog log = new(null, holder: CreationHolder()) { Player = Player };
                    string name = GetName();
                    log.Text = Format(AbilityRules.TranslateResourceString(Engine, text: s_overthrownFormat), args: [name]);
                    log.SetLocation(level: HexLevel, y: HexY, x: HexX);
                    EventLog.DistributeLocationEventLog(y: HexY, mapLevel: HexLevel, x: HexX, log: log, player: Player, execute: false);
                    offer.Accept();
                }
                else
                {
                    string notEnoughGold = AbilityRules.TranslateResourceString(Engine, text: GameText.NotEnoughGoldText);
                    Engine.StrategicMap.ShowMessage(notEnoughGold);
                }
            }
            else
            {
                offer.Reject();
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    // City.pas:2334
    public int GetEnemiesIndependentRelation(PlayerId? player)
    {
        UnitUserList units = new(null)
        {
            Holder = CreationHolder()
        };
        _ = ListUnits(units);
        for (int i = units.Count - 1; i >= 0; i--)
        {
            if (units[i].CanJoin(player))
            {
                _ = units.DeleteUnit(units[i]);
            }
        }

        // { Original uses the race index as the default relation. }
        int result = UnitList.UnitsToIndependentRelation(units, defaultRelation: Race);
        if (FindEngine()?.Hooks.LoadProbe is { } combatProbe)
        {
            List<string> defenders = [];
            for (int index = 0; index < units.Count; index++)
            {
                Troop defender = units[index];
                defenders.Add($"{defender.UnitId}:{RaceNumber.ToOriginal(defender.GetRace())}:{defender.GetAlignment()}");
            }

            combatProbe($"combat-relation day={Engine.StrategicMap.Day} cityRace={Race} attacker={PlayerIdExtensions.ToOriginal(player)} relation={result} defenders={string.Join(",", values: defenders)}");
        }

        units.Dispose();
        return result;
    }

    // City.pas:2345
    public int GetIndependentRelation()
    {
        UnitUserList units = new(null)
        {
            Holder = CreationHolder()
        };
        _ = ListUnits(units);
        // { Original uses the race index as the default relation. }
        int result = UnitList.UnitsToIndependentRelation(units, defaultRelation: Race);
        units.Dispose();
        return result;
    }

    // City.pas:2354
    // The strength that this city takes away from both sides of a battle field.
    private BattleFieldStrength GetBattleFieldStrength(in BattleFieldInfo info)
    {
        int friendlyStrength = 0;
        int enemyStrength = 0;
        if (info.Requests.Contains(BattleFieldInfoRequests.EffectiveStrength) && PlayerIdExtensions.ToOriginal(Player) > 0)
        {
            int strengthPenalty = 5_000;
            Status playerRelation = Engine.StrategicMap.Races.GetRace(Race).GetPlayerRelation(Player);
            if (playerRelation.IsIllDisposed)
            {
                strengthPenalty *= 2;
            }

            DiplomaticRelation relation = AbilityRules.DiplomaticRelation(info.Player, info.IndependentRelation, otherPlayer: Player, otherIndependentRelation: 0, engine: Engine);
            if (info.FriendlyRelations.Contains(relation.ToFlag()))
            {
                friendlyStrength -= strengthPenalty;
            }

            if (info.EnemyRelations.Contains(relation.ToFlag()))
            {
                enemyStrength -= strengthPenalty;
            }
        }

        return new BattleFieldStrength(FriendlyStrength: friendlyStrength, Strength: enemyStrength);
    }

    // City.pas:2367
    public void UpdateVisibleForSeatedPlayer()
    {
        bool visible = VisibleForPlayer(Engine.StrategicMap.SeatedPlayer);
        if (EnchantmentsVisible ^ visible)
        {
            EnchantmentsVisible = visible;
            if (Enchantments != CityEnchantmentIds.None)
            {
                Engine.StrategicMap.GlobalMagicControl.TriggerChangedEvent();
            }
        }
    }

    // City.pas:2503
    public LibraryImage? GetTopCityActionImage(ProductionOrder? order) => GetCityActionImage(order, row: 0, hasRace: Race != RandomRace, image: 40, undergroundImage: 43);

    // City.pas:2539
    public LibraryImage? GetMiddleCityActionImage(ProductionOrder? order) => GetCityActionImage(order, row: 1, hasRace: Race != RandomRace, image: 41, undergroundImage: 44);

    // City.pas:2575
    public LibraryImage? GetBottomCityActionImage(ProductionOrder? order) => GetCityActionImage(order, row: 2, hasRace: Race >= 0, image: 42, undergroundImage: 45);

    // Row 0 to 2 of the city's map image while Order runs: an image sequence of the city when the
    // order names one, else the race image (Image on the surface, UndergroundImage below it).
    private LibraryImage? GetCityActionImage(ProductionOrder? order, int row, bool hasRace, int image, int undergroundImage)
    {
        int? sequence = order?.CitySequence(this, row);
        return sequence is int index
            ? Resource.ImageSequenceList is not null && index != ProductionOrder.NoCityPicture
                ? Resource.ImageSequenceList.ItemOrNull(index)?.GetPreviewImage()
                : null
            : hasRace
                ? HexLevel == 0
                    ? Engine.GamePack.RaceResources.GetRaceResource(Race).ImageLibrary.GetSafe(image)
                    : Engine.GamePack.RaceResources.GetRaceResource(Race).ImageLibrary.GetSafe(undergroundImage)
                : null;
    }

    // City.pas:1806
    public void GenerateRebelUnits(UnitList units)
    {
        int saved = Engine.Random.Seed;
        Engine.Random.Seed = (HexX * 10) + Engine.StrategicMap.InitialRandomSeed + HexY;
        try
        {
            _ = RandomUnits.FillWithRandomUnits(Engine.GamePack.RaceResources.GetRaceResource(Race).UnitIndexes, units.Units, level: 2, budget: Size * 25, types: UnitTypes.Humanoid | UnitTypes.Creature);
        }
        finally
        {
            // The source restores the seed only after a fill that works (deviations.md section 274).
            Engine.Random.Seed = saved;
        }
    }

    private static readonly string s_averageText = "Average";
    private static readonly string s_cityBattleDrawnFormat = "Battle of %s drawn";
    private static readonly string s_cityBattleLostFormat = "Battle of %s lost";
    private static readonly string s_cityBattleWonFormat = "%s captured";
    private static readonly string s_cityFreeJoinText = "The city council eagerly vows its loyalty and awaits your orders.";
    private static readonly string s_cityJoinHeaderFormat = "A herald from %s:";
    private static readonly PluralText s_cityTributeJoinFormat = new("The city council offers its allegiance for %s pieces of gold.");

    internal static string MaxFortifyLevelReachedText { get; } = "Max. fortify level reached.";

    private static readonly string s_maxUpgradeLevelReachedText = "Max. upgrade level reached.";
    private static readonly string s_noNameSpecifiedText = "no name specified";
    private static readonly string s_noNameText = "Noname";
    private static readonly string s_occupationForcesFormat = "Occupation Forces: %s";
    private static readonly string s_raceRelationFormat = "Race Relation: %s";
    private static readonly string s_strongText = "Strong";
    private static readonly string s_terrainBonusFormat = "Terrain Bonus: %s";
    private static readonly string s_terrainPenaltyFormat = "Terrain Penalty: %s";
    private static readonly string s_upgradeLevelFormat = "Upgrade Level: %s";
    private static readonly string s_weakText = "Weak";
    private static readonly PluralText s_cropFieldsFormat = new("%s Crop Fields");
    private static readonly string s_overthrownFormat = "%s overthrown";

    internal static ImmutableArray<RaceTerrainInfo> RaceTerrain { get; } =
    [
        new() {
            Bonus = TerrainTypes.None,
            Penalty = TerrainTypes.None
        },
        new() {
            Bonus = TerrainTypes.Desert,
            Penalty = TerrainTypes.Snow | TerrainTypes.Ice | TerrainTypes.UndergroundIce
        },
        new() {
            Bonus = TerrainTypes.Water,
            Penalty = TerrainTypes.Desert | TerrainTypes.Wasteland
        },
        new() {
            Bonus = TerrainTypes.Snow | TerrainTypes.Ice | TerrainTypes.UndergroundIce,
            Penalty = TerrainTypes.Desert
        },
        new() {
            Bonus = TerrainTypes.Grass,
            Penalty = TerrainTypes.Wasteland
        },
        new() {
            Bonus = TerrainTypes.Grass,
            Penalty = TerrainTypes.Wasteland
        },
        new() {
            Bonus = TerrainTypes.Dirt,
            Penalty = TerrainTypes.None
        },
        new() {
            Bonus = TerrainTypes.None,
            Penalty = TerrainTypes.None
        },
        new() {
            Bonus = TerrainTypes.Dirt,
            Penalty = TerrainTypes.None
        },
        new() {
            Bonus = TerrainTypes.None,
            Penalty = TerrainTypes.None
        },
        new() {
            Bonus = TerrainTypes.Dirt,
            Penalty = TerrainTypes.None
        },
        new() {
            Bonus = TerrainTypes.Wasteland,
            Penalty = TerrainTypes.Grass
        }
    ];

    private static ReadOnlySpan<int> JoinPercentByStatus => [200, 175, 150, 125, 100];
    private static ReadOnlySpan<byte> UpgradePrices => [250, 250, 250, 250];
    private static ReadOnlySpan<byte> WoodWallPrices => [20, 40, 60, 80];
    private static ReadOnlySpan<byte> StoneWallPrices => [20, 40, 60, 80];

    private static bool RaceInCity(int race, PlayerId? player, StrategicMap strategicMap)
        => strategicMap.Players[player].Structures.OfType<City>().Any(city => !city.Building && city.Race == race);

    private static int UnitLevelToCityLevel(int level) => level;

    private int CompareCityProductions(UnitProduction leftProduction, UnitProduction rightProduction)
    {
        UnitProduction leftProductionForLevel = leftProduction;
        int leftKey;
        GamePack gamePack = leftProduction.Engine.GamePack;
        if (gamePack.UnitResources.GetUnitResourceOrNull(leftProductionForLevel.UnitIndex) is not null)
        {
            leftKey = gamePack.UnitResources[leftProductionForLevel.UnitIndex].Level * 2;
            if (Race != RandomRace && gamePack.RaceResources.GetRaceResource(Race).SpecialUnitIndexes.Count > 3 && gamePack.RaceResources.GetRaceResource(Race).SpecialUnitIndexes.Items[3] == leftProductionForLevel.UnitIndex)
            {
                leftKey++;
            }
        }
        else
        {
            leftKey = 0;
        }
        UnitProduction rightProductionForLevel = rightProduction;
        int rightKey;
        if (gamePack.UnitResources.GetUnitResourceOrNull(rightProductionForLevel.UnitIndex) is not null)
        {
            rightKey = gamePack.UnitResources[rightProductionForLevel.UnitIndex].Level * 2;
            if (Race != RandomRace && gamePack.RaceResources.GetRaceResource(Race).SpecialUnitIndexes.Count > 3 && gamePack.RaceResources.GetRaceResource(Race).SpecialUnitIndexes.Items[3] == rightProductionForLevel.UnitIndex)
            {
                rightKey++;
            }
        }
        else
        {
            rightKey = 0;
        }
        int comparison = leftKey - rightKey;
        if (comparison == 0)
        {
            comparison = leftProduction.UnitIndex - rightProduction.UnitIndex;
        }
        return comparison;
    }

    [Flags]
    public enum Modes : byte
    {
        None = 0,
        WarMode = 1 << 0,
        Razed = 1 << 1,
        TownQuake = 1 << 2,
        Anarchy = 1 << 3,
    }

    [Flags]
    public enum MoveOutOfCitySelections : byte
    {
        None = 0,
        SkipOwnPlayer = 1 << 0,
    }

    public enum CivilStatus : byte
    {
        Unruly = 0, Unrest = 1, Stable = 2, Content = 3, Cheerful = 4, Oppressed = 5, Slavery = 6
    }

    public enum DefendersGenerateMode : byte
    {
        None = 0, Random = 1, Weak = 2, Average = 3, Strong = 4
    }
}
