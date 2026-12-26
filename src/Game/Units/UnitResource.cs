// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

using Aow.Game.Catalog;
using Aow.Game.Draw;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

using Aow.Rtl;

using static Aow.Rtl.DelphiStrings;

namespace Aow.Game.Units;

// Name. Race. Champion. Nickname. unit statistics. Abilities[rank]. TransportCapacity.
// Description. ObtainValue. size. blood
public class UnitResource : TroopResource, IStableOrdered<CatalogKey>
{
    public new const int ClassId = 131_602;

    // UnitRes.PAS:73
    public UnitResource(CustomNode? owner) : base(owner)
    {
        Description = [];
        for (int rankOrdinal = (int)Unit.Rank.None; rankOrdinal <= (int)Unit.Rank.Gold; rankOrdinal++)
        {
            Unit.Rank rank = (Unit.Rank)rankOrdinal;
            UnitResourceAbilityOwner unitResourceAbilityOwner = new(null) { Holder = CreationHolder() };
            AbilityOwnerArray3 abilities = Abilities;
            abilities[(int)rank] = unitResourceAbilityOwner;
            Abilities = abilities;
        }

        Moves = 16;
        Hits = 5;
        Attack = 3;
        Defense = 3;
        Resistance = 3;
        Damage = 3;
        UnitSize = UnitSize.Medium;
        BloodType = BloodType.Red;
    }

    public int Race { get; set; }

    public bool Champion { get; internal set; }

    public string Name { get; private set; } = "";
    public string Nickname { get; private set; } = "";

    internal CatalogKey? AssignedStableKey { get; private set; }

    public CatalogKey StableKey
    {
        get
        {
            if (AssignedStableKey is not { } key)
            {
                if (Owner is UnitResourceList catalog)
                {
                    catalog.RefreshKeys();
                    key = AssignedStableKey!.Value;
                }
                else
                {
                    key = new(CatalogKey.BaseModId, Name: CatalogName.ForUnit(this));
                    AssignedStableKey = key;
                }
            }

            return key;
        }
    }

    internal void AssignStableKey(CatalogKey key) => AssignedStableKey ??= key;

    public Alignment Alignment { get; private set; }
    public int Attack { get; set; }
    public int Defense { get; private set; }
    public int Damage { get; private set; }
    public int Hits { get; private set; }
    public int Moves { get; private set; }
    public int Resistance { get; private set; }
    public int Level { get; set; }
    public UnitType UnitType { get; private set; }
    public UnitGender Gender { get; private set; }

    public AbilityOwnerArray3 Abilities { get; }

    private int _transportCapacity;

    public DelphiStringList Description { get; }

    public int ObtainValue { get; set; }
    public UnitSize UnitSize { get; private set; }
    public BloodType BloodType { get; private set; }

    // UnitRes.PAS:92
    public override void Dispose()
    {
        for (int rankOrdinal = (int)Unit.Rank.None; rankOrdinal <= (int)Unit.Rank.Gold; rankOrdinal++)
        {
            Unit.Rank rank = (Unit.Rank)rankOrdinal;
            Abilities[(int)rank].Dispose();
        }

        base.Dispose();
    }

    // UnitRes.PAS:156
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Name = persister.String("Name", value: Name);
        Nickname = persister.String("Nickname", value: Nickname);
        Alignment = persister.Enum("Alignment", value: Alignment);
        Race = persister.UnsignedByte(name: "Race", value: Race);
        Attack = persister.UnsignedByte(name: "Attack", value: Attack);
        Defense = persister.UnsignedByte(name: "Defense", value: Defense);
        Damage = persister.UnsignedByte(name: "Damage", value: Damage);
        Hits = persister.UnsignedByte(name: "Hits", value: Hits);
        Moves = persister.UnsignedByte(name: "Moves", value: Moves);
        Resistance = persister.UnsignedByte(name: "Resistance", value: Resistance);
        Level = persister.UnsignedByte(name: "Level", value: Level);
        // UnitRes.PAS:171 stores the byte with no range check. A value outside 1 to 4 is refused here.
        if (persister.Loading)
        {
            LevelCap.Require(field: "Level", value: Level, objectName: Name.Length > 0 ? Name : "UnitResource");
        }

