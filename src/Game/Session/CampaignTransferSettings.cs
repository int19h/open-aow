// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Tree;

using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Saves;
using Aow.Game.Units;

using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Session;

// leader. heroes. items. units. research percentage. spells. research spell ID. research points
// left. selected heroes/items/units. gold/mana. spheres. points max. gold max. mana max. points
// left
public sealed class CampaignTransferSettings : EngineObject
{
    // Diplomacy.pas:1736
    public CampaignTransferSettings(CustomNode? owner) : base(owner)
    {
        Heroes = new HeroList(null) { Holder = CreationHolder() };
        Items = new ItemList(null) { Holder = CreationHolder() };
        Units = new UnitList(null) { Holder = CreationHolder() };
        _spells = [];
        _researchPercentage = PlayerMagicControl.DefaultResearchPercentage;
        SelectedHeroes = [];
        SelectedItems = [];
        SelectedUnits = [];
        SelectedSpheres = [];
    }

    public Leader? Leader { get; private set; }

    public HeroList Heroes { get; }
    // The list has no empty slot, so every index below the count holds an item.
    public ItemList Items { get; }
    public UnitList Units { get; }

    private int _researchPercentage;
    private readonly List<SpellId> _spells;

    // The stored default of _spells, 0 from the constructor. A load keeps a different one.
    private int _spellsDefault;
    private SpellId? _researchSpellId = null;
    private int _researchPointsLeft;

    public List<int> SelectedHeroes { get; }
    public List<int> SelectedItems { get; }
    public List<int> SelectedUnits { get; }

    private int _selectedTransferGold;
    private int _selectedTransferMana;

    // Diplomacy.pas:2024
    public int SelectedTransferGold
    {
        get => _selectedTransferGold;
        set
        {
            int max = _selectedTransferGold + TransferPointsLeft;
            if (max > TransferGoldMax)
            {
                max = TransferGoldMax;
            }

            if (value > max)
            {
                value = max;
            }

            TransferPointsLeft -= value - _selectedTransferGold;
            _selectedTransferGold = value;
        }
    }

    // Diplomacy.pas:2034
    public int SelectedTransferMana
    {
        get => _selectedTransferMana;
        set
        {
            int max = _selectedTransferMana + TransferPointsLeft;
            if (max > TransferManaMax)
            {
                max = TransferManaMax;
            }

            if (value > max)
            {
                value = max;
            }

            TransferPointsLeft -= value - _selectedTransferMana;
            _selectedTransferMana = value;
        }
    }

    public List<byte> SelectedSpheres { get; }
    public int TransferPointsMax { get; private set; }
    public int TransferGoldMax { get; private set; }
    public int TransferManaMax { get; private set; }
    public int TransferPointsLeft { get; private set; }

    // Diplomacy.pas:1750
    public override void Dispose()
    {
        Clear();
        Heroes.Dispose();
        Items.Dispose();
        Units.Dispose();
        // { Original bug: the three selected-index lists are never freed. }
        base.Dispose();
    }

