// Translated from AoWE.pas.
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.AI.Groups;
using Aow.Game.Catalog;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Graphics;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiAssert;
using static Aow.Rtl.DelphiStrings;

namespace Aow.Game.Magic.Abilities;

// UpgradePending. HeroResource. HeroResourceIndex. Experience. _usedSkillPoints. DeathDay.
// DeathPlayer. Level. HeroStatus. HeroName. Nickname. Race. Gender. unit statistics.
// CastSpellInstantly. MovePoints. HitPoints. PowerSource. CastingPoints. CastingManaValue.
// CastingProgress. LibraryId. LibraryName. Registered
public partial class Hero : Troop, IPlayerListObserver, IEditorDropTarget
{
    public new const int ClassId = 131_632;

    // Hero.PAS GetLevelMax. The highest level a hero reaches. LevelMax starts here.
    internal const int LevelMaximum = 30;

    // Hero.PAS:931. Gold for each level, plus a base.
    private const int UpkeepPerLevel = 2;
    private const int UpkeepBase = 5;

    // Hero.PAS:1442. Attack, defense, damage and resistance share this ceiling.

    // Hero.PAS:1506 and Hero.PAS:1513.
    private const int HitMaximum = 30;
    internal const int MoveMaximum = 50;

    // Hero.PAS:1518. A leader adds a base of its own on top of this, Hero.PAS:2888.
    internal const int PowerPerSpellcastingLevel = 5;
    private const int CastingPointsPerSpellcastingLevel = 10;

    // Hero.PAS:727.
    private const int ObtainValuePerLevel = 50;
    private const int ObtainValueBase = 75;

    // Hero.PAS:754. Attack, defense, resistance and hits share the first cost.
    // The damage cost and the points a level grants are different tens.
    internal const int BasicStatPointCost = 5;
    internal const int DamagePointCost = 10;
    internal const int MoveStatPointCost = 2;

    // Hero.PAS:1009. Dropping a level spends the points that level granted.
    private const int SkillPointsPerLevel = 10;
    private const int SkillPointsBase = 15;

    // Hero.PAS:1045. Levels in one band share a row of the experience table.
    private const int ExperienceBandLevels = 5;

    // Hero.PAS:1246. A ready spellcasting upgrade outweighs every other choice.
    private const int SpellCastingReadyWeight = 9_999;
    private const int SpellCastingSavingWeight = 100;

    // Hero.PAS:1283. Extra daily experience for the harder computer players.
    private const int Cpu2DailyExperienceBonus = 1;
    private const int Cpu3DailyExperienceBonus = 2;
    private const int Cpu4DailyExperienceBonus = 3;
    private const int Cpu5DailyExperienceBonus = 4;

    // Hero.PAS:807. The join roll spreads heroes by this many seeds.
    private const int JoinSeedUnitStride = 16;

    // Hero.PAS:776. A resurrected hero waits this many days before rejoining the player who lost them.
    private const int ResurrectedRejoinDelayDays = 2;

    public int FaceIndex { get; set; }

    // SetHeroResourceIndex or the load sets it before the hero is read. A reader that runs for a
    // hero without one asks HeroResourceOrNull.
    [AllowNull]
    public HeroResource HeroResource { get; set; }
    public HeroResource? HeroResourceOrNull => HeroResource;

    public int HeroResourceIndex { get; set; }
    public int Experience { get; set; }
    public int Level { get; private set; }

    private int _usedSkillPoints;

    public bool UpgradePending { get; set; }
    public HeroStatuses HeroStatus { get; private set; }

    private int _deathDay;
    private PlayerId? _deathPlayer = PlayerId.Independent;

    public HeroModes Mode { get; set; }

    public string HeroName { get; set; } = "";

    private string _nickname = "";

    public int? Race { get; private set; } = 0;

    private UnitGender _gender;

    public int UnitAttack { get; set; }
    public int UnitDefense { get; private set; }
    public int UnitDamage { get; private set; }
    public int UnitHits { get; private set; }
    public int UnitMoves { get; private set; }
    public int UnitResistance { get; private set; }

    public HeroItems HeroItems { get; }
    public HeroInventory Inventory { get; }

    private bool _castSpellInstantly;
    private int _movePoints;

    public int HitPoints { get; set; }

    public HeroPowerSource PowerSource { get; }

    private int _castingPoints;

    public override int CastingPoints => _castingPoints;

    private SpellId? _castingSpellId = null;

    public override SpellId? CastingSpellId => _castingSpellId;

    public int CastingManaValue { get; private set; }
    public int CastingProgress { get; private set; }
    // Null in a hero that comes from no library. It is 0 while the base constructor runs, so a library that takes
    // the hero there draws a number for it. The constructor then stores null.
    public LibraryId? LibraryId { get; set; } = new(0);
    public string LibraryName { get; set; } = "";

    /// <summary>The base or library-qualified hero key, or null when the hero has no library.</summary>
    public CatalogKey? LibraryKindKey
    {
        get
        {
            HeroLibrary? ownerLibrary = Owner as HeroLibrary;
            bool systemHero = ownerLibrary is not null
                ? ReferenceEquals(ownerLibrary, Engine.GamePack.HeroLibraries.SystemLibrary)
                : LibraryName is "" or "SystemLibrary";
            string libraryName = ownerLibrary is not null ? ownerLibrary.LibraryName : LibraryName;
            // The hero that sits in a library is that library's template. Its stored LibraryName can name another library.
            Hero? template = ownerLibrary is not null
                ? this
                : Engine.GamePack.HeroLibraries.FindHero(LibraryName, libraryId: LibraryId);
            return CatalogName.ForLibraryEntry(CatalogMaps.HeroLibrary, libraryId: LibraryId, systemLibrary: systemHero,
                modId: libraryName, derivedName: CatalogName.ForLibraryHero(template ?? this));
        }
    }

    public bool Registered { get; set; }

    // Hero.PAS:631
    public override void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        if (Registered && FindEngine()?.StrategicMapOrNull is not null)
        {
            Engine.StrategicMap.HeroControl.UnregisterHero(this);
        }

