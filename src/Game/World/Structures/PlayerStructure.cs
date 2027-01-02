// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.AI;
using Aow.Game.Combat;

using Aow.Game.Draw;

using Aow.Game.Events;

using Aow.Game.Magic.Abilities;

using Aow.Game.Session;

using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.World.Structures;

// player, turns owned (FProductionPriority), flag ID, victory-location bits, unfog range
public partial class PlayerStructure(CustomNode? owner) : Structure(owner), IFieldOwner, IFieldViewer, IPlayerListObserver
{
    // The flag image of a structure that shows no owner.
    internal const byte NoFlag = 63;

    // The flag image of an independent owner. That bit stays set on an independent city's later upgrade bands.
    internal const byte IndependentFlag = 32;

    // The race number sits in the bits below the independent bit. PlayerC.PAS:1935.
    internal const byte FlagRaceMask = IndependentFlag - 1;

    // Structur.PAS:2383. The scanner marks a location that the capture-locations victory counts.
    private const int CaptureLocationBit = 24;

    public new const int ClassId = 131_916;

    public override PlayerStructureResource Resource => GetResource<PlayerStructureResource>();

    public PlayerId? Player { get; set; } = PlayerId.Independent;
    public byte ProductionPriority { get; private set; }

    private byte _flagId;
    private readonly List<bool> _victoryLocations = [];

    public byte UnfogRange { get; protected set; }