    // Diplomacy.pas:1776
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        persister.Object("Heroes", persistable: Heroes);
        persister.Object("Items", persistable: Items);
        persister.Object("Units", persistable: Units);
        _spellsDefault = persister.IdList(name: "Spells", list: _spells, defaultValue: _spellsDefault);
        _researchSpellId = persister.OptionalId("ResearchSpellId", value: _researchSpellId, width: IdWidth.Int32, fallback: 0);
        _researchPointsLeft = persister.Int32("ResearchPointsLeft", value: _researchPointsLeft);
        _researchPercentage = persister.Int32("ResearchPercentage", value: _researchPercentage);
        if (persister.Loading)
        {
            for (int i = 0; i < Heroes.Count; i++)
            {
                Heroes[i].MarkScopeTemporary();
            }

            for (int i = 0; i < Units.Count; i++)
            {
                Units[i].MarkScopeTemporary();
            }

            Leader? leader = null;
            leader = persister.Created("Leader", persistable: leader);
            leader?.MarkScopeTemporary();
            SetLeader(leader);
        }
        else
        {
            Leader = persister.Created("Leader", persistable: Leader);
        }
    }

    // Diplomacy.pas:1762
    public override void Clear()
    {
        base.Clear();
        if (Leader is not null)
        {
            EndHeldLeader(Leader);
            Leader = null;
        }

        for (int i = Heroes.Count - 1; i >= 0; i--)
        {
            Hero hero = Heroes[i];
            if (hero.IsScopeTemporary)
            {
                _ = Heroes.DropChild(hero);
                hero.DiscardScope();
            }
        }

        Heroes.Clear();
        Items.Clear();
        Units.Clear();
        _spells.Clear();
    }

    // Diplomacy.pas:1797
    public void SetLeader(Leader? leader)
    {
        if (ReferenceEquals(leader, Leader))
        {
            return;
        }

        Leader? previous = Leader;
        leader?.ThrowIfDisposed();
        Leader = leader;
        if (previous is not null)
        {
            EndHeldLeader(previous);
        }
    }

    // A scope leader ends through DiscardScope. Any other leader ends here when no live holder
    // remains. An open operation pin defers the dispose until that pin releases.
    private static void EndHeldLeader(Leader leader)
    {
        if (leader.IsScopeTemporary)
        {
            leader.DiscardScope();
            return;
        }

        if (!leader.IsDisposed && !HeroList.HasLiveHolder(leader, listBeingCleared: null))
        {
            leader.RetireForLeavePlay();
        }
    }

    // Diplomacy.pas:1804
    public void GenerateTransferUnits(UnitUserList units)
    {
        Span<int> levelCounts = stackalloc int[4];
        Units.Clear();
        List<Troop> candidates = [];
        int maxUnits = 10;
        levelCounts[1 - 1] = 8;
        levelCounts[2 - 1] = 4;
        levelCounts[3 - 1] = 1;
        // Only a campaign transfers units.
        levelCounts[^1] = Engine.Campaign!.RaceHistory.Count > 2 ? 1 : 0;

        for (int level = levelCounts.Length; level >= 1; level--)
        {
            if (levelCounts[level - 1] != 0)
            {
                candidates.Clear();
                for (int i = 0, last = units.Count - 1; i <= last; i++)
                {
                    Troop? troop = units[i];
                    if (troop.UnitLevel == level && Units.IndexOf(troop) == -1)
                    {
                        candidates.Add(troop);
                    }
                }

                // { Original bug: the per-level quota is tested but never decremented. }
                while (levelCounts[level - 1] != 0 && candidates.Count != 0 && Units.Count != maxUnits)
                {
                    // The index is below the count.
                    int index = Engine.Random.Next(candidates.Count);
                    Troop abstractUnit = candidates[index]!;
                    _ = Units.AddUnit(abstractUnit);
                    candidates.RemoveAt(index);
                }
            }
        }
    }

    // Diplomacy.pas:1842
    public void Retrieve()
    {
        Clear();
        StrategicMap? strategicMap = FindEngine()?.StrategicMapOrNull;
        if (strategicMap is not null)
        {
            UnitUserList units = new(null)
            {
                Holder = CreationHolder()
            };
            // With no human player the read past the end gives player 0, as TByteList.Get does.
            PlayerId player = strategicMap.Players.HumanPlayers.ItemOrDefault(0, defaultValue: PlayerId.Independent);
            // A player without a leader takes none to the next map. The leader of that map then stays as he is.
            Leader = strategicMap.Players[player].Leader?.Copy<Leader>(Engine);
            TakeLeaderItems();
            Item? item;
            Item copyItem;
            for (int i = 0, last = Engine.StrategicMap.UnitControl.Count - 1; i <= last; i++)
            {
                Troop troop = Engine.StrategicMap.UnitControl[i];
                if (troop.Player == player && troop.UnitType != UnitType.Machine && (troop.MoveTypes & (MoveTypes.Walking | MoveTypes.Flying)) != MoveTypes.None && troop is not Magic.Abilities.Leader && !troop.GetAbilityEnabled(AbilityId.Summoned))
                {
                    if (troop is Hero)
                    {
                        Hero hero = troop.Copy<Hero>(Engine);
                        hero.MarkScopeTemporary();
                        hero.SetOwner(Heroes);
                        hero.RemoveEnchantments();
                        hero.RemoveHandicaps();
                        _ = hero.ExecuteCancelCasting();
                        for (int j = hero.Inventory.Items.Count - 1; j >= 0; j--)
                        {
                            item = hero.Inventory.Items.ItemOrNull(j);
                            if (item is not null)
                            {
                                copyItem = item.Copy<Item>(Engine);
                                copyItem.SetOwner(Items);
                                copyItem.ItemId = hero.UnitId;
                                copyItem.DisposeIfUnheld();
                            }
                        }

                        hero.Inventory.Clear();
                        for (int j = hero.HeroItems.Items.Count - 1; j >= 0; j--)
                        {
                            item = hero.HeroItems.Items.ItemOrNull(j);
                            if (item is not null)
                            {
                                copyItem = item.Copy<Item>(Engine);
                                copyItem.SetOwner(Items);
                                copyItem.ItemId = hero.UnitId;
                                copyItem.DisposeIfUnheld();
                            }
                        }

                        hero.HeroItems.Clear();
                    }
                    else
                    {
                        Troop newUnit = troop.Copy<Troop>(Engine);
                        newUnit.MarkScopeTemporary();
                        newUnit.RemoveEnchantments();
                        newUnit.RemoveHandicaps();
                        _ = units.AddUnit(newUnit);
                    }
                }
            }

            StrategicMap engineStrategicMap = Engine.StrategicMap;
            _researchPercentage = engineStrategicMap.Players[player].MagicControl.ResearchPercentage;
            Player? players = engineStrategicMap.Players[player];
            _spells.Clear();
            _spells.AddRange(players.MagicControl.Spells);
            // Assign copied the stored spell default with the items.
            _spellsDefault = players.MagicControl.SpellsDefault;
            _researchSpellId = engineStrategicMap.Players[player].MagicControl.ResearchSpellId;
            _researchPointsLeft = engineStrategicMap.Players[player].MagicControl.ResearchPointsLeft;
            Engine.SeedFromStrategicMap();
            GenerateTransferUnits(units);
            units.Dispose();
        }
    }

    private void TakeLeaderItems()
    {
        if (Leader is null)
        {
            return;
        }

        Leader.MarkScopeTemporary();
        Leader.RemoveEnchantments();
        Leader.RemoveHandicaps();
        _ = Leader.ExecuteCancelCasting();
        for (int j = Leader.Inventory.Items.Count - 1; j >= 0; j--)
        {
            Item? item = Leader.Inventory.Items.ItemOrNull(j);
            if (item is not null)
            {
                Item copyItem = item.Copy<Item>(Engine);
                copyItem.SetOwner(Items);
                copyItem.ItemId = Leader.UnitId;
                copyItem.DisposeIfUnheld();
            }
        }

        Leader.Inventory.Clear();
        for (int j = Leader.HeroItems.Items.Count - 1; j >= 0; j--)
        {
            Item? item = Leader.HeroItems.Items.ItemOrNull(j);
            if (item is not null)
            {
                Item copyItem = item.Copy<Item>(Engine);
                copyItem.SetOwner(Items);
                copyItem.ItemId = Leader.UnitId;
                copyItem.DisposeIfUnheld();
            }
        }

        Leader.HeroItems.Clear();
    }

    // Diplomacy.pas:1944
    public void ClearSelection()
    {
        SelectedHeroes.Clear();
        SelectedItems.Clear();
        SelectedUnits.Clear();
        TransferPointsLeft = TransferPointsMax;
        _selectedTransferMana = 0;
        _selectedTransferGold = 0;
        SelectedSpheres.Clear();
    }

    /// <summary>
    /// Heroes, then items, then units, each in list order. The window and
    /// <see cref="AutoSelect"/> both read this list.
    /// </summary>
    internal IReadOnlyList<CampaignTransferCandidate> Candidates
    {
        get
        {
            List<CampaignTransferCandidate> candidates = [];
            for (int i = 0; i < Heroes.Count; i++)
            {
                Hero hero = Heroes[i];
                candidates.Add(new CampaignTransferCandidate.HeroChoice(
                    hero,
                    price: hero.GetCampaignTransferPoints(),
                    index: i,
                    state: SelectedHeroes.IndexOf(i) == -1 ? CampaignTransferState.Available : CampaignTransferState.Selected));
            }

            for (int i = 0; i < Items.Count; i++)
            {
                Item item = Items[i];
                candidates.Add(new CampaignTransferCandidate.ItemChoice(
                    item,
                    price: item.CampaignTransferPoints,
                    index: i,
                    state: SelectedItems.IndexOf(i) == -1 ? CampaignTransferState.Available : CampaignTransferState.Selected));
            }

            for (int i = 0; i < Units.Count; i++)
            {
                Troop unit = Units[i];
                candidates.Add(new CampaignTransferCandidate.UnitChoice(
                    unit,
                    price: unit.GetCampaignTransferPoints(),
                    index: i,
                    state: SelectedUnits.IndexOf(i) == -1 ? CampaignTransferState.Available : CampaignTransferState.Selected));
            }

            return candidates;
        }
    }

    // Diplomacy.pas:1955
    public bool AddItem(int index)
        => (uint)index < (uint)Items.Count
            && AddKnown(SelectedItems, index, count: Items.Count, points: Items[index].CampaignTransferPoints);

    // Diplomacy.pas:1968
    public bool DeleteItem(int index)
        => DeleteIndexed(SelectedItems, index, price: () => Items[index].CampaignTransferPoints);

    // Diplomacy.pas:1978
    public bool AddHero(int index)
        => (uint)index < (uint)Heroes.Count
            && AddKnown(SelectedHeroes, index, count: Heroes.Count, points: Heroes[index].GetCampaignTransferPoints());

    // Diplomacy.pas:1991
    public bool DeleteHero(int index)
        => DeleteIndexed(SelectedHeroes, index, price: () => Heroes[index].GetCampaignTransferPoints());

    // Diplomacy.pas:2001
    public bool AddUnit(int index)
        => (uint)index < (uint)Units.Count
            && AddKnown(SelectedUnits, index, count: Units.Count, points: Units[index].GetCampaignTransferPoints());

    // Diplomacy.pas:2014
    public bool DeleteUnit(int index)
        => DeleteIndexed(SelectedUnits, index, price: () => Units[index].GetCampaignTransferPoints());

    internal bool Add(CampaignTransferCandidate candidate)
        => candidate switch
        {
            CampaignTransferCandidate.HeroChoice choice => AddKnown(SelectedHeroes, choice.Index, count: Heroes.Count, points: choice.Price),
            CampaignTransferCandidate.ItemChoice choice => AddKnown(SelectedItems, choice.Index, count: Items.Count, points: choice.Price),
            CampaignTransferCandidate.UnitChoice choice => AddKnown(SelectedUnits, choice.Index, count: Units.Count, points: choice.Price),
            _ => false,
        };

    internal bool Delete(CampaignTransferCandidate candidate)
        => candidate switch
        {
            CampaignTransferCandidate.HeroChoice choice => DeleteHero(choice.Index),
            CampaignTransferCandidate.ItemChoice choice => DeleteItem(choice.Index),
            CampaignTransferCandidate.UnitChoice choice => DeleteUnit(choice.Index),
            _ => false,
        };

    // The points are the one price read for this add. A candidate already holds that price.
    private bool AddKnown(List<int> selected, int index, int count, int points)
    {
        if (index >= 0 && index < count && selected.IndexOf(index) == -1 && points <= TransferPointsLeft)
        {
            TransferPointsLeft -= points;
            selected.Add(index);
            return true;
        }

        return false;
    }

    private bool DeleteIndexed(List<int> selected, int index, Func<int> price)
    {
        if (selected.Remove(index))
        {
            int points = price();
            TransferPointsLeft += points;
            return true;
        }

        return false;
    }

    // Diplomacy.pas:2044
    // A refused preview leaves the selection as it was and returns false. The caller shows the file.
    public (bool Selected, FileLogRecord? Record) SetupSelection(string fileName)
    {
        (StrategicMap? map, FileLogRecord? record) = Engine.CreatePreviewHsm<StrategicMap>(fileName, profile: GameProfile.WorldMap);
        if (map is null)
        {
            return (false, record);
        }

        ClearSelection();
        try
        {
            TransferPointsMax = map.CampaignSettings.TransferPointsMax;
            // Only a campaign selects what it transfers.
            if (Engine.Campaign!.DifficultyLevel == CampaignDifficultyLevel.Easy)
            {
                TransferPointsMax = Round(TransferPointsMax * 1.5);
            }

            if (Engine.Campaign!.DifficultyLevel == CampaignDifficultyLevel.Hard)
            {
                TransferPointsMax = Round(TransferPointsMax * 0.5);
            }

            TransferGoldMax = map.CampaignSettings.TransferGoldMax;
            TransferManaMax = map.CampaignSettings.TransferManaMax;
            TransferPointsLeft = TransferPointsMax;
            return (Selected: true, Record: null);
        }
        finally
        {
            // The original leaks this map on an exception (deviations.md section 109).
            map.Dispose();
        }
    }

    // Diplomacy.pas:2065
    // The shared list is heroes, then items, then units. Affordable ones that are still
    // available are sorted by price with the Delphi descending quicksort, and the first is taken.
    public void AutoSelect()
    {
        ClearSelection();
        List<CampaignTransferCandidate> affordable = [];
        bool done = false;
        while (!done)
        {
            affordable.Clear();
            foreach (CampaignTransferCandidate candidate in Candidates)
            {
                if (candidate.State == CampaignTransferState.Available && candidate.Price <= TransferPointsLeft)
                {
                    affordable.Add(candidate);
                }
            }

            affordable.SortDelphiDescending(key: static candidate => candidate.Price);
            if (affordable.Count != 0)
            {
                _ = Add(affordable[0]);
            }
            else
            {
                done = true;
            }
        }

        SelectedTransferGold = TransferPointsMax;
        SelectedTransferMana = TransferPointsMax;
    }

    // Diplomacy.pas:2109
    public void ExecuteSelection()
    {
        StrategicMap? strategicMap = FindEngine()?.StrategicMapOrNull;
        if (strategicMap is not null)
        {
            strategicMap.SynchronizeBegin();
            try
            {
                strategicMap.Players.Update();
                sbyte player = (sbyte)(strategicMap.Players.Count - 1);
                while (player > 1 && strategicMap.Players[player].PlayerType != PlayerType.Human)
                {
                    player = (sbyte)(player - 1);
                }

                // Only a campaign carries a selection to its next map.
                if (Engine.Campaign!.CompletedScenarios.Count != 0)
                {
                    strategicMap.Players[player].MagicControl.ResearchPercentage = _researchPercentage;
                }

                strategicMap.Players[player].MagicControl.ResearchSpellId = _researchSpellId;
                strategicMap.Players[player].MagicControl.ResearchPointsLeft = _researchPointsLeft;
                List<SpellId> spells = strategicMap.Players[player].MagicControl.Spells;
                spells.Clear();
                spells.AddRange(_spells);
                // Assign copied the stored spell default with the items.
                strategicMap.Players[player].MagicControl.SpellsDefault = _spellsDefault;
                strategicMap.Players[player].InitialGold += SelectedTransferGold;
                strategicMap.Players[player].MagicControl.ExternalMana += SelectedTransferMana;
                Leader? leader = strategicMap.Players[player].Leader;
                if (Leader is not null && leader is null)
                {
                    HostLog.Information(RtlHost.Logger, text: $"The next map has no leader for player {player}, so {Leader.GetName()} does not come along.");
                }

                // The company of a player without a leader arrives beside his first army.
                if (leader is null && strategicMap.Players[player].Armies.Count == 0)
                {
                    return;
                }

                MapCoordinate leaderLocation = leader?.Location ?? strategicMap.Players[player].Armies[0].Location;
                int x = leaderLocation.X;
                int y = leaderLocation.Y;
                int mapLevel = leaderLocation.MapLevel;
                Item? itemItem;
                if (Leader is not null && leader is not null)
                {
                    leader.Deactivate();
                    leader.Assign(Leader, engine: Engine);
                    leader.SetSpherePicksMax(checked(leader.SphereCount + SelectedSpheres.Count));
                    for (int i = 0, last = SelectedSpheres.Count - 1; i <= last; i++)
                    {
                        _ = leader.AddSphere((MagicSphere)SelectedSpheres[i]);
                    }

                    for (int j = SelectedItems.Count - 1; j >= 0; j--)
                    {
                        int itemIndex = SelectedItems[j];
                        itemItem = Items.ItemOrNull(itemIndex)!;
                        if (leader.UnitId == itemItem.ItemId)
                        {
                            itemItem = Items[itemIndex]!.Copy<Item>(Engine);
                            if (leader.AutoPlaceItem(itemItem))
                            {
                                SelectedItems.RemoveAt(j);
                            }

                            itemItem.DisposeIfUnheld();
                        }
                    }

                    leader.UnitId = -1;
                    leader.SetPlayer(PlayerId.FromOriginal(player));
                    leader.Activate();
                }

                for (int i = SelectedUnits.Count - 1; i >= 0; i--)
                {
                    int unitIndex = SelectedUnits[i];
                    Troop troop = Units[unitIndex].Copy<Troop>(Engine);
                    troop.UnitId = -1;
                    _ = troop.Place(x, y, mapLevel, player: PlayerId.FromOriginal(player), mode: UnitPlaceModes.ScanArea);
                    troop.EndCreationHold();
                }

                for (int i = SelectedHeroes.Count - 1; i >= 0; i--)
                {
                    int heroIndex = SelectedHeroes[i];
                    Hero hero = Heroes[heroIndex].Copy<Hero>(Engine);
                    for (int j = SelectedItems.Count - 1; j >= 0; j--)
                    {
                        int itemIndex = SelectedItems[j];
                        itemItem = Items.ItemOrNull(itemIndex)!;
                        if (hero.UnitId == itemItem.ItemId)
                        {
                            itemItem = Items[itemIndex]!.Copy<Item>(Engine);
                            if (hero.AutoPlaceItem(itemItem))
                            {
                                SelectedItems.RemoveAt(j);
                            }

                            itemItem.DisposeIfUnheld();
                        }
                    }

                    hero.UnitId = -1;
                    hero.Mode |= HeroModes.SkipLibraryUpdate;
                    try
                    {
                        _ = hero.Place(x, y, mapLevel, player: PlayerId.FromOriginal(player), mode: UnitPlaceModes.ScanArea);
                    }
                    finally
                    {
                        hero.Mode &= ~HeroModes.SkipLibraryUpdate;
                    }

                    hero.EndCreationHold();
                }

                for (int i = SelectedItems.Count - 1; i >= 0; i--)
                {
                    itemItem = Items[SelectedItems[i]]!.Copy<Item>(Engine);
                    Engine.StrategicMap.ItemControl.RegisterItem(itemItem);
                    if (!itemItem.IsDisposed)
                    {
                        _ = itemItem.PlaceOnMap(Engine.StrategicMap, (sbyte)x, (sbyte)y, (sbyte)mapLevel);
                    }

                    itemItem.DisposeIfUnheld();
                }
            }
            finally
            {
                // Failure closes the bracket as well (deviations.md section 111).
                strategicMap.SynchronizeEnd();
            }
        }
    }
}
