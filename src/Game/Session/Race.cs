// Translated from AoWE.pas.
using System.Collections.Immutable;
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Magic;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Session;

// { Interface declaration run owned by P1. }
// race, defaults, player relations, enabled
public sealed class Race(CustomNode? owner) : EngineObject(owner), IOwned<RaceList>, IOwnedSink<RaceList>, ITurnCycle
{
    internal const int HostileRelationValue = 10;
    internal const int WaryRelationValue = 30;
    internal const int NeutralRelationValue = 50;
    internal const int PoliteRelationValue = 70;
    internal const int FriendlyRelationValue = 90;
    private const int HostileRelationUpperBound = 20;
    private const int WaryRelationUpperBound = 40;
    private const int NeutralRelationUpperBound = 60;
    private const int PoliteRelationUpperBound = 80;

    // The race list the race belongs to. AcceptsOwner admits only a RaceList, so the cast never fails.
    public new RaceList Owner => GetOwner<RaceList>();

    protected sealed override bool AcceptsOwner(CustomNode owner) => owner is RaceList;

    void IOwnedSink<RaceList>.SetOwner(RaceList owner) => SetOwner(owner);

    public new const int ClassId = 131_586;

    public int RaceIndex { get; set; } = -1;

    public List<byte> DefaultRelations { get; } = [];

    /// <summary>
    /// The stored default of <see cref="DefaultRelations"/>, 0 from the constructor. A read past
    /// the end returns it, and a growing write fills the gap with it.
    /// </summary>
    public byte DefaultRelationsDefault { get; private set; }

    // TStatus values
    private readonly List<int> _playerRelations = [];

    // The stored default of _playerRelations, 0 from the constructor. A load keeps a different one.
    private int _playerRelationsDefault;

    public bool Enabled { get; set; }

    // Ability.PAS:343
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        RaceIndex = persister.UnsignedByte(name: "RaceIndex", value: RaceIndex);
        _playerRelationsDefault = persister.Int32List(name: "PlayerRelations", list: _playerRelations, defaultValue: _playerRelationsDefault);
        if (persister.Loading)
        {
            // { Original leaves this local uninitialized if property 4 is absent. }
            bool enabled = default;
            enabled = persister.Boolean("Enabled", value: enabled);
            SetEnabled(enabled);
        }
        else
        {
            Enabled = persister.Boolean("Enabled", value: Enabled);
        }

