// Translated from AoWE.pas.
using Aow.Engine;

using Aow.Engine.Nodes;

using Aow.Formats.Tree;

using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Units;

// UnitConcealment. ConcealedForPlayers. MoraleValues
public sealed class ArmyView(CustomNode? owner) : Army(owner)
{
    public new const int ClassId = 131_609;

    public SortedSet<PlayerId>[] UnitConcealment { get; } = [[], [], [], [], [], [], [], []];

    public SortedSet<PlayerId> ConcealedForPlayers { get; } = [];

    public int[] MoraleValues { get; } = new int[8];

    // Army.PAS:122
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        // Army.PAS:125. Each unit slot is a word, bit (player - 1). The army mask is the same word,
        // and a wider tree value keeps the bits past that word.
        ushort[] unitMasks = new ushort[UnitConcealment.Length];
        for (int i = 0; i < unitMasks.Length; i++)
        {
            unitMasks[i] = (ushort)PlayerSets.Mask(UnitConcealment[i], bitCount: 16);
        }

        persister.UInt16Array(name: "UnitConcealment", values: unitMasks);
        if (persister.Loading)
        {
            for (int i = 0; i < unitMasks.Length; i++)
            {
                PlayerSets.Fill(UnitConcealment[i], mask: unitMasks[i], bitCount: 16);
            }
        }

        int concealed = PlayerSets.Mask(ConcealedForPlayers, bitCount: 32);
        concealed = persister.UInt16("ConcealedForPlayers", value: concealed, allowNaturalWidth: true);
        if (persister.Loading)
        {
            PlayerSets.Fill(ConcealedForPlayers, mask: concealed, bitCount: 32);
        }

        persister.Int32Array(name: "MoraleValues", values: MoraleValues);
    }

    // Army.PAS:130
    public override void MainPersist(IPersister persister)
    {
        base.MainPersist(persister);
        // The translate stream's mode holds read, so the original sets the morale there too.
        if (!persister.Loading && !persister.Translating())
        {
            return;
        }

        for (int i = 0; i < Units.Count; i++)
        {
            Units[i].MoraleValue = persister.Narrow<sbyte>($"MoraleValues[{i}]", MoraleValues[i]);
        }
    }

    // Army.PAS:138
    public override MapCoordinate GetLocation() => Location;

    // Army.PAS:89
    public override bool GetUnitConcealedForPlayer(int index, PlayerId? player)
        => PlayerSets.Contains(UnitConcealment[index], player);

    // Army.PAS:78
    public override bool GetConcealedForPlayer(PlayerId? player)
        => PlayerSets.Contains(ConcealedForPlayers, player);

    // Army.PAS:100
    public void Setup(Army army, int selection) => Setup(army, units: ArmySelectionMask.Read(army.Units, selection));

    public void Setup(Army army, TroopSelection units)
    {
        AssignSettings(army);
        Location = new MapCoordinate(army.Location.X, army.Location.Y, army.Location.MapLevel);
        foreach (Troop sourceUnit in units)
        {
            Troop troop = sourceUnit.Copy<Troop>(Engine);
            troop.SetOwner(this);
            troop.EndCreationHold();
            int sourceIndex = army.Units.IndexOf(sourceUnit);
            int count = Units.Count;
            MoraleValues[count - 1] = sourceUnit.MoraleValue;
            for (int player = 1, lastPlayer = Engine.StrategicMap.Players.Count - 1; player <= lastPlayer; player++)
            {
                SetUnitConcealedForPlayer(value: army.GetUnitConcealedForPlayer(sourceIndex, player: PlayerId.FromOriginal((sbyte)player)), index: Units.Count - 1, player: PlayerId.FromOriginal((sbyte)player));
            }
        }
    }

    // Army.PAS:92. A player outside the word has no bit.
    public void SetUnitConcealedForPlayer(int index, PlayerId? player, bool value)
        => PlayerSets.Store(UnitConcealment[index], player, included: value, bitCount: 16);
}