        UnitType = persister.Enum("UnitType", value: UnitType);
        Champion = persister.RawBool("Champion", value: Champion);
        Gender = persister.Enum("Gender", value: Gender);
        _transportCapacity = persister.Byte("TransportCapacity", value: _transportCapacity.TruncateToByte());
        persister.Object("NoRankAbilities", objectValue: Abilities[(int)Unit.Rank.None]);
        persister.Lines(name: "Description", lines: Description);
        ObtainValue = persister.Int32("ObtainValue", value: ObtainValue);
        UnitSize = persister.Enum("UnitSize", value: UnitSize);
        BloodType = persister.Enum("BloodType", value: BloodType);
        persister.Object("SilverRankAbilities", objectValue: Abilities[(int)Unit.Rank.Silver]);
        persister.Object("GoldRankAbilities", objectValue: Abilities[(int)Unit.Rank.Gold]);
        // The translate stream's mode holds read, so the original validates the abilities there too.
        if (persister.Loading || persister.Translating())
        {
            for (int rankOrdinal = (int)Unit.Rank.None; rankOrdinal <= (int)Unit.Rank.Gold; rankOrdinal++)
            {
                Unit.Rank rank = (Unit.Rank)rankOrdinal;
                Abilities[(int)rank].ValidateOwnerTypeAbilities();
            }
        }
    }

    // UnitRes.PAS:130
    public override int ResourceUserClassId() => UnitHexSprite.ClassId;

    // UnitRes.PAS:134. The resource user class (131604) registers only UnitHexSprite, which the
    // factory builds. Another class fails. Null stays null.
    public override EngineObject? CreateResourceUser()
    {
        EngineObject? result = base.CreateResourceUser();
        if (result is not null)
        {
            // The resource user class registers only UnitHexSprite. Another class fails. Null stays
            // null and this write is skipped.
            ((UnitHexSprite)result).SetUnitGraphicsResourceIndex(UnitGraphicsResourceIndex);
        }

        return result;
    }

    // UnitRes.PAS:188
    public override bool DropUnit(int hexX, int hexY, int hexLevel)
    {
        StrategicMap strategicMap = GetEngine().StrategicMap;
        PlayerId? player = strategicMap.Status.Contains(HexSpriteMapStatuses.Editting)
            ? strategicMap.MapContainer.GetField(hexX, hexY, hexLevel).GetPlayer() ?? GetEngine().StrategicMap.EditorPlayer
            : null;

        Unit unit = new(null) { Holder = CreationHolder() };
        unit.SetUnitResource(this);
        bool result = unit.Place(hexX, hexY, L: hexLevel, player, mode: UnitPlaceModes.None) is not null;
        unit.EndCreationHold();
        return result;
    }

    // UnitRes.PAS:122
    public override int GetObtainValue() => ObtainValue;

    // UnitRes.PAS:102
    public MoveTypes GetMoveTypes() => Abilities[(int)Unit.Rank.None].GetAbilityMoveTypesAll();

    // UnitRes.PAS:111
    public int GetTransportCapacity()
    {
        int result = GetEngine().GamePack.AbilityControl[AbilityId.Transport].GetLevel(Abilities[(int)Unit.Rank.None]).TruncateToByte();
        return result < _transportCapacity ? _transportCapacity : result;
    }

    // UnitRes.PAS:118
    public int GetUpkeep() => CountDomain.FitByte(checked(Level + 1));

    // UnitRes.PAS:126
    public void SetDescription(DelphiStringCollection value) => Description.Assign(value);

    // UnitRes.PAS:141
    // The resource list owns every resource of the game set.
    public int UnitResourceIndex() => Owner!.FindChildIndex(this);

    // UnitRes.PAS:149
    public string GetUnitName()
    {
        string result = Name;
        return !IsEmpty(Nickname) ? $"{result} {Nickname}" : result;
    }
}