        DefaultRelationsDefault = persister.ByteList(name: "DefaultRelations", list: DefaultRelations, defaultValue: DefaultRelationsDefault);
        // The translate stream's mode holds read, so the original ReadWrite resets the default
        // relations there too.
        if ((persister.Loading || persister.Translating()) && DefaultRelations.Count == 0)
        {
            ResetDefaultRaceRelations();
        }
    }

    // Ability.PAS:361
    public void StartDayAfterChildren() => NewDay();

    // Ability.PAS:229
    public int GetRelationValue(int? raceIndex)
    {
        PlayerId? player = Engine.StrategicMap.Players.RaceToPlayer(raceIndex);
        // A player without a stored relation reads the stored default, as TIntegerList.Get does.
        // A race outside the relation row (no row when the race index is outside 0 to 11) reads the stored default, as TByteList.Get does.
        int result = player is not { } racePlayer ? StatusToStatusValue((Status)DefaultRelations.ItemOrDefault(RaceNumber.ToOriginal(raceIndex), defaultValue: DefaultRelationsDefault)) : _playerRelations.ItemOrDefault(racePlayer.Value - 1, defaultValue: _playerRelationsDefault);

        return result + Owner.RelationOffset;
    }

    // Ability.PAS:239
    public Status GetRelation(int? raceIndex)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        PlayerId? player = strategicMap.Players.RaceToPlayer(raceIndex);
        // A player without a stored relation reads the stored default, as TIntegerList.Get does.
        // A race outside the relation row (no row when the race index is outside 0 to 11) reads the stored default, as TByteList.Get does.
        return player is not { } racePlayer
            ? StatusValueToStatus(StatusToStatusValue((Status)DefaultRelations.ItemOrDefault(RaceNumber.ToOriginal(raceIndex), defaultValue: DefaultRelationsDefault)) + strategicMap.Races.RelationOffset)
            : StatusValueToStatus(_playerRelations.ItemOrDefault(racePlayer.Value - 1, defaultValue: _playerRelationsDefault) + strategicMap.Races.RelationOffset);
    }

    // Ability.PAS:249
    public void SetPlayerRelationValue(PlayerId? player, int relationValue)
    {
        if (PlayerIdExtensions.ToOriginal(player) > 0)
        {
            // { Original dereferences AoWHSMap before its nil check, so the check never skips. }
            StrategicMap strategicMap = Engine.StrategicMap;
            // The first relation set for a player grows the list, and the gap takes the stored default.
            _playerRelations.SetGrowing(PlayerIdExtensions.ToOriginal(player) - 1, value: relationValue - strategicMap.Races.RelationOffset, fill: _playerRelationsDefault);
            strategicMap.TriggerRelationsChanged();
        }
    }

    // Ability.PAS:259. A player without a stored relation reads the stored default, as TIntegerList.Get does.
    public int GetPlayerRelationValue(PlayerId? player) => PlayerIdExtensions.ToOriginal(player) > 0 ? _playerRelations.ItemOrDefault(PlayerIdExtensions.ToOriginal(player) - 1, defaultValue: _playerRelationsDefault) + Engine.StrategicMap.Races.RelationOffset : NeutralRelationValue;

    // Ability.PAS:265. A player without a stored relation reads the stored default, as TIntegerList.Get does.
    public Status GetPlayerRelation(PlayerId? player) => PlayerIdExtensions.ToOriginal(player) > 0 ? StatusValueToStatus(_playerRelations.ItemOrDefault(PlayerIdExtensions.ToOriginal(player) - 1, defaultValue: _playerRelationsDefault) + Engine.StrategicMap.Races.RelationOffset) : Status.Neutral;

    // Ability.PAS:271
    public void NewDay()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Day != 1)
        {
            if ((strategicMap.GlobalMagicControl.ActiveEnchantments & (GlobalEnchantmentTypes.Hatred | GlobalEnchantmentTypes.Harmony)) == GlobalEnchantmentTypes.None)
            {
                for (int i = 0, last = _playerRelations.Count - 1; i <= last; i++)
                {
                    Player player = strategicMap.Players[i + 1];
                    // A player race outside the relation row (no race, or no row) reads the stored default, as TByteList.Get does.
                    int defaultRelationValue = StatusToStatusValue((Status)DefaultRelations.ItemOrDefault(RaceNumber.ToOriginal(player.PlayerRace), defaultValue: DefaultRelationsDefault));
                    if (_playerRelations[i] > defaultRelationValue)
                    {
                        int relationValue = _playerRelations[i];
                        _playerRelations[i] = relationValue - 1;
                        if (_playerRelations[i] < defaultRelationValue)
                        {
                            _playerRelations[i] = defaultRelationValue;
                        }
                    }

                    if (_playerRelations[i] < defaultRelationValue)
                    {
                        int relationValue = _playerRelations[i];
                        _playerRelations[i] = relationValue + 1;
                        if (_playerRelations[i] > defaultRelationValue)
                        {
                            _playerRelations[i] = defaultRelationValue;
                        }
                    }
                }
            }
        }
        else
        {
            ResetPlayerRelations();
        }
    }

    // Ability.PAS:298
    public Status GetDefaultRaceRelation(int? race) => race is >= 0 and int raceIndex && raceIndex < DefaultRelations.Count ? (Status)DefaultRelations[raceIndex] : Status.Neutral;

    // Ability.PAS:308
    public void ResetDefaultRaceRelations()
    {
        DefaultRelations.Clear();
        if (RaceIndex is >= 0 and < RaceNumber.Independents)
        {
            for (int i = 0; i < RaceNumber.Independents; i++)
            {
                DefaultRelations.Add(((int)s_defaultRaceRelations[RaceIndex][i]).TruncateToByte());
            }
        }
    }

    // Ability.PAS:317
    public void ResetPlayerRelations()
    {
        _playerRelations.Clear();
        StrategicMap strategicMap = Engine.StrategicMap;
        for (int i = 1, last = strategicMap.Players.Count - 1; i <= last; i++)
        {
            Player player = strategicMap.Players[i];
            // A player race outside the relation row (no race, or no row) reads the stored default, as TByteList.Get does.
            int relationValue = StatusToStatusValue((Status)DefaultRelations.ItemOrDefault(RaceNumber.ToOriginal(player.PlayerRace), defaultValue: DefaultRelationsDefault));
            _playerRelations.Add(relationValue);
        }
    }

    // Ability.PAS:332
    public void SetEnabled(bool enabled)
    {
        if (enabled != Enabled && Engine.GamePack.RaceResources.FindRaceResource(RaceIndex) is not null)
        {
            Enabled = enabled;
        }
    }

    private static readonly ImmutableArray<ImmutableArray<Status>> s_defaultRaceRelations = [[Status.Friendly, Status.Polite, Status.Polite, Status.Polite, Status.Neutral, Status.Neutral, Status.Neutral, Status.Polite, Status.Neutral, Status.Neutral, Status.Neutral, Status.Wary], [Status.Polite, Status.Friendly, Status.Polite, Status.Neutral, Status.Neutral, Status.Neutral, Status.Neutral, Status.Wary, Status.Neutral, Status.Neutral, Status.Neutral, Status.Wary], [Status.Polite, Status.Polite, Status.Friendly, Status.Polite, Status.Neutral, Status.Neutral, Status.Neutral, Status.Wary, Status.Neutral, Status.Neutral, Status.Neutral, Status.Wary], [Status.Polite, Status.Neutral, Status.Polite, Status.Friendly, Status.Neutral, Status.Neutral, Status.Neutral, Status.Wary, Status.Neutral, Status.Neutral, Status.Neutral, Status.Wary], [Status.Neutral, Status.Neutral, Status.Neutral, Status.Neutral, Status.Friendly, Status.Friendly, Status.Polite, Status.Friendly, Status.Hostile, Status.Hostile, Status.Hostile, Status.Hostile], [Status.Neutral, Status.Neutral, Status.Neutral, Status.Neutral, Status.Friendly, Status.Friendly, Status.Friendly, Status.Polite, Status.Hostile, Status.Hostile, Status.Hostile, Status.Hostile], [Status.Neutral, Status.Neutral, Status.Neutral, Status.Neutral, Status.Polite, Status.Friendly, Status.Friendly, Status.Friendly, Status.Hostile, Status.Hostile, Status.Hostile, Status.Hostile], [Status.Polite, Status.Wary, Status.Wary, Status.Wary, Status.Friendly, Status.Polite, Status.Friendly, Status.Friendly, Status.Hostile, Status.Hostile, Status.Hostile, Status.Hostile], [Status.Neutral, Status.Neutral, Status.Neutral, Status.Neutral, Status.Hostile, Status.Hostile, Status.Hostile, Status.Hostile, Status.Friendly, Status.Friendly, Status.Polite, Status.Polite], [Status.Neutral, Status.Neutral, Status.Neutral, Status.Neutral, Status.Hostile, Status.Hostile, Status.Hostile, Status.Hostile, Status.Friendly, Status.Friendly, Status.Friendly, Status.Polite], [Status.Neutral, Status.Neutral, Status.Neutral, Status.Neutral, Status.Hostile, Status.Hostile, Status.Hostile, Status.Hostile, Status.Polite, Status.Friendly, Status.Friendly, Status.Polite], [Status.Wary, Status.Wary, Status.Wary, Status.Wary, Status.Hostile, Status.Hostile, Status.Hostile, Status.Hostile, Status.Polite, Status.Polite, Status.Polite, Status.Friendly]];

    private static int StatusToStatusValue(Status status)
    {
        switch (status)
        {
            case Status.Hostile:
                return HostileRelationValue;
            case Status.Wary:
                return WaryRelationValue;
            case Status.Neutral:
                return NeutralRelationValue;
            case Status.Polite:
                return PoliteRelationValue;
            case Status.Friendly:
                return FriendlyRelationValue;
            default:
                _ = new ArgumentException("Invalid TStatus Value");
                break;
        }

        return NeutralRelationValue;
    }

    // 21 to 40 are wary, 41 to 60 neutral, 61 to 80 polite. The sides are hostile and friendly.
    internal static Status StatusValueToStatus(int statusValue) => statusValue switch
    {
        <= HostileRelationUpperBound => Status.Hostile,
        <= WaryRelationUpperBound => Status.Wary,
        <= NeutralRelationUpperBound => Status.Neutral,
        <= PoliteRelationUpperBound => Status.Polite,
        _ => Status.Friendly,
    };
}