        base.Dispose();
        HeroItems.Dispose();
        Inventory.Dispose();
        PowerSource.Dispose();
    }

    // Hero.PAS:683
    public override void SetOwner(CustomNode? owner)
    {
        ThrowIfDisposed();
        if (owner is not null)
        {
            ThrowIfRetired();
        }

        using (PinOperation())
        {
            base.SetOwner(owner);
            if (UnitStatus.Contains(UnitStatuses.Activated))
            {
                Changed();
            }
        }
    }

    // Hero.PAS:1625
    public override void PersistFields(IPersister persister)
    {
        ThrowIfDisposed();
        int oldExperience = default;
        sbyte player = (sbyte)PlayerIdExtensions.ToOriginal(Player);
        HeroResourceIndex = persister.Int32("HeroResourceIndex", value: HeroResourceIndex);
        if (persister.Loading)
        {
            LinkToResource();
        }

        base.PersistFields(persister);
        if (persister.Loading && Mode.Contains(HeroModes.UpdatingFromLibrary))
        {
            Player = PlayerId.FromOriginal(player);
        }

        FaceIndex = persister.Int32("FaceIndex", value: FaceIndex);
        oldExperience = persister.Loading ? persister.Int32("OldExperience", value: oldExperience) : 0;

        HeroName = persister.String("HeroName", value: HeroName);
        _nickname = persister.String("Nickname", value: _nickname);
        Race = RaceNumber.FromOriginal(persister.UnsignedByte(name: "Race", value: RaceNumber.ToOriginal(Race)));
        _castingPoints = persister.UnsignedByte(name: "CastingPoints", value: _castingPoints);
        _castingSpellId = persister.OptionalId("CastingSpellId", value: _castingSpellId, width: IdWidth.Int32, fallback: 0);
        _gender = persister.Enum("Gender", value: _gender);
        UnitAttack = persister.UnsignedByte(name: "UnitAttack", value: UnitAttack);
        UnitDefense = persister.UnsignedByte(name: "UnitDefense", value: UnitDefense);
        UnitDamage = persister.UnsignedByte(name: "UnitDamage", value: UnitDamage);
        UnitHits = persister.UnsignedByte(name: "UnitHits", value: UnitHits);
        UnitMoves = persister.UnsignedByte(name: "UnitMoves", value: UnitMoves);
        UnitResistance = persister.UnsignedByte(name: "UnitResistance", value: UnitResistance);
        // Hero.PAS:624 sets the level to 1. An absent member reads as 0, which is outside 1 to 30,
        // so a live hero the file does not store keeps the level it already holds.
        int storedLevel = persister.Byte("Level", value: Level.TruncateToByte());
        Level = CountDomain.RequireLoaded(
            persister,
            field: "Level",
            value: CountDomain.PresentOrCurrent(persister, field: "Level", stored: storedLevel, current: Level),
            minimum: CountDomain.HeroLevelMinimum,
            maximum: CountDomain.HeroLevelMaximum,
            objectName: HeroName.Length > 0 ? HeroName : "Hero");
        UpgradePending = persister.Boolean("UpgradePending", value: UpgradePending);
        Experience = persister.Int32("Experience", value: Experience);
        HeroStatus = persister.Set("HeroStatus", value: HeroStatus);
        _deathDay = persister.Int32("DeathDay", value: _deathDay);
        _deathPlayer = persister.OptionalPlayer(name: "DeathPlayer", value: _deathPlayer, width: IdWidth.UnsignedByte, fallback: 0);
        if (persister.Loading && Experience == 0)
        {
            Experience = LevelToExperience((oldExperience >>> 5) + 1);
        }

        _movePoints = persister.UnsignedByte(name: "MovePoints", value: _movePoints);
        HitPoints = persister.UnsignedByte(name: "HitPoints", value: HitPoints);
        CastingManaValue = persister.Int32("CastingManaValue", value: CastingManaValue);
        _castSpellInstantly = persister.Boolean("CastSpellInstantly", value: _castSpellInstantly);
        CastingProgress = persister.Int32("CastingProgress", value: CastingProgress);
        LibraryId = persister.OptionalId("LibraryId", value: LibraryId, width: IdWidth.Int32);
        if (!Mode.Contains(HeroModes.UpdatingFromLibrary))
        {
            persister.Object("Inventory", objectValue: Inventory);
            persister.Object("HeroItems", objectValue: HeroItems);
        }
        else
        {
            // The original ReadWrite leaves the stored items unread while the hero updates from its library.
            persister.Skip("Inventory");
            persister.Skip("HeroItems");
        }

        // The original leaves the library name out under the text-only mode of the translate stream.
        if (!persister.Translating())
        {
            LibraryName = persister.String("LibraryName", value: LibraryName);
        }
        _usedSkillPoints = persister.Int32("UsedSkillPoints", value: _usedSkillPoints);
        if (persister.Loading)
        {
            Loaded();
        }
    }

    // Hero.PAS:1694. A hero whose player the new player list no longer has, and that nothing
    // owns, loses its player.
    public virtual void PlayersChangedAfterChildren()
    {
        if (Engine.StrategicMap.Players.Count <= PlayerIdExtensions.ToOriginal(Player) && Owner is null)
        {
            SetPlayer(null);
        }
    }

    // Hero.PAS:1705
    public virtual void EditDropAfterChildren(EditorDrop drop) => EditDrop(drop);

    // Hero.PAS:1674
    public virtual void EditDrop(EditorDrop drop)
    {
        MapContainer map = drop.Map;
        int mapLevel = drop.Level;
        (int x, int y) = HexGeometry.PixelToHex(drop.PixelX, vertical: drop.PixelY);
        bool placed;
        if (x >= 0 && y >= 0 && x < map.Width && y < map.Height)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            PlayerId? player = strategicMap.Status.Contains(HexSpriteMapStatuses.Editting)
                ? strategicMap.MapContainer.GetField(x, y, mapLevel).GetPlayer() ?? Engine.StrategicMap.EditorPlayer
                : null;

            placed = Place(x, y, mapLevel, player, mode: UnitPlaceModes.None) is not null;
        }
        else
        {
            placed = false;
        }

        drop.IsPlaced = placed;
    }

    // Hero.PAS:697
    public override AbilitySelectionTypes AbilitySelectionTypes => AbilitySelectionTypes.Editor;

    // Hero.PAS:716
    public override void Changed()
    {
        base.Changed();
        StrategicMap? strategicMap = FindEngine()?.StrategicMapOrNull;
        if (strategicMap is not null && !strategicMap.Status.Contains(HexSpriteMapStatuses.Destroying))
        {
            strategicMap.HeroControl.NotifyHeroChanged(this);
        }
    }

    // Hero.PAS:930
    public override int GetUpkeep() => CountDomain.FitByte(checked((GetLevel() * UpkeepPerLevel) + UpkeepBase));

    // Hero.PAS:680
    public override int UnitLevel => Level;

    // Hero.PAS:818
    public override int? GetRace() => HeroResource.Race;

    // Hero.PAS:1426
    public override int InherentAttack => (HeroResource.Attack + UnitAttack).TruncateToSByte();

    // Hero.PAS:1445
    public override int InherentDefense => (HeroResource.Defense + UnitDefense).TruncateToSByte();

    // Hero.PAS:1464
    public override int InherentDamage => (HeroResource.Damage + UnitDamage).TruncateToSByte();

    // Hero.PAS:1483
    public override int InherentResistance => (HeroResource.Resistance + UnitResistance).TruncateToSByte();

    // Hero.PAS:1429
    public override int GetAttack()
    {
        int result = SumOfAbilities(static (ability, owner) => ability.GetAttack(owner));
        result = (HeroItems.Attack + UnitAttack + result + HeroResource.Attack).TruncateToSByte();
        if (result < 1)
        {
            result = 1;
        }

        return result > Unit.CombatStatMaximum ? Unit.CombatStatMaximum : result;
    }

    // Hero.PAS:1448
    public override int GetDefense()
    {
        int result = SumOfAbilities(static (ability, owner) => ability.GetDefense(owner));

        int defense = HeroItems.Defense;
        Morale morale = CurrentMorale;
        result = (defense + UnitDefense + result + HeroResource.Defense + MoraleDefense[(int)morale]).TruncateToSByte();
        if (result < 1)
        {
            result = 1;
        }

        return result > Unit.CombatStatMaximum ? Unit.CombatStatMaximum : result;
    }

    // Hero.PAS:1467
    public override int GetDamage()
    {
        int result = SumOfAbilities(static (ability, owner) => ability.GetDamage(owner));
        result = (HeroItems.Damage + UnitDamage + result + HeroResource.Damage).TruncateToSByte();
        if (result < 1)
        {
            result = 1;
        }

        return result > Unit.CombatStatMaximum ? Unit.CombatStatMaximum : result;
    }

    // Hero.PAS:1486
    public override int GetResistance()
    {
        int result = SumOfAbilities(static (ability, owner) => ability.GetResistance(owner));

        int resistance = HeroItems.Resistance;
        Morale morale = CurrentMorale;
        result = (resistance + UnitResistance + result + HeroResource.Resistance + MoraleResistance[(int)morale]).TruncateToSByte();
        if (result < 1)
        {
            result = 1;
        }

        return result > Unit.CombatStatMaximum ? Unit.CombatStatMaximum : result;
    }

    // Hero.PAS:1502
    public override int Hits
    {
        get
        {
            int result = (HeroResource.Hits + UnitHits).TruncateToSByte();
            if (result < 1)
            {
                result = 1;
            }

            return result > HitMaximum ? HitMaximum : result;
        }
    }

    // Hero.PAS:1509
    public override int Moves
    {
        get
        {
            int result = (HeroResource.Moves + UnitMoves).TruncateToSByte();
            if (result < 1)
            {
                result = 1;
            }

            return result > MoveMaximum ? MoveMaximum : result;
        }
    }

    // Hero.PAS:842
    public override int MovePoints
    {
        get => _movePoints;
        // Hero.PAS:845
        set
        {
            if (Moves < value)
            {
                value = Moves;
            }

            _movePoints = value;
        }
    }

    // Hero.PAS:851
    public override int GetHitPoints() => HitPoints;

    // Hero.PAS:854
    public override void SetHitPoints(sbyte hitPoints)
    {
        if (Hits < hitPoints)
        {
            hitPoints = (sbyte)Hits;
        }

        if (hitPoints < 0)
        {
            hitPoints = 0;
        }

        HitPoints = hitPoints;
        UpdateDefensiveStrength();
    }

    // Hero.PAS:824
    public override MoveTypes MoveTypes
    {
        get
        {
            MoveTypes result = base.MoveTypes;
            return result | HeroItems.MoveTypes;
        }
    }

    // Hero.PAS:830
    public override DamageTypes ImmunityTypes
    {
        get
        {
            DamageTypes result = base.ImmunityTypes;
            return result | HeroItems.ImmunityTypes;
        }
    }

    // Hero.PAS:836
    public override DamageTypes ProtectionTypes
    {
        get
        {
            DamageTypes result = base.ProtectionTypes;
            return result | HeroItems.ProtectionTypes;
        }
    }

    // Hero.PAS:1596
    public override LibraryImage? GetFace()
    {
        if (!GetAbilityEnabled(AbilityId.CosmagicSurgery))
        {
            FaceResource? resource = Engine.GamePack.FaceResources.ItemOrNull<FaceResource>(FaceIndex);
            return resource?.FaceImage;
        }
        else
        {
            int index = ((CosmagicSurgeryEnchantment)GetAbilityData<UnitEnchantmentAbilityData>(AbilityId.CosmagicSurgery).Enchantment).FaceIndex;
            return Engine.GamePack.FaceResources.ItemOrNull<FaceResource>(index)?.FaceImage;
        }
    }

    // Hero.PAS:821
    public override string GetName() => HeroName;

    // Hero.PAS:862
    public override Alignment GetAlignment()
    {
        if (GetAbilityEnabled(AbilityId.Possessed))
        {
            return Alignment.PureEvil;
        }
        else
        {
            int? race = Race;
            GamePack gamePack = Engine.GamePack;
            return gamePack.RaceResources.FindRaceResource(race) is not null
                ? gamePack.RaceResources.GetRaceResource(race).Alignment
                : HeroResource.Alignment;
        }
    }

    // Hero.PAS:1538
    public override LibraryImage? GetPreviewImage() => HeroResourceOrNull?.GetPreviewImage();

    // Hero.PAS:732
    public override UnitGender Gender => _gender;

    // Hero.PAS:735
    public override UnitType UnitType => UnitType.Humanoid;

    // Hero.PAS:1003
    public override int UnitGraphicsResourceIndex => HeroResource.UnitGraphicsResourceIndex;

    // Hero.PAS:644
    public override int GetCampaignTransferPoints()
    {
        int result = base.GetCampaignTransferPoints();
        return result / 2;
    }

    // Hero.PAS:1522
    public override int GetCastingPointsMax() => GetAbilityEnabled(AbilityId.SpellCasting) ? (GetAbilityLevel(AbilityId.SpellCasting) * CastingPointsPerSpellcastingLevel).TruncateToSByte() : 0;

    // Hero.PAS:1531
    public override void SetCastingPoints(int value)
    {
        if (value > GetCastingPointsMax())
        {
            value = GetCastingPointsMax();
        }

        _castingPoints = value;
        Changed();
    }

    // Hero.PAS:1516
    public override int GetPowerGeneration() => GetAbilityEnabled(AbilityId.SpellCasting) ? GetAbilityLevel(AbilityId.SpellCasting) * PowerPerSpellcastingLevel : 0;

    // Hero.PAS:738
    public override void NewDay()
    {
        base.NewDay();
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Day == 1)
        {
            if ((Engine.Campaign is null || strategicMap.Players.FindPlayer(Player) is null || strategicMap.Players[Player].PlayerType != PlayerType.Human) && (!strategicMap.LeadersFixed || this is not Leader))
            {
                _usedSkillPoints = GetSkillPoints();
            }

            UpdateSettings();
        }
    }

    // Hero.PAS:1311
    public override void NewTurn(PlayerId player)
    {
        base.NewTurn(player);
        if (player == Player)
        {
            ValidateHeroUpgrade();
            sbyte castingPoints = (sbyte)GetCastingPointsMax();
            _castingPoints = castingPoints;
            if (_castingSpellId is not null && CastingManaValue < CastingProgress)
            {
                CastingManaValue += castingPoints;
                _castingPoints = 0;
                if (CastingManaValue > CastingProgress)
                {
                    _castingPoints = (CastingManaValue - CastingProgress).TruncateToSByte();
                    CastingManaValue = CastingProgress;
                }

                if (CastingManaValue == CastingProgress)
                {
                    SpellCastEventLog log = new(null, holder: CreationHolder())
                    {
                        Player = Player,
                        UnitId = UnitId,
                        SpellId = _castingSpellId,
                    };
                    EventLogbook logbook = Engine.StrategicMap.Players[Player].EventLogbook;
                    logbook.AddEvent(log);
                    StrategicMap strategicMap = Engine.StrategicMap;
                    if (strategicMap.SeatedPlayer == Player && strategicMap.Players[Player].PlayerType == PlayerType.Human)
                    {
                        _ = log.Execute(false, trigger: ExecuteTrigger.Event, done: null);
                    }
                }
            }
        }
    }

    // Hero.PAS:1418
    public override int GetAbilityLevel(AbilityId abilityId)
    {
        AbilityOwner owner = GetSuperlativeAbilityOwner(abilityId) ?? this;
        return Engine.GamePack.AbilityControl[abilityId].GetLevel(owner);
    }

    // Hero.PAS:1396
    public override bool GetAbilityEnabled(AbilityId abilityId) => base.GetAbilityEnabled(abilityId) || HeroItems.GetAbilityEnabled(abilityId) || Inventory.GetAbilityEnabled(abilityId);

    // Hero.PAS:1403
    public override bool HasAbility(AbilityId abilityId) => base.HasAbility(abilityId) || HeroItems.HasAbility(abilityId) || Inventory.HasAbility(abilityId);

    // Hero.PAS:1410
    public override string GetAbilityName(AbilityId abilityId)
    {
        AbilityOwner owner = GetSuperlativeAbilityOwner(abilityId) ?? this;
        return Engine.GamePack.AbilityControl[abilityId].GetName(owner);
    }

    // Hero.PAS:1393
    public override AbilityOwner? GetAbilityOwner(AbilityId abilityId) => GetSuperlativeAbilityOwner(abilityId);

    /// <summary>The own abilities, those of the worn items and those of the items that work in the bag.</summary>
    public override AbilitySet AvailableAbilities => OwnAbilities.Union(HeroItems.Abilities).Union(Inventory.UsableAbilities);

    // Each enabled ability counts once, with the owner that has the highest level of it.
    private int SumOfAbilities(Func<Ability, AbilityOwner, int> value)
    {
        int sum = 0;
        foreach (Ability ability in AvailableAbilities)
        {
            if (GetSuperlativeEnabledAbilityOwner(ability.AbilityId) is { } owner)
            {
                sum = (sum + value(ability, owner)).TruncateToSByte();
            }
        }

        return sum;
    }

    // Hero.PAS:1028
    public override int GetExperience() => Experience;

    // Hero.PAS:1031
    public override void SetExperience(int value)
    {
        Experience = value;
        int maximum = LevelToExperience(LevelMax);
        if (maximum < Experience)
        {
            Experience = maximum;
        }

        Changed();
    }

    // Hero.PAS:1063
    public override int GetNextLevelExperience()
    {
        int level = GetLevel();
        int maximum = LevelMax;
        return level < maximum ? LevelToExperience(level + 1) : LevelToExperience(level);
    }

    // Hero.PAS:729
    public override DelphiStringCollection? Description => null;

    // Hero.PAS:933
    public override void SetPlayer(PlayerId? player)
    {
        ThrowIfDisposed();
        if (player != Player)
        {
            bool condition = Player is not null;
            if (condition)
            {
                int count = Engine.StrategicMap.Players.Count;
                condition = PlayerIdExtensions.ToOriginal(Player) < count;
            }

            if (condition)
            {
                _ = Engine.StrategicMap.Players[Player].MagicControl.UnregisterPowerSource(PowerSource);
                _ = Engine.StrategicMap.Players[Player].Heroes.RemoveChild(this);
            }

            base.SetPlayer(player);
            if (Player is not null)
            {
                _ = Engine.StrategicMap.Players[Player].Heroes.AddChild(this);
                _ = Engine.StrategicMap.Players[Player].MagicControl.RegisterPowerSource(PowerSource);
                Engine.StrategicMap.Players[Player].ResetBaseHeroJoinDay();
            }
        }
    }

    // Hero.PAS:726
    public override int GetObtainValue() => (GetLevel() * ObtainValuePerLevel) + ObtainValueBase;

    // Hero.PAS:914
    public override bool CanActivate()
    {
        bool result = base.CanActivate();
        if (result && !Registered && UnitId != -1)
        {
            Hero? hero = Engine.StrategicMap.HeroControl.FindId(UnitId);
            return hero is null || hero == this || (hero.Owner is null && CompatibleHero(hero));
        }

        return result;
    }

    // Hero.PAS:964
    public override void Activate()
    {
        ThrowIfDisposed();
        ThrowIfRetired();
        if (UnitId != -1)
        {
            Hero? hero = Engine.StrategicMap.HeroControl.FindId(UnitId);
            if (hero is not null && hero != this && hero.Owner is null && CompatibleHero(hero))
            {
                Engine.StrategicMap.HeroControl.UnregisterHero(hero);
            }
        }

        if (Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            Level = GetLevel();
        }

        if (HeroResourceIndex == -1)
        {
            SetHeroResourceIndex(0);
        }

        if (PlayerIdExtensions.ToOriginal(Player) > 0 && Engine.StrategicMap.Players.FindPlayer(Player) is null && Owner is null)
        {
            Player = null;
        }

        // The original clears a detached hero's group before activation. A load keeps the id when that group is already in the manager.
        if (Owner is null && GroupId != 0 && ClearsDetachedGroupId())
        {
            GroupId = 0;
        }

        base.Activate();
        StrategicMap? strategicMap = FindEngine()?.StrategicMapOrNull;
        if (strategicMap is not null)
        {
            if (!Mode.Contains(HeroModes.SkipLibraryUpdate) && (strategicMap.Status.Contains(HexSpriteMapStatuses.Editting) || strategicMap.Day == 0))
            {
                UpdateFromLibrary();
            }

            if (!Registered)
            {
                _ = Engine.StrategicMap.HeroControl.RegisterHero(this);
            }

            if (Player is not null && Owner is not null)
            {
                _ = Engine.StrategicMap.Players[Player].MagicControl.RegisterPowerSource(PowerSource);
                _ = Engine.StrategicMap.Players[Player].Heroes.AddChild(this);
            }

            Inventory.Items.RegisterItems();
            HeroItems.Items.RegisterItems();
        }
    }

    // Play still clears. A load clears when the group is missing, and the emulation switch always clears.
    private bool ClearsDetachedGroupId()
    {
        if (GateSwitches.EmulateOriginalBugs)
        {
            return true;
        }

        GameEngine? engine = FindEngine();
        if (engine is null || (engine.Status & HexSpriteEngineStatuses.LoadingHsm) == HexSpriteEngineStatuses.None)
        {
            return true;
        }

        AIGroupManager? manager = engine.StrategicMapOrNull?.AIGroupManagerOrNull;
        return manager is null || manager.Groups.FindId(GroupId) is null;
    }

    // Hero.PAS:993
    public override void Deactivate()
    {
        ThrowIfDisposed();
        bool condition = Player is not null;
        if (condition)
        {
            int count = Engine.StrategicMap.Players.Count;
            condition = PlayerIdExtensions.ToOriginal(Player) < count;
        }

        if (condition)
        {
            _ = Engine.StrategicMap.Players[Player].MagicControl.UnregisterPowerSource(PowerSource);
            _ = Engine.StrategicMap.Players[Player].Heroes.RemoveChild(this);
        }

        base.Deactivate();
    }

    // Hero.PAS:765
    public override bool CanJoin(PlayerId? player)
    {
        bool result;
        if (Race is not null)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            Status playerRelation = strategicMap.Races.GetRace(Race).GetPlayerRelation(player);
            result = playerRelation is Status.Polite or Status.Friendly;
            if (result)
            {
                bool condition = Group is null || Group.GroupClass.Behavior != GroupBehavior.Refuge;
                if (condition)
                {
                    bool test = !GetAbilityEnabled(AbilityId.Resurrected) || player != _deathPlayer;
                    if (!test)
                    {
                        Player players = strategicMap.Players[player];
                        test = _deathDay + ResurrectedRejoinDelayDays < players.Day;
                    }

                    condition = test;
                }

                if (condition)
                {
                    Player playerLocal = strategicMap.Players[player];
                    return result && playerLocal.Heroes.Count < playerLocal.HeroCountMax && GetLevel() <= playerLocal.GetHeroJoinLevelMax();
                }
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // Hero.PAS:794
    public override bool OfferToJoin(PlayerId? player)
    {
        bool result;
        if (CanJoin(player))
        {
            Player playerLocal = Engine.StrategicMap.Players[player];
            if (EmergedToPlayer() is null)
            {
                if ((!GetAbilityEnabled(AbilityId.Resurrected) || player != _deathPlayer) && (Group is null || Group.GroupClass.Behavior != GroupBehavior.Refuge))
                {
                    int chance = playerLocal.GetHeroJoinChance(GetLevel());
                    int seed = Engine.Random.Seed;
                    StrategicMap strategicMap = Engine.StrategicMap;
                    Engine.Random.Seed = (strategicMap.InitialRandomSeed + strategicMap.Day + (UnitId * JoinSeedUnitStride)) & 0b1111_1111_1000;
                    result = Engine.Random.Next(100) < chance;
                    Engine.Random.Seed = seed;
                }
                else
                {
                    return true;
                }
            }
            else
            {
                return player == EmergedToPlayer();
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // Hero.PAS:706
    public override int Show(int x, int y, in LockedSurface lockedSurface, in UnitShowInfo info)
    {
        int result = base.Show(x, y, lockedSurface, info);
        if (info.Overlays.Contains(UnitOverlayModes.Rank))
        {
            Engine.CombatFont.Color = Color.White;
            int level = GetLevel();
            Engine.CombatFont.SetTextCentered(x + 43, y + 12, text: level.ToString(CultureInfo.InvariantCulture), lockedSurface);
        }

        return result;
    }

    // Hero.PAS:885
    public override void Killed()
    {
        ThrowIfDisposed();
        using (PinOperation())
        {
            // IsHeldByBattle is true only while some CombatUnit.Troop points at this hero.
            // Out-of-battle kills never enter SetUnit, so the count stays 0.
            bool retireUnregistered = Owner is not null && CanRetire && !IsHeldByBattle;
            for (int i = Inventory.Items.Count - 1; i >= 0; i--)
            {
                if (Inventory.Items.ItemOrNull(i) is not null)
                {
                    // Tested above, and nothing changed the slot in between.
                    DropAtDeath(Inventory.Items.ItemOrNull(i)!);
                }
            }

            for (int positionOrdinal = (int)HeroItemPosition.AttackSlot; positionOrdinal <= (int)HeroItemPosition.RightRingSlot; positionOrdinal++)
            {
                HeroItemPosition position = (HeroItemPosition)positionOrdinal;
                if (HeroItems.GetPositionItem(position) is not null)
                {
                    // Tested above, and nothing changed the slot in between.
                    DropAtDeath(HeroItems.GetPositionItem(position)!);
                }
            }

            // A death that failed runs again (deviations.md section 260), and the hero can have lost its player by then.
            if (Player is not null || GateSwitches.EmulateOriginalBugs)
            {
                _deathDay = Engine.StrategicMap.Players[Player].Day;
                _deathPlayer = Player;
            }

            // Retire before Troop.Killed when no battle unit holds this hero.
            // Its virtual SetPlayer detaches a Leader through SetOwner.
            // RetireForLeavePlay also drops the AI group before the retire.
            if (retireUnregistered)
            {
                RetireForLeavePlay();
            }

            base.Killed();
            HeroStatus |= HeroStatuses.Died;
            SetPlayer(null);
            SetOwner(null);
        }
    }

    // A hero that dies in a battle without a place on a map kept its items, and they were gone: a hero that
    // Decay ends after the battle, or one below deck on a ship that sinks. The items go where the items of the
    // battlefield go (deviations.md section 221).
    private void DropAtDeath(Item item)
    {
        EngineObject? holder = item.Owner;
        _ = ExecutePlaceItem(item.ItemId, position: HeroItemPosition.Ground);
        if (item.Owner == holder && !GateSwitches.EmulateOriginalBugs && Engine.StrategicMap.Combat is { } battle && battle.Holds(this))
        {
            battle.LeaveItem(item);
        }
    }

    // Hero.PAS:902
    public override void Resurrect()
    {
        base.Resurrect();
        HeroStatus &= ~HeroStatuses.Died;
    }

    // Hero.PAS:908
    public override void Animate()
    {
        base.Animate();
        HeroStatus &= ~HeroStatuses.Died;
    }

    // Hero.PAS:691
    public virtual string Nickname
    {
        get => _nickname;
        // Hero.PAS:694
        set => _nickname = value;
    }

    // Hero.PAS:1615
    public virtual void SetHeroResourceIndex(int heroResourceIndex)
    {
        GamePack gamePack = Engine.GamePack;
        if (gamePack.HeroResources.ItemOrNull<HeroResource>(heroResourceIndex) is not null && heroResourceIndex != HeroResourceIndex)
        {
            HeroResourceIndex = heroResourceIndex;
            HeroResource = gamePack.HeroResources.ItemOrNull<HeroResource>(heroResourceIndex);
            ResetResourceSettings();
        }
    }

    // Hero.PAS:650
    public string GetLibraryName()
    {
        string result = LibraryName;
        return IsEmpty(result) ? AbilityRules.TranslateResourceString(Engine, text: GameText.SystemText) : result;
    }

    // Hero.PAS:656
    public void UpdateFromLibraryBegin() => Mode |= HeroModes.UpdatingFromLibrary;

    // Hero.PAS:659
    public void UpdateFromLibraryEnd() => Mode &= ~HeroModes.UpdatingFromLibrary;

    // Hero.PAS:662
    public void UpdateFromLibrary()
    {
        if (LibraryId is not null)
        {
            Hero? hero = Engine.GamePack.HeroLibraries.FindHero(LibraryName, LibraryId);
            if (hero is not null)
            {
                int id = UnitId;
                UpdateFromLibraryBegin();
                try
                {
                    Assign(hero, engine: Engine);
                }
                finally
                {
                    UpdateFromLibraryEnd();
                }

                UnitId = id;
                Changed();
            }
        }
    }

    // Hero.PAS:703
    public bool LibraryHero => LibraryId is not null;

    // Hero.PAS:751
    public int UsedSkillPoints()
    {
        int result = (UnitAttack * BasicStatPointCost) + (UnitDefense * BasicStatPointCost) + (UnitDamage * DamagePointCost) + (UnitResistance * BasicStatPointCost) + (UnitHits * BasicStatPointCost) + (UnitMoves * MoveStatPointCost);
        foreach (Ability ability in OwnAbilities)
        {
            result += ability.GetSkillPoints(this);
            if (HeroResource.Abilities.OwnAbilities.Contains(ability))
            {
                result -= ability.GetSkillPoints(HeroResource.Abilities);
            }
        }

        return result;
    }

    // Hero.PAS:782
    public PlayerId? EmergedToPlayer()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        int playerNumber = strategicMap.Players.Count;
        PlayerId? result = null;
        while (playerNumber != 1 && result is null)
        {
            playerNumber -= 1;
            if (strategicMap.Players[playerNumber].EmergingHeroId == UnitId)
            {
                result = PlayerId.FromInt32(playerNumber);
            }
        }

        return result;
    }

    // Hero.PAS:875
    public void DropItemsOnMap(StrategicMap map, int x, int y, int mapLevel)
    {
        for (int i = Inventory.Items.Count - 1; i >= 0; i--)
        {
            _ = (Inventory.Items.ItemOrNull(i)?.PlaceOnMap(map, (sbyte)x, (sbyte)y, (sbyte)mapLevel));
        }

        for (int positionOrdinal = (int)HeroItemPosition.AttackSlot; positionOrdinal <= (int)HeroItemPosition.RightRingSlot; positionOrdinal++)
        {
            HeroItemPosition position = (HeroItemPosition)positionOrdinal;
            _ = (HeroItems.GetPositionItem(position)?.PlaceOnMap(map, (sbyte)x, (sbyte)y, (sbyte)mapLevel));
        }
    }

    // Hero.PAS:952
    public bool CompatibleHero(Hero hero)
    {
        int groupId = GroupId;
        int otherGroupId = hero.GroupId;
        hero.GroupId = 0;
        GroupId = 0;
        try
        {
            return hero.Compare(this, engine: Engine);
        }
        finally
        {
            hero.GroupId = otherGroupId;
            GroupId = groupId;
        }
    }

    // Hero.PAS:1006
    public int GetSkillPoints()
    {
        StrategicMap? strategicMap = FindEngine()?.StrategicMapOrNull;
        if (strategicMap is not null && !strategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            int usedSkillPoints = UsedSkillPoints();
            return (Level * SkillPointsPerLevel) + SkillPointsBase - usedSkillPoints - _usedSkillPoints;
        }
        else
        {
            int usedSkillPoints = UsedSkillPoints();
            return (Level * SkillPointsPerLevel) + SkillPointsBase - usedSkillPoints;
        }
    }

    // Hero.PAS:1013
    public int SkillPointsMax => (Level * SkillPointsPerLevel) + SkillPointsBase - _usedSkillPoints;

    // Hero.PAS:1016
    public int LevelMax
    {
        get
        {
            int result = LevelMaximum;
            StrategicMap? strategicMap = FindEngine()?.StrategicMapOrNull;
            if (strategicMap is not null && strategicMap.CampaignSettings?.HeroLevelMax is { } maximum and > 0)
            {
                if (maximum < result)
                {
                    return maximum;
                }
            }

            return result;
        }
    }

    // Hero.PAS:1040
    public int LevelToExperience(int level)
    {
        int total = 0;
        for (int priorLevel = 1; priorLevel <= level - 1; priorLevel++)
        {
            int quotient = priorLevel / ExperienceBandLevels;
            if (quotient < s_heroExperienceTable.Length)
            {
                total += s_heroExperienceTable[quotient].Experience;
            }
        }

        return total;
    }

    // Hero.PAS:1049
    public int ExperienceToLevel(int experience)
    {
        int level = 1;
        int total = 0;
        int maximum = LevelMax;
        do
        {
            total += s_heroExperienceTable[level / ExperienceBandLevels].Experience;
            if (experience < total)
            {
                break;
            }

            level += 1;
        }
        while (!(level >= maximum));
        return level;
    }

    // Hero.PAS:1071
    public int GetLevel() => ExperienceToLevel(Experience);

    // Hero.PAS:1076
    public void SetLevel(int value)
    {
        int maximum = LevelMax;
        if (value < 1)
        {
            value = 1;
        }

        if (maximum < value)
        {
            value = maximum;
        }

        int level = GetLevel();
        if (level > value)
        {
            int points = GetSkillPoints();
            while (points >= SkillPointsPerLevel && level != value)
            {
                level -= 1;
                points -= SkillPointsPerLevel;
            }

            value = level;
        }

        Experience = LevelToExperience(value);
        Level = value;
    }

    // Hero.PAS:1097
    public HeroType HeroType => HeroResource.HeroType;

    // Hero.PAS:1100
    public void SetUnitAttack(int value)
    {
        if (value < 0)
        {
            value = 0;
        }

        if (value + HeroResource.Attack > Unit.CombatStatMaximum)
        {
            value = (Unit.CombatStatMaximum - HeroResource.Attack).TruncateToSByte();
        }

        if (value > UnitAttack)
        {
            int points = GetSkillPoints();
            while (points >= BasicStatPointCost && value != UnitAttack)
            {
                UnitAttack = (UnitAttack + 1).TruncateToSByte();
                points -= BasicStatPointCost;
            }
        }
        else
        {
            UnitAttack = value;
        }
    }

    // Hero.PAS:1117
    public void SetUnitDefense(int value)
    {
        if (value < 0)
        {
            value = 0;
        }

        if (value + HeroResource.Defense > Unit.CombatStatMaximum)
        {
            value = (Unit.CombatStatMaximum - HeroResource.Defense).TruncateToSByte();
        }

        if (value > UnitDefense)
        {
            int points = GetSkillPoints();
            while (points >= BasicStatPointCost && value != UnitDefense)
            {
                UnitDefense = (UnitDefense + 1).TruncateToSByte();
                points -= BasicStatPointCost;
            }
        }
        else
        {
            UnitDefense = value;
        }
    }

    // Hero.PAS:1134
    public void SetUnitDamage(int value)
    {
        if (value < 0)
        {
            value = 0;
        }

        if (value + HeroResource.Damage > Unit.CombatStatMaximum)
        {
            value = (Unit.CombatStatMaximum - HeroResource.Damage).TruncateToSByte();
        }

        if (value > UnitDamage)
        {
            int points = GetSkillPoints();
            while (points >= DamagePointCost && value != UnitDamage)
            {
                UnitDamage = (UnitDamage + 1).TruncateToSByte();
                points -= DamagePointCost;
            }
        }
        else
        {
            UnitDamage = value;
        }
    }

    // Hero.PAS:1151
    public void SetUnitHits(int value)
    {
        if (value < 0)
        {
            value = 0;
        }

        if (value + HeroResource.Hits > HitMaximum)
        {
            value = (HitMaximum - HeroResource.Hits).TruncateToSByte();
        }

        if (value > UnitHits)
        {
            int points = GetSkillPoints();
            while (points >= BasicStatPointCost && value != UnitHits)
            {
                UnitHits = (UnitHits + 1).TruncateToSByte();
                points -= BasicStatPointCost;
            }
        }
        else
        {
            UnitHits = value;
        }
    }

    // Hero.PAS:1168
    public void SetUnitMoves(int value)
    {
        if (value < 0)
        {
            value = 0;
        }

        if (value + HeroResource.Moves > MoveMaximum)
        {
            value = (MoveMaximum - HeroResource.Moves).TruncateToSByte();
        }

        if (value > UnitMoves)
        {
            int points = GetSkillPoints();
            while (points >= MoveStatPointCost && value != UnitMoves)
            {
                UnitMoves = (UnitMoves + 1).TruncateToSByte();
                points -= MoveStatPointCost;
            }
        }
        else
        {
            UnitMoves = value;
        }
    }

    // Hero.PAS:1185
    public void SetUnitResistance(int value)
    {
        if (value < 0)
        {
            value = 0;
        }

        if (value + HeroResource.Resistance > Unit.CombatStatMaximum)
        {
            value = (Unit.CombatStatMaximum - HeroResource.Resistance).TruncateToSByte();
        }

        if (value > UnitResistance)
        {
            int points = GetSkillPoints();
            while (points >= BasicStatPointCost && value != UnitResistance)
            {
                UnitResistance = (UnitResistance + 1).TruncateToSByte();
                points -= BasicStatPointCost;
            }
        }
        else
        {
            UnitResistance = value;
        }
    }

    // Hero.PAS:1202
    public void LinkToResource() => HeroResource = Engine.GamePack.HeroResources.ItemOrNull<HeroResource>(HeroResourceIndex);

    // Hero.PAS:1207
    public void Loaded()
    {
        if (HeroResourceOrNull is not null)
        {
            UpdateDefaultAbilities(HeroResource.Abilities);
            SetUnitAttack(UnitAttack);
            SetUnitDefense(UnitDefense);
            SetUnitResistance(UnitResistance);
            SetUnitDamage(UnitDamage);
            SetUnitHits(UnitHits);
            SetUnitMoves(UnitMoves);
        }
    }

    private enum HeroUpgradeKind
    {
        Attack = 0,
        Defense = 1,
        Resistance = 2,
        Damage = 3,
        Hits = 4,
        Leadership = 5,
        Archery = 6,
        SpellCasting = 7,
    }

    private readonly record struct UpgradeOption(HeroUpgradeKind Kind, int Weight);

    // Hero.PAS:1226
    public void ExecuteUpgradeHeroAI()
    {
        List<UpgradeOption> choices = [];
        while (true)
        {
            choices.Clear();
            int points = GetSkillPoints();
            if (points >= BasicStatPointCost && UnitAttack + HeroResource.Attack < Unit.CombatStatMaximum)
            {
                choices.Add(new UpgradeOption(HeroUpgradeKind.Attack, Weight: 10));
            }

            if (points >= BasicStatPointCost && UnitDefense + HeroResource.Defense < Unit.CombatStatMaximum)
            {
                choices.Add(new UpgradeOption(HeroUpgradeKind.Defense, Weight: 25));
            }

            if (points >= BasicStatPointCost && UnitResistance + HeroResource.Resistance < Unit.CombatStatMaximum)
            {
                choices.Add(new UpgradeOption(HeroUpgradeKind.Resistance, Weight: 10));
            }

            if (points >= DamagePointCost && UnitDamage + HeroResource.Damage < Unit.CombatStatMaximum)
            {
                choices.Add(new UpgradeOption(HeroUpgradeKind.Damage, Weight: 10));
            }

            if (points >= BasicStatPointCost && UnitHits + HeroResource.Hits < HitMaximum)
            {
                choices.Add(new UpgradeOption(HeroUpgradeKind.Hits, Weight: 10));
            }

            GamePack gamePack = Engine.GamePack;
            if (gamePack.AbilityControl[AbilityId.Leadership].CanExpand(this) && points >= gamePack.AbilityControl[AbilityId.Leadership].ExpandCost(this))
            {
                choices.Add(new UpgradeOption(HeroUpgradeKind.Leadership, Weight: 10));
            }

            if (gamePack.AbilityControl[AbilityId.Archery].CanExpand(this) && points >= gamePack.AbilityControl[AbilityId.Archery].ExpandCost(this))
            {
                choices.Add(new UpgradeOption(HeroUpgradeKind.Archery, Weight: 10));
            }

            if (gamePack.AbilityControl[AbilityId.SpellCasting].CanExpand(this))
            {
                int spellWeight = points >= gamePack.AbilityControl[AbilityId.SpellCasting].ExpandCost(this) ? SpellCastingReadyWeight : SpellCastingSavingWeight;
                choices.Add(new UpgradeOption(HeroUpgradeKind.SpellCasting, Weight: spellWeight));
            }

            if (choices.Count != 0)
            {
                Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
                int index = choices.PickWeightedIndex(weight: option => option.Weight, bonus: 0, generator: Engine.Random);
                UpgradeOption choice = choices[index];
                switch (choice.Kind)
                {
                    case HeroUpgradeKind.Attack:
                        SetUnitAttack((UnitAttack + 1).TruncateToSByte());
                        break;
                    case HeroUpgradeKind.Defense:
                        SetUnitDefense((UnitDefense + 1).TruncateToSByte());
                        break;
                    case HeroUpgradeKind.Resistance:
                        SetUnitResistance((UnitResistance + 1).TruncateToSByte());
                        break;
                    case HeroUpgradeKind.Damage:
                        SetUnitDamage((UnitDamage + 1).TruncateToSByte());
                        break;
                    case HeroUpgradeKind.Hits:
                        SetUnitHits((UnitHits + 1).TruncateToSByte());
                        break;
                    case HeroUpgradeKind.Leadership:
                        _ = ExpandAbility(AbilityId.Leadership);
                        break;
                    case HeroUpgradeKind.Archery:
                        _ = ExpandAbility(AbilityId.Archery);
                        break;
                    case HeroUpgradeKind.SpellCasting:
                        if (points >= Engine.GamePack.AbilityControl[AbilityId.SpellCasting].ExpandCost(this))
                        {
                            _ = ExpandAbility(AbilityId.SpellCasting);
                        }
                        else
                        {
                            points = 0;
                        }

                        break;
                    default:
                        break;
                }
            }

            if (choices.Count == 0 || GetSkillPoints() == 0 || points == 0)
            {
                break;
            }
        }
    }

    // Hero.PAS:1269
    public void ValidateHeroUpgrade()
    {
        MapCoordinate location = Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        if (Player != PlayerId.Independent && location.IsPlaced)
        {
            UpgradePending = false;
            int level = GetLevel();
            if (level < LevelMax)
            {
                if (PlayerIdExtensions.ToOriginal(Player) > 0 && Engine.StrategicMap.Players[Player].PlayerType == PlayerType.Cpu2)
                {
                    SetExperience(GetExperience() + s_heroExperienceTable[level / ExperienceBandLevels].DailyExperience + Cpu2DailyExperienceBonus);
                }
                else
                {
                    if (PlayerIdExtensions.ToOriginal(Player) > 0 && Engine.StrategicMap.Players[Player].PlayerType == PlayerType.Cpu3)
                    {
                        SetExperience(GetExperience() + s_heroExperienceTable[level / ExperienceBandLevels].DailyExperience + Cpu3DailyExperienceBonus);
                    }
                    else
                    {
                        if (PlayerIdExtensions.ToOriginal(Player) > 0 && Engine.StrategicMap.Players[Player].PlayerType == PlayerType.Cpu4)
                        {
                            SetExperience(GetExperience() + s_heroExperienceTable[level / ExperienceBandLevels].DailyExperience + Cpu4DailyExperienceBonus);
                        }
                        else
                        {
                            if (PlayerIdExtensions.ToOriginal(Player) > 0 && Engine.StrategicMap.Players[Player].PlayerType == PlayerType.Cpu5)
                            {
                                SetExperience(GetExperience() + s_heroExperienceTable[level / ExperienceBandLevels].DailyExperience + Cpu5DailyExperienceBonus);
                            }
                            else
                            {
                                SetExperience(GetExperience() + s_heroExperienceTable[level / ExperienceBandLevels].DailyExperience);
                            }
                        }
                    }
                }

                level = GetLevel();
            }

            if (Level < level)
            {
                UpgradePending = true;
                int oldLevel = Level;
                Level = level;
                HeroUpgradeEventLog log = new(null, holder: CreationHolder())
                {
                    OldLevel = oldLevel.TruncateToByte(),
                    NewLevel = Level.TruncateToByte(),
                    UpgradeDay = Engine.StrategicMap.Players[Player].Day,
                    Player = Player,
                    UnitId = UnitId,
                };
                EventLog.DistributeLocationEventLog(log, Player, x, y, (sbyte)mapLevel, execute: true);
                if (Engine.StrategicMap.Players[Player].PlayerType != PlayerType.Human)
                {
                    ExecuteUpgradeHeroAI();
                }
            }
        }
    }

    // Hero.PAS:1363
    public AbilityOwner? GetSuperlativeEnabledAbilityOwner(AbilityId abilityId)
    {
        AbilityOwner? best = GetOwnAbilityEnabled(abilityId) ? this : (AbilityOwner?)null;
        AbilityOwner? candidate = HeroItems.GetSuperlativeEnabledAbilityOwner(abilityId);
        if (candidate is not null)
        {
            if (best is null || candidate.GetOwnAbilityLevel(abilityId) > best.GetOwnAbilityLevel(abilityId))
            {
                best = candidate;
            }
        }

        candidate = Inventory.GetSuperlativeEnabledAbilityOwner(abilityId);
        if (candidate is not null)
        {
            if (best is null || candidate.GetOwnAbilityLevel(abilityId) > best.GetOwnAbilityLevel(abilityId))
            {
                best = candidate;
            }
        }

        return best;
    }

    // Hero.PAS:1378
    public AbilityOwner? GetSuperlativeAbilityOwner(AbilityId abilityId)
    {
        AbilityOwner? best = HasOwnAbility(abilityId) ? this : (AbilityOwner?)null;
        AbilityOwner? candidate = HeroItems.GetSuperlativeAbilityOwner(abilityId);
        if (candidate is not null)
        {
            if (best is null || candidate.GetOwnAbilityLevel(abilityId) > best.GetOwnAbilityLevel(abilityId))
            {
                best = candidate;
            }
        }

        candidate = Inventory.GetSuperlativeAbilityOwner(abilityId);
        if (candidate is not null)
        {
            if (best is null || candidate.GetOwnAbilityLevel(abilityId) > best.GetOwnAbilityLevel(abilityId))
            {
                best = candidate;
            }
        }

        return best;
    }

    // Hero.PAS:1544
    public void ResetSkillPoints()
    {
        AssignAbility(HeroResource.Abilities);
        UnitAttack = 0;
        UnitDefense = 0;
        UnitDamage = 0;
        UnitHits = 0;
        UnitMoves = 0;
        UnitResistance = 0;
    }

    // Hero.PAS:1555
    public void ResetResourceSettings()
    {
        AssignAbility(HeroResource.Abilities);
        UnitAttack = 0;
        UnitDefense = 0;
        UnitDamage = 0;
        UnitHits = 0;
        UnitMoves = 0;
        UnitResistance = 0;
        Experience = 0;
        Race = HeroResource.Race;
        StrategicMap? strategicMap = FindEngine()?.StrategicMapOrNull;
        if (strategicMap is not null && strategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            FaceIndex = HeroResource.FaceIndex;
        }

        Changed();
    }

    // Hero.PAS:1570
    public void UpdateSettings()
    {
        _movePoints = Moves;
        HitPoints = Hits;
        _castingPoints = GetCastingPointsMax();
        Level = ExperienceToLevel(Experience);
        Changed();
    }

    // Hero.PAS:1579
    public void SetRace(int? value)
    {
        if (Race != value)
        {
            int index = Engine.GamePack.HeroResources.FindLastIndex<HeroResource>(resource => resource is not null && resource.Race == value && HeroType == resource.HeroType);
            if (index >= 0)
            {
                SetHeroResourceIndex(index);
            }
        }
    }

    // Hero.PAS:1708
    public HeroUpdateTokenEvent CreateHeroUpdateTokenEvent()
    {
        return new(null)
        {
            Holder = CreationHolder(),
            UnitId = UnitId
        };
    }

    // Hero.PAS:1714
    public ItemList? GetItemsOnGround()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        CombatMap? map = strategicMap.CombatMap;
        return map is not null ? map.GetHeroItemsOnGround(this) : strategicMap.GetHeroItemsOnGround(this);
    }

    // Hero.PAS:1722
    public Verdict CanUseItem(int itemId)
        => Engine.StrategicMap.ItemControl.FindItem(itemId) is { } item ? item.CanUse(this) : new Verdict.Refused();

    // Hero.PAS:1734
    public bool UseItem(int itemId)
    {
        Item? item = Engine.StrategicMap.ItemControl.FindItem(itemId);
        return item is not null && item.Use(this);
    }

    // Hero.PAS:1742
    public bool CanPlaceItem(int itemId, HeroItemPosition position)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        Item? item = strategicMap.ItemControl.FindItem(itemId);
        if (item is not null)
        {
            MapCoordinate heroLocation = Location;
            int x = heroLocation.X;
            int y = heroLocation.Y;
            int heroMapLevel = heroLocation.MapLevel;
            MapCoordinate itemLocation = item.Location;
            int itemX = itemLocation.X;
            int itemY = itemLocation.Y;
            int itemMapLevel = itemLocation.MapLevel;
            if (strategicMap.CombatMap is not null || (x == itemX && y == itemY && heroMapLevel == itemMapLevel))
            {
                return position is >= HeroItemPosition.AttackSlot and <= HeroItemPosition.RightRingSlot
                    ? HeroItems.CanPlaceItem(item, position)
                    : position is not (>= HeroItemPosition.InventorySlot1 and <= HeroItemPosition.InventorySlot8) || Inventory.GetSlot(position) is null;
            }
        }

        return false;
    }

    // Hero.PAS:1758
    public bool CanSwapItem(int itemId1, int itemId2)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        Item? item1 = strategicMap.ItemControl.FindItem(itemId1);
        Item? item2 = strategicMap.ItemControl.FindItem(itemId2);
        if (item1 is not null && item2 is not null && item1 != item2)
        {
            if (HeroItems == item1.Owner || HeroItems == item2.Owner)
            {
                return item1.ItemType == item2.ItemType;
            }
        }
        else
        {
            return false;
        }

        return true;
    }

    // Hero.PAS:1772
    public bool SwapItem(int itemId1, int itemId2)
    {
        if (CanSwapItem(itemId1, itemId2) && !Engine.StrategicMap.Players[Player].IsBusy)
        {
            HeroUpdateTokenEvent tokenEvent = CreateHeroUpdateTokenEvent();
            tokenEvent.Mode = HeroUpdateTokenEventMode.SwapItem;
            tokenEvent.ItemId = itemId1;
            tokenEvent.Parameter = itemId2;
            Engine.StrategicMap.TokenManager.GetTokenControl(Player).AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Hero.PAS:1788
    public bool PlaceItem(int itemId, HeroItemPosition position)
    {
        if (CanPlaceItem(itemId, position) && !Engine.StrategicMap.Players[Player].IsBusy)
        {
            HeroUpdateTokenEvent tokenEvent = CreateHeroUpdateTokenEvent();
            tokenEvent.Mode = HeroUpdateTokenEventMode.PlaceItem;
            tokenEvent.ItemId = itemId;
            tokenEvent.Parameter = (int)position;
            Engine.StrategicMap.TokenManager.GetTokenControl(Player).AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Hero.PAS:1804
    public bool ExecuteSwapItem(int itemId1, int itemId2)
    {
        if (CanSwapItem(itemId1, itemId2))
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            // CanSwapItem found both items and an owner of each.
            Item item1 = strategicMap.ItemControl.FindItem(itemId1)!;
            Item item2 = strategicMap.ItemControl.FindItem(itemId2)!;
            // An item admits only an item owner. Another owner fails in Of. Null stays null and
            // BeginUpdate fails on it.
            ItemOwner owner1 = ItemOwner.Of(item1.Owner);
            ItemOwner owner2 = ItemOwner.Of(item2.Owner);
            using (owner1.Observable.BeginUpdate())
            using (owner2.Observable.BeginUpdate())
            {
                int index1 = item1.Owner!.FindChildIndex(item1);
                int index2 = item2.Owner!.FindChildIndex(item2);
                item1.SetOwner(null);
                item2.SetOwner(null);
                if (owner1.Observable.GetControlStyle().Contains(ControlStyles.ArrayMode))
                {
                    item2.SetArrayOwner(owner1.Observable, index: index1);
                }
                else
                {
                    item2.SetOwner(owner1.Observable);
                }

                if (owner2.Observable.GetControlStyle().Contains(ControlStyles.ArrayMode))
                {
                    item1.SetArrayOwner(owner2.Observable, index: index2);
                }
                else
                {
                    item1.SetOwner(owner2.Observable);
                }
            }
            Changed();
            return true;
        }
        else
        {
            return false;
        }
    }

    // Hero.PAS:1831
    public bool AutoPlaceItem(Item item)
    {
        HeroItemPosition position = HeroItems.GetItemTypePosition(item.ItemType);
        if (HeroItems.CanPlaceItem(item, position))
        {
            _ = HeroItems.PlaceItem(item, position);
            return true;
        }
        else
        {
            int slot = Inventory.GetFreeSlot();
            if (slot != -1)
            {
                item.SetArrayOwner(Inventory, index: slot);
                return true;
            }
        }

        return false;
    }

    // Hero.PAS:1852
    public bool ExecutePlaceItem(int itemId, HeroItemPosition position)
    {
        if (CanPlaceItem(itemId, position))
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            // CanPlaceItem found the item.
            Item item = strategicMap.ItemControl.FindItem(itemId)!;
            switch (position)
            {
                case HeroItemPosition.Ground:
                    CombatMap? map = strategicMap.CombatMap;
                    if (map is not null)
                    {
                        map.DropHeroItem(this, item);
                    }
                    else
                    {
                        Engine.StrategicMap.DropHeroItem(this, item);
                    }

                    Changed();
                    break;
                case HeroItemPosition.AttackSlot:
                case HeroItemPosition.HeadSlot:
                case HeroItemPosition.DefenseSlot:
                case HeroItemPosition.LeftRingSlot:
                case HeroItemPosition.TorsoSlot:
                case HeroItemPosition.RightRingSlot:
                    _ = HeroItems.PlaceItem(item, position);
                    Changed();
                    break;
                case HeroItemPosition.InventorySlot1:
                case HeroItemPosition.InventorySlot2:
                case HeroItemPosition.InventorySlot3:
                case HeroItemPosition.InventorySlot4:
                case HeroItemPosition.InventorySlot5:
                case HeroItemPosition.InventorySlot6:
                case HeroItemPosition.InventorySlot7:
                case HeroItemPosition.InventorySlot8:
                    item.SetArrayOwner(Inventory, index: (int)position - (int)HeroItemPosition.InventorySlot1);
                    Changed();
                    break;
                case HeroItemPosition.None:
                default:
                    break;
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    // Hero.PAS:1876
    public override bool ExecuteStartCasting(SpellId spellId)
    {
        if (_castingSpellId is not null)
        {
            _ = ExecuteCancelCasting();
        }

        Spell spell = Engine.GamePack.SpellControl[spellId];
        StrategicMap strategicMap = Engine.StrategicMap;
        Player player = strategicMap.Players[Player];
        int castingMana = CastingMana(spell);
        if (player.MagicControl.Mana >= castingMana && CastingMana(spell) > _castingPoints)
        {
            CastingProgress = CastingMana(spell);
            Player fPlayersPlayers = strategicMap.Players[Player];
            strategicMap.Players[Player].MagicControl.SetMana(fPlayersPlayers.MagicControl.Mana - CastingProgress);
            CastingManaValue = _castingPoints;
            _castingPoints = 0;
            if (Engine.StrategicMap.SeatedPlayer == Player)
            {
                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_castingInProgressFormat), arguments: [spell.SpellName]);
                Engine.StrategicMap.ShowMessage(format);
            }

            _castingSpellId = spellId;
            Changed();
            return true;
        }
        else
        {
            return false;
        }
    }

    // Hero.PAS:1898
    public void RemoveCastingReadyEventLog()
    {
        EventLogbook logbook = Engine.StrategicMap.Players[Player].EventLogbook;
        for (int i = logbook.Count - 1; i >= 0; i--)
        {
            if (logbook[i] is SpellCastEventLog spellCast && spellCast.UnitId == UnitId)
            {
                spellCast.SetOwner(null);
            }
        }
    }

    // Hero.PAS:1907
    public bool ExecuteCancelCasting()
    {
        if (_castingSpellId is not null)
        {
            RemoveCastingReadyEventLog();
            _castingPoints = GetCastingPointsMax() < _castingPoints + CastingManaValue
                ? GetCastingPointsMax()
                : (_castingPoints + CastingManaValue).TruncateToSByte();

            StrategicMap strategicMap = Engine.StrategicMap;
            Player player = strategicMap.Players[Player];
            strategicMap.Players[Player].MagicControl.SetMana(player.MagicControl.Mana + CastingProgress);
            _castingSpellId = null;
            CastingManaValue = 0;
            CastingProgress = 0;
            Changed();
            return true;
        }
        else
        {
            return false;
        }
    }

    // Hero.PAS:1925
    public void CastingDone(SpellId spellId, int mana)
    {
        if (spellId == _castingSpellId)
        {
            Assert(CastingReady(), message: "", file: "Hero.PAS", line: 2080);
            CastingManaValue = 0;
            CastingProgress = 0;
            _castingSpellId = null;
            RemoveCastingReadyEventLog();
        }
        else
        {
            if (_castingSpellId is not null)
            {
                _ = ExecuteCancelCasting();
            }

            StrategicMap strategicMap = Engine.StrategicMap;
            if (!strategicMap.Players[Player].MagicControl.CanCheat)
            {
                Player player = strategicMap.Players[Player];
                strategicMap.Players[Player].MagicControl.SetMana(player.MagicControl.Mana - mana);
                _castingPoints = (_castingPoints - mana).TruncateToSByte();
            }
        }
    }

    // Hero.PAS:2104
    public int CastingTurns(Spell spell)
    {
        // The spell book entry asks for this count. A ready prepared spell is cast
        // on this turn, so that entry reads instant.
        if (spell.SpellId == _castingSpellId && CastingReady())
        {
            return 0;
        }

        int mana = CastingMana(spell);
        int points = _castingPoints + CastingManaValue;
        if (GetCastingPointsMax() < points)
        {
            points = GetCastingPointsMax();
        }

        int result;
        if (points < mana)
        {
            result = (mana - points) / GetCastingPointsMax();
            if ((mana - points) % GetCastingPointsMax() != 0)
            {
                result += 1;
            }
        }
        else
        {
            return 0;
        }

        return result;
    }

    // Hero.PAS:2118
    public bool Casting() => _castingSpellId is not null;

    // Hero.PAS:2121
    public bool CastingReady() => _castingSpellId is not null && CastingManaValue == CastingProgress;

    // Hero.PAS:2124. Null when the hero prepares no spell or has no casting points.
    public int? CastingTurnsLeft()
    {
        int result;
        if (_castingSpellId is not null && GetCastingPointsMax() != 0)
        {
            if (CastingManaValue < CastingProgress)
            {
                int castingPointsMax = GetCastingPointsMax();
                result = (CastingProgress - CastingManaValue) / castingPointsMax;
                int castingPointsMax2 = GetCastingPointsMax();
                if ((CastingProgress - CastingManaValue) % castingPointsMax2 != 0)
                {
                    result += 1;
                }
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

        return result;
    }

    // Hero.PAS:2136
    public override Verdict CanCastSpellInstantly(SpellId spellId, int mana)
        => Engine.StrategicMap.Players[Player].MagicControl.CanCheat
            ? Verdict.Allow
            : mana <= _castingPoints || (spellId == _castingSpellId && Casting() && CastingReady())
                ? CanCastSpell(spellId)
                : new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: GameText.NotEnoughChannelingPointsText));

    // Hero.PAS:2149
    public override Verdict CanCastSpell(SpellId spellId)
    {
        if (_castingSpellId is null)
        {
            Spell spell = Engine.GamePack.SpellControl[spellId];
            StrategicMap strategicMap = Engine.StrategicMap;
            Player player = strategicMap.Players[Player];
            int castingMana = CastingMana(spell);
            return player.MagicControl.Mana >= castingMana || strategicMap.Players[Player].MagicControl.CanCheat
                ? spell.CanActivate(this)
                : new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: GameText.NotEnoughManaText));
        }

        // A hero that prepares a cast can only finish that one.
        return spellId != _castingSpellId
            ? new Verdict.Refused()
            : Engine.GamePack.SpellControl[spellId].SpellType == SpellType.Global && Engine.StrategicMap.CombatMap is not null
                ? new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: s_cannotCastSpellInCombatText))
                : Verdict.Allow;
    }

    // Hero.PAS:2176
    public Verdict CastSpell(SpellId spellId)
    {
        Verdict verdict = CanCastSpell(spellId);
        if (verdict.IsAllowed)
        {
            if (_castingSpellId is null)
            {
                Spell spell = Engine.GamePack.SpellControl[spellId];
                if (CastingMana(spell) <= _castingPoints || Engine.StrategicMap.Players[Player].MagicControl.CanCheat)
                {
                    return ActivateSpell(spell);
                }
                else
                {
                    StrategicMap strategicMap = Engine.StrategicMap;
                    if (!strategicMap.Players[Player].IsBusy)
                    {
                        Player player = strategicMap.Players[Player];
                        int castingMana = CastingMana(spell);
                        if (player.MagicControl.Mana >= castingMana)
                        {
                            HeroUpdateTokenEvent tokenEvent = CreateHeroUpdateTokenEvent();
                            tokenEvent.Mode = HeroUpdateTokenEventMode.StartCasting;
                            tokenEvent.ItemId = spellId.Value;
                            strategicMap.TokenManager.GetTokenControl(Player).AddEvent(tokenEvent);
                            return Verdict.Allow;
                        }
                        else
                        {
                            return new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: GameText.NotEnoughManaText));
                        }
                    }
                    else
                    {
                        return new Verdict.Refused();
                    }
                }
            }
            else
            {
                return CastingReady() ? ActivateSpell(Engine.GamePack.SpellControl[spellId]) : Verdict.Allow;
            }
        }
        else
        {
            return verdict;
        }
    }

    // The answer of a spell that starts now. A spell that refuses in Activate gives no text.
    private Verdict ActivateSpell(Spell spell)
    {
        Verdict verdict = spell.CanActivate(this);
        return verdict.IsAllowed && !spell.Activate(this) ? new Verdict.Refused() : verdict;
    }

    // Hero.PAS:2220
    public Verdict CanCastCombatSpell(SpellId spellId)
    {
        Spell spell;
        if (_castingSpellId is null)
        {
            spell = Engine.GamePack.SpellControl[spellId];
            if (CastingMana(spell) <= _castingPoints || Engine.StrategicMap.Players[Player].MagicControl.CanCheat)
            {
                StrategicMap strategicMap = Engine.StrategicMap;
                Player player = strategicMap.Players[Player];
                int castingMana = CastingMana(spell);
                return player.MagicControl.Mana >= castingMana || strategicMap.Players[Player].MagicControl.CanCheat
                    ? spell.CanActivateCombat(this)
                    : new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: GameText.NotEnoughManaText));
            }
            else
            {
                return new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: s_notEnoughChannelingPointsText));
            }
        }
        else
        {
            spell = Engine.GamePack.SpellControl[spellId];
            return spell.SpellType is SpellType.Combat or SpellType.Unit
                ? CanCastSpellInstantly(spellId, mana: CastingMana(spell))
                : new Verdict.Refused();
        }
    }

    // Hero.PAS:2252
    public Verdict CastCombatSpell(SpellId spellId)
    {
        Spell spell = Engine.GamePack.SpellControl[spellId];
        Verdict castVerdict = CanCastCombatSpell(spellId);
        if (!castVerdict.IsAllowed)
        {
            return castVerdict;
        }

        Verdict spellVerdict = spell.CanActivateCombat(this);
        return spellVerdict.IsAllowed && !spell.ActivateCombat(this) ? new Verdict.Refused() : spellVerdict;
    }

    // Hero.PAS:2264
    public bool CancelCasting()
    {
        // The original compares with -1, but its idle spell id is 0, so an idle hero queues a cancel too
        // (deviations.md section 122).
        if ((_castingSpellId is not null || GateSwitches.EmulateOriginalBugs) && !Engine.StrategicMap.Players[Player].IsBusy)
        {
            HeroUpdateTokenEvent tokenEvent = CreateHeroUpdateTokenEvent();
            tokenEvent.Mode = HeroUpdateTokenEventMode.CancelCasting;
            Engine.StrategicMap.TokenManager.GetTokenControl(Player).AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    private static readonly string s_castingInProgressFormat = "Casting %s...";
    private static readonly string s_cannotCastSpellInCombatText = "Cannot cast spell in combat";
    private static readonly string s_notEnoughChannelingPointsText = "Not enough channeling points";
    private static readonly ImmutableArray<HeroLevel> s_heroExperienceTable = [new HeroLevel(DailyExperience: 1, Experience: 15), new HeroLevel(DailyExperience: 1, Experience: 15), new HeroLevel(DailyExperience: 1, Experience: 20), new HeroLevel(DailyExperience: 1, Experience: 20), new HeroLevel(DailyExperience: 1, Experience: 25), new HeroLevel(DailyExperience: 1, Experience: 25)];

    internal static ReadOnlySpan<sbyte> MoraleResistance => [-2, -1, 0, 0, 0];
    internal static ReadOnlySpan<sbyte> MoraleDefense => [-2, -1, 0, 0, 0];

}