    // Structur.PAS:2180
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Player = persister.OptionalPlayer(name: "Player", value: Player, width: IdWidth.UnsignedByte, fallback: 0);
        _ = persister.BitList(name: "VictoryLocations", list: _victoryLocations);
        ProductionPriority = persister.Narrow<byte>("ProductionPriority", persister.Byte("ProductionPriority", value: ProductionPriority));
    }

    // Structur.PAS:2331
    public virtual void PlayersChangedAfterChildren()
    {
        if (Engine.StrategicMap.Players.NumberOfPlayers < PlayerIdExtensions.ToOriginal(Player))
        {
            SetPlayer(PlayerId.Independent);
        }

        UpdateFlagId();
    }

    // Structur.PAS:2336
    public override void UpdateVisibilityAfterChildren()
    {
        base.UpdateVisibilityAfterChildren();
        UpdateExploration();
        UpdateUnfog();
    }

    // Structur.PAS:2188
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        pixelXSurface = pixelX - pixelXSurface;
        pixelYSurface = pixelY - pixelYSurface;
        if (_flagId != NoFlag && (!Engine.StrategicMap.FogEnabled || !Fogged))
        {
            // The engine holds the map that draws the structure.
            PlayerStructureResource playerStructureResource = Resource;
            if (playerStructureResource.FlagType <= 1)
            {
                Engine.GamePack.FlagControl.ShowFlag(playerStructureResource.FlagX + pixelXSurface, playerStructureResource.FlagY + pixelYSurface, frameOffset: playerStructureResource.Engine.HexSpriteMap!.Frame + pixelX, _flagId, lockedSurface);
            }
            else
            {
                playerStructureResource.FlagControl.ShowStructureFlag(playerStructureResource.FlagX + pixelXSurface, playerStructureResource.FlagY + pixelYSurface, frameOffset: playerStructureResource.Engine.HexSpriteMap!.Frame + pixelX, _flagId, lockedSurface);
            }
        }

        Resource.Show(pixelXSurface, pixelYSurface, lockedSurface, structure: this);
    }

    public override void AddScannerIcon(ScannerIconQuery query, MapFieldVisit visit)
    {
        if (visit.HexNumber == 0 && Resource.TerrainList.Terrain[visit.HexNumber].Value is not null)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            if (!strategicMap.FogEnabled || !Fogged)
            {
                if (PlayerIdExtensions.ToOriginal(Player) >= 0)
                {
                    if (PlayerIdExtensions.ToOriginal(Player) > 0)
                    {
                        Player? players = strategicMap.Players[Player];
                        query.Value += (RaceNumber.ToOriginal(players.PlayerRace) + 1) << ScannerRaceBit;
                    }
                    else
                    {
                        query.Value += ScannerIconQuery.IndependentCode << ScannerRaceBit;
                    }
                }
                else
                {
                    query.Value += ScannerIconQuery.NoRaceCode << ScannerRaceBit;
                }

                if (strategicMap.VictoryCondition == StrategicMapVictoryCondition.CaptureLocations && _victoryLocations.ItemOrDefault(PlayerIdExtensions.ToOriginal(strategicMap.SeatedPlayer), defaultValue: false))
                {
                    query.Value |= 1 << CaptureLocationBit;
                }
            }
            else
            {
                query.Value += ScannerIconQuery.NoRaceCode << ScannerRaceBit;
            }
        }
        else
        {
            base.AddScannerIcon(query, visit: visit);
        }
    }

    public virtual void PlayerChanged(int radius, MapFieldVisit visit)
    {
        if (Resource.TerrainList.Terrain[visit.HexNumber].Value is not null)
        {
            bool isSeen = PlayerIdExtensions.ToOriginal(Player) > 0;
            if (isSeen)
            {
                int visibilityRange = VisibilityRange();
                isSeen = radius <= visibilityRange;
            }

            if (isSeen)
            {
                int trueVisionRange = TrueVisionRange();
                Engine.StrategicMap.UpdatePlayerSeen(Player, visit.Field.HexX, visit.Field.HexY, mapLevel: visit.Field.HexLevel, sightRadius: radius, radius: trueVisionRange);
            }
        }
    }

    public virtual bool? SeesFor(PlayerId? player, int radius, MapFieldVisit visit)
    {
        if (PlayerIdExtensions.ToOriginal(Player) > 0)
        {
            PlayerId? targetPlayer = player.NormalizeOptional();
            if (PlayerIdExtensions.ToOriginal(Player) == PlayerIdExtensions.ToOriginal(targetPlayer) || Engine.StrategicMap.Players[Player].DiplomaticRelations.GetDiplomaticRelation(targetPlayer) == DiplomaticRelation.Alliance)
            {
                int visibilityRange = VisibilityRange();
                if (radius <= visibilityRange)
                {
                    return true;
                }
            }
        }

        return null;
    }

    public virtual bool? TrueSightFor(PlayerId? player, int radius, MapFieldVisit visit)
    {
        if (PlayerIdExtensions.ToOriginal(Player) > 0)
        {
            PlayerId? targetPlayer = player.NormalizeOptional();
            if (PlayerIdExtensions.ToOriginal(Player) == PlayerIdExtensions.ToOriginal(targetPlayer) || Engine.StrategicMap.Players[Player].DiplomaticRelations.GetDiplomaticRelation(targetPlayer) == DiplomaticRelation.Alliance)
            {
                int trueVisionRange = TrueVisionRange();
                if (radius <= trueVisionRange)
                {
                    return true;
                }
            }
        }

        return null;
    }

    public virtual void FinalizeCombat(Battle battle, MapFieldVisit visit)
    {
        if (Resource.TerrainList.Terrain[visit.HexNumber].Value is not null)
        {
            FinalizeCombat(battle);
        }
    }

    public virtual string? GetCombatResultText(Battle battle, MapFieldVisit visit)
            => Resource.TerrainList.Terrain[visit.HexNumber].Value is not null
                ? GetCombatEventText(battle)
                : null;

    public virtual int? GetWallType(MapField field, MapFieldVisit visit) => null;

    public virtual PlayerId? GetFieldPlayer(MapFieldVisit visit)
        => Resource.TerrainList.Terrain[visit.HexNumber].Value is not null && !IsRazed && Player.NormalizeOptional() is { } player
            ? player == PlayerId.Independent ? (Resource.Claimed ? PlayerId.Independent : null) : player
            : null;

    public virtual MoveAction GetMoveAction(PlayerId? player, MoveAction currentAction, MapFieldVisit visit)
        => Resource.TerrainList.Terrain[visit.HexNumber].Value is not null
            ? GetMoveAction(player.NormalizeOptional(), action: currentAction)
            : currentAction;

    public virtual PlayerId? GetPlayerSeen(MapFieldVisit visit, bool isSeenAlways)
        => Resource.TerrainList.Terrain[visit.HexNumber].Value is not null ? Player.NormalizeOptional() : null;

    public virtual ProductionControl? GetProductionControl(MapFieldVisit visit) => null;

    // Structur.PAS:2302
    public override HexSpriteMoveOnResult CanMoveOn(in HexSpriteMoveOnInfo info, HexSpriteMoveOnResult moveResult)
    {
        if (Resource.TerrainList.Terrain[info.HexNumber].Value is not null)
        {
            if (!IsRazed && Player is not null && ((MoveControl)info.Sender).Player != Player && info.MoveOverCode != 1)
            {
                return new HexSpriteMoveOnResult(MovePoints.Impassable, Done: true);
            }
        }

        return moveResult;
    }

    // Structur.PAS:2313
    public override int CanMoveOver(in HexSpriteSenderInfo info)
    {
        return Resource.TerrainList.Terrain[info.HexNumber].Value is not null && (!IsRazed || Building)
            ? Player == PlayerId.Independent ? ((MoveControl)info.Sender).Player == Player || !Resource.Claimed ? 1 : 0
                : ((MoveControl)info.Sender).Player == Player || Player is null ? 1 : 0
            : 1;
    }

    // Structur.PAS:2285
    public override void Activate()
    {
        base.Activate();
        UpdateFlagId();
        UpdateUnfog();
        RegisterVictoryLocations();
        if (Player is not null)
        {
            _ = Engine.StrategicMap.Players[Player].Structures.AddChild(this);
        }
    }

    // Structur.PAS:2294
    public override void Deactivate()
    {
        if (Player is not null)
        {
            _ = Engine.StrategicMap.Players[Player].Structures.RemoveChild(this);
        }

        UnregisterVictoryLocations();
        base.Deactivate();
        UpdateUnfog();
    }

    // Structur.PAS:2343
    public override void UpdateMapField(in HexSpriteMapFieldInfo info)
    {
        if (Resource.TerrainList.Terrain[info.HexNumber].Value is not null)
        {
            info.MapField.FieldFlags = info.MapField.FieldFlags | MapField.ViewerFlag | MapField.MoveOverFlag | MapField.MoveOnFlag | MapField.OwnerFlag | MapField.PlayerChangeListenerFlag | MapField.AITargetFlag;
        }
    }

    // Structur.PAS:2084
    public override void NewDay()
    {
        base.NewDay();
        if (Engine.StrategicMap.Day == 1 && PlayerIdExtensions.ToOriginal(Player) > 0)
        {
            UpdateExploration();
            UpdatePlayerSeen();
        }
    }

    // Structur.PAS:2078
    public override void NewTurn(PlayerId player)
    {
        base.NewTurn(player);
        if (player == Player && ProductionPriority != byte.MaxValue)
        {
            ProductionPriority = (byte)(ProductionPriority + 1);
        }
    }

    // Structur.PAS:2279
    public override void SeatedPlayerChanged()
    {
        base.SeatedPlayerChanged();
        UpdateUnfog();
    }

    // Structur.PAS:2168
    public override void ArmyPlaced(ArmyHexSprite placedArmySprite) => UpdatePlayer();

    // Structur.PAS:2171
    public override void ArmyChanged(ArmyHexSprite armyHexSprite) => UpdatePlayer();

    // Structur.PAS:2022
    public override void BuildingDone()
    {
        base.BuildingDone();
        _ = UpdatePlayer();
        UpdateExploration();
        UpdateUnfog();
    }

    // Structur.PAS:2035
    public override bool ExecuteRebuild(Troop troop)
    {
        bool result = base.ExecuteRebuild(troop);
        if (result)
        {
            SetPlayer(troop.Player);
        }

        return result;
    }

    // Structur.PAS:2041
    public override bool ExecuteBuild(Troop troop, int days)
    {
        bool result = base.ExecuteBuild(troop, days);
        if (result)
        {
            SetPlayer(troop.Player);
        }

        return result;
    }

    // Structur.PAS:2352
    public override AITargetData UpdateAITarget(in AITargetInfo info, AITargetData data)
    {
        if (IsRazed && !Building)
        {
            return data;
        }

        switch (info.Mode)
        {
            case AITargetMode.Attack:
                if (info.Player != Player && !IsRazed)
                {
                    if (Player == PlayerId.Independent || AbilityRules.ValidAttackRelation(info.Player, info.IndependentRelation, targetPlayer: Player, targetIndependentRelation: 0, engine: Engine))
                    {
                        int defaultAITargetPriority = DefaultAITargetPriority;
                        data = data with { Priority = defaultAITargetPriority };
                    }
                }

                break;
            case AITargetMode.Raid:
            case AITargetMode.Recruit:
            case AITargetMode.Produce:
            case AITargetMode.Hunt:
            case AITargetMode.Fortify:
            case AITargetMode.Defend:
            case AITargetMode.GuardArea:
            case AITargetMode.AttackArmies:
            default:
                break;
        }

        return data;
    }

    // Structur.PAS:2130
    public virtual void SetPlayer(PlayerId? player)
    {
        if (player != Player)
        {
            if (IsRazed && !Building)
            {
                return;
            }

            ProductionPriority = 0;
            if (Player is not null)
            {
                _ = Engine.StrategicMap.Players[Player].Structures.RemoveChild(this);
            }

            if (Engine.StrategicMap.Day > 0)
            {
                StructureCaptured(Player, player);
            }

            Player = player;
            UpdateUnfog();
            UpdatePlayerSeen();
            UpdateExploration();
            int hexNumberToRadius = HexGeometry.HexNumberToRadius(Resource.TerrainList.Count);
            int hexLevel = HexLevel;
            int hexY = HexY;
            int hexX = HexX;
            Engine.StrategicMap.ScannerIconsChangedRadius(hexX, hexY, hexLevel, radius: hexNumberToRadius);
            UpdateFlagId();
            FogChanged();
            Engine.StrategicMap.NotifyPlayerChanged(HexX, HexY, mapLevel: HexLevel);
            if (Player is not null)
            {
                _ = Engine.StrategicMap.Players[Player].Structures.AddChild(this);
            }

            if (PlayerIdExtensions.ToOriginal(Player) > 0 && Engine.StrategicMap.VictoryCondition == StrategicMapVictoryCondition.CaptureLocations)
            {
                for (int playerNumber = 1, last = Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
                {
                    if (_victoryLocations.ItemOrDefault(playerNumber, defaultValue: false))
                    {
                        if (playerNumber == PlayerIdExtensions.ToOriginal(Player) || (Engine.StrategicMap.AlliedVictory && Engine.StrategicMap.Players.GetDiplomaticRelation(Player, otherPlayer: PlayerId.FromOriginal((sbyte)playerNumber)) == DiplomaticRelation.Alliance))
                        {
                            Engine.StrategicMap.Players[playerNumber].CheckCaptureLocations();
                        }
                    }
                }
            }

            Update();
        }
    }

    // Structur.PAS:2174
    public virtual int GetIncome() => 0;

    // Structur.PAS:2177
    public virtual int GetPower() => 0;

    /// <summary>The power of this place each day for the player, when the player owns it and it works.</summary>
    public virtual int PowerFor(PlayerId player) => 0;

    /// <summary>The gold of this place each day for anybody who owns it and gives it no work, with so many crop fields.</summary>
    public virtual int PayWithoutWork(int cropCount) => 0;

    /// <summary>The income of a place that builds nothing: the trade adds a quarter.</summary>
    protected static int WithTrade(int income) => income + Round(income * 0.25);

    // Structur.PAS:2159
    public virtual void UpdateFlagId()
    {
        _flagId = !Status.Contains(MapObjectStatuses.EditMode)
            ? PlayerIdExtensions.ToOriginal(Player) > 0
                ? (byte)RaceNumber.ToOriginal(Engine.StrategicMap.Players[Player].PlayerRace)
                : Resource.Claimed ? IndependentFlag : NoFlag
            : NoFlag;
    }

    // Underground, or an owner above zero under an enemy Water Mastery.
    protected bool UndergroundOrEnemyWaterMastery() => HexLevel != 0
        || (PlayerIdExtensions.ToOriginal(Player) > 0
            && Engine.StrategicMap.Players[Player].MagicControl.EnemyEnchantments.Contains(PlayerEnchantmentTypes.WaterMastery));

    // Structur.PAS:2208
    public virtual int VisibilityRange()
    {
        int result;
        if (!Building)
        {
            result = 6;
            if (UndergroundOrEnemyWaterMastery())
            {
                return (result + 1) >>> 1;
            }
        }
        else
        {
            return 4;
        }

        return result;
    }

    /// <summary>Drops the remembered unfog radius. The fog plane stays as it is.</summary>
    public override void ForgetRememberedUnfog() => UnfogRange = 0;

    // Structur.PAS:2249
    public virtual void UpdateUnfog()
    {
        if (!Status.Contains(MapObjectStatuses.PlacedOnMap))
        {
            return;
        }

        int range = Status.Contains(MapObjectStatuses.Activated) && Player is not null && Engine.StrategicMap.SeatedPlayer is not null && (Engine.StrategicMap.SeatedPlayer == Player || Engine.StrategicMap.Players[Player].DiplomaticRelations.GetDiplomaticRelation(Engine.StrategicMap.SeatedPlayer) == DiplomaticRelation.Alliance)
            ? VisibilityRange()
            : 0;

        if (range != UnfogRange)
        {
            if (UnfogRange != 0)
            {
                for (int hexNumber = 0, last = Resource.TerrainList.Count - 1; hexNumber <= last; hexNumber++)
                {
                    if (Resource.TerrainList.Terrain[hexNumber].Value is not null)
                    {
                        (int x, int y) = HexGeometry.CenterHexNumberToHex(StoredHexX, StoredHexY, hexNumber: hexNumber);
                        _ = Engine.StrategicMap.FogArea(x, y, Owner.HexLevel, range: UnfogRange);
                    }
                }
            }

            UnfogRange = (byte)range;
            if (UnfogRange != 0)
            {
                for (int hexNumber = 0, last = Resource.TerrainList.Count - 1; hexNumber <= last; hexNumber++)
                {
                    if (Resource.TerrainList.Terrain[hexNumber].Value is not null)
                    {
                        (int x, int y) = HexGeometry.CenterHexNumberToHex(StoredHexX, StoredHexY, hexNumber: hexNumber);
                        _ = Engine.StrategicMap.UnFogArea(x, y, Owner.HexLevel, range: UnfogRange);
                    }
                }
            }
        }
    }

    // Structur.PAS:2233
    public virtual void UpdateExploration()
    {
        if (Status.Contains(MapObjectStatuses.PlacedOnMap) && PlayerIdExtensions.ToOriginal(Player) > 0)
        {
            for (int player = 1, last = Engine.StrategicMap.Players.Count - 1; player <= last; player++)
            {
                if (player == PlayerIdExtensions.ToOriginal(Player) || Engine.StrategicMap.Players[Player].DiplomaticRelations.GetDiplomaticRelation(PlayerId.FromOriginal((sbyte)player)) == DiplomaticRelation.Alliance)
                {
                    for (int hexNumber = 0, lastI = Resource.TerrainList.Count - 1; hexNumber <= lastI; hexNumber++)
                    {
                        if (Resource.TerrainList.Terrain[hexNumber].Value is not null)
                        {
                            (int x, int y) = HexGeometry.CenterHexNumberToHex(StoredHexX, StoredHexY, hexNumber: hexNumber);
                            int visibilityRange = VisibilityRange();
                            _ = Engine.StrategicMap.ExploreArea(x, y, Owner.HexLevel, player: PlayerId.FromOriginal((sbyte)player), range: visibilityRange);
                        }
                    }
                }
            }
        }
    }

    // Structur.PAS:2124
    public virtual void FinalizeCombat(Battle combat)
    {
        if (combat.CombatResult.IsWonByAttacker)
        {
            SetPlayer(combat.CombatData.Players.GetPlayers(combat.CombatData.AttackerPlayer).Player);
        }
    }

    // Structur.PAS:2115
    // Original leaves the result unchanged for a razed structure.
    public virtual string GetCombatEventText(Battle combat)
    {
        if (!IsRazed)
        {
            if (combat.CombatResult.IsWonByAttacker)
            {
                string editName = EditName();
                return AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.StructureCapturedFormat), arguments: [editName]);
            }
            else
            {
                return "";
            }
        }

        return "";
    }

    // Structur.PAS:2094
    public virtual void StructureCaptured(PlayerId? oldPlayer, PlayerId? newPlayer)
    {
        if (!IsRazed && !Building && oldPlayer == PlayerId.Independent && !Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting) && Status.Contains(MapObjectStatuses.Activated) && !Resource.Claimed)
        {
            LocationTextEventLog log = new(null, holder: CreationHolder()) { Player = newPlayer };
            string editName = EditName();
            log.Text = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.StructureCapturedFormat), arguments: [editName]);
            log.Location = new MapCoordinate(HexX, HexY, HexLevel);
            EventLog.DistributeLocationEventLog(y: HexY, mapLevel: HexLevel, x: HexX, log: log, player: Player, execute: false);
        }
    }

    // Structur.PAS:2363
    public virtual MoveAction GetMoveAction(PlayerId? player, MoveAction action)
    {
        return player != Player && !IsRazed && (Player != PlayerId.Independent || Resource.Claimed)
            ? MoveAction.Attack
            : action;
    }

    // Structur.PAS:2349
    public virtual int DefaultAITargetPriority => 10;

    // Structur.PAS:2047
    public virtual bool UpdatePlayer()
    {
        PlayerId? player = null;
        bool different = false;
        int count = TerrainCount;
        MapLevel level = Owner.Owner;
        HexNumberWalkData walk = new(StoredHexX, StoredHexY, radius: 0);
        while (walk.HexNumber < count && !different)
        {
            if (Resource.TerrainList.Terrain[walk.HexNumber].Value is not null && walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                ArmyHexSprite? army = level.GetField(walk.X, walk.Y).FindArmyHexSprite();
                if (army is not null)
                {
                    if (player is not null)
                    {
                        different = army.Army.Player != player;
                    }
                    else
                    {
                        player = army.Army.Player;
                    }
                }
            }

            walk.Advance();
        }

        if (player is not null)
        {
            if (different)
            {
                SetPlayer(null);
            }
            else
            {
                SetPlayer(player);
            }
        }

        return !different;
    }

    // Structur.PAS:1986
    public bool GetVictoryLocation(PlayerId player) => _victoryLocations.ItemOrDefault(player.Value, defaultValue: false);

    // Structur.PAS:1991
    public void SetVictoryLocation(PlayerId player, bool value)
    {
        if (_victoryLocations.ItemOrDefault(player.Value, defaultValue: false) != value)
        {
            _victoryLocations.SetGrowing(player.Value, value: value, fill: false);
            if (value)
            {
                Engine.StrategicMap.Players[player].RegisterVictoryLocation(this);
            }
            else
            {
                Engine.StrategicMap.Players[player].UnregisterVictoryLocation(this);
            }

            Update();
        }
    }

    // Structur.PAS:2002
    public void RegisterVictoryLocations()
    {
        for (int playerNumber = 1, last = _victoryLocations.Count - 1; playerNumber <= last; playerNumber++)
        {
            if (_victoryLocations.ItemOrDefault(playerNumber, defaultValue: false))
            {
                StrategicMap strategicMap = Engine.StrategicMap;
                if (strategicMap.Players.FindPlayer(playerNumber) is not null)
                {
                    strategicMap.Players[playerNumber].RegisterVictoryLocation(this);
                }
                else
                {
                    _victoryLocations.SetGrowing(playerNumber, value: false, fill: false);
                }
            }
        }
    }

    // Structur.PAS:2013
    public void UnregisterVictoryLocations()
    {
        for (int playerNumber = 1, last = _victoryLocations.Count - 1; playerNumber <= last; playerNumber++)
        {
            if (_victoryLocations.ItemOrDefault(playerNumber, defaultValue: false) && Engine.StrategicMap.Players.FindPlayer(playerNumber) is not null)
            {
                Engine.StrategicMap.Players[playerNumber].UnregisterVictoryLocation(this);
            }
        }
    }

    // Structur.PAS:2205
    public int TrueVisionRange() => 1;

    // Structur.PAS:2220
    public void UpdatePlayerSeen()
    {
        if (Status.Contains(MapObjectStatuses.PlacedOnMap) && PlayerIdExtensions.ToOriginal(Player) > 0)
        {
            for (int hexNumber = 0, last = Resource.TerrainList.Count - 1; hexNumber <= last; hexNumber++)
            {
                if (Resource.TerrainList.Terrain[hexNumber].Value is not null)
                {
                    (int x, int y) = HexGeometry.CenterHexNumberToHex(StoredHexX, StoredHexY, hexNumber: hexNumber);
                    int hexLevel = HexLevel;
                    int visibilityRange = VisibilityRange();
                    int trueVisionRange = TrueVisionRange();
                    Engine.StrategicMap.UpdatePlayerSeen(Player, x, y, mapLevel: hexLevel, sightRadius: visibilityRange, radius: trueVisionRange);
                }
            }
        }
    }
}
