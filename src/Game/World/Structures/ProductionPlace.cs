// Translated from PrdPlace.pas.
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.AI;
using Aow.Game.AI.Groups;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Events;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Abilities.Passive;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiFormat;
using static Aow.Rtl.DelphiRounding;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.World.Structures;

/// <summary>
/// How a production place fills its guard. PrdPlace.pas line 12 stores these values.
/// Random rolls one of the three strengths on the first generation.
/// </summary>
internal enum ProductionPlaceDefendersMode : byte
{
    None = 0,
    Weak = 1,
    Average = 2,
    Strong = 3,
    Random = 4,
}

// power source, income source, production control, razed state, defender level
public partial class ProductionPlace : PlayerStructure, IMasteryWatcher
{
    public ProductionPlace(CustomNode? owner) : base(owner)
    {
        ProductionControl = CreateProductionControl();
        ProductionControl.ProductionPlace = this;
        if (MagicSphere == MagicSphere.None)
        {
            _incomeSource = new PlayerStructureIncomeSource(null) { Holder = CreationHolder() };
            _incomeSource.Setup(this);
            _defenderLevel = ProductionPlaceDefendersMode.Average;
        }
        else
        {
            _powerSource = new PlayerStructurePowerSource(null) { Holder = CreationHolder() };
            _powerSource.Setup(this);
            _defenderLevel = ProductionPlaceDefendersMode.Strong;
        }
    }

    // PrdPlace.pas:291
    public new const int ClassId = 132_026;

    // A place has the one source that its magic sphere calls for.
    private readonly PlayerStructurePowerSource? _powerSource;
    private readonly PlayerStructureIncomeSource? _incomeSource;

    public ProductionPlaceControl ProductionControl { get; }

    public int RazedState { get; set; }

    private ProductionPlaceDefendersMode _defenderLevel;

    // PrdPlace.pas:283
    public override void Dispose()
    {
        base.Dispose();
        _powerSource?.Dispose();
        _incomeSource?.Dispose();
        ProductionControl.Dispose();
    }

    // PrdPlace.pas:528
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        persister.Object("ProductionControl", persistable: ProductionControl);
        _defenderLevel = (ProductionPlaceDefendersMode)persister.RawByte("DefenderLevel", value: (byte)_defenderLevel);
        RazedState = persister.RawByte("RazedState", value: RazedState.TruncateToByte());
    }

    // PrdPlace.pas:352
    public virtual void NotifyMasterySpellCastAfterChildren(PlayerId? caster, MagicSphere sphere)
        => MasterySpellCast(caster ?? PlayerId.FromInt32(PlayerId.NoneValue), sphere: sphere);

    public override ProductionControl? GetProductionControl(MapFieldVisit visit)
        => visit.HexNumber == 0 ? ProductionControl : null;

    // PrdPlace.pas:562
    public override void Activate()
    {
        base.Activate();
        ProductionControl.Activate();
        if (Player is not null)
        {
            if (MagicSphere == MagicSphere.None)
            {
                _ = Engine.StrategicMap.Players[Player].ProductionControls.Add(ProductionControl);
            }

            if (_powerSource is not null)
            {
                _ = Engine.StrategicMap.Players[Player].MagicControl.RegisterPowerSource(_powerSource);
            }

            if (_incomeSource is not null)
            {
                Engine.StrategicMap.Players[Player].RegisterIncomeSource(_incomeSource);
            }
        }
    }

    // PrdPlace.pas:574
    public override void Deactivate()
    {
        if (Player is not null)
        {
            if (MagicSphere == MagicSphere.None)
            {
                _ = Engine.StrategicMap.Players[Player].ProductionControls.Remove(ProductionControl);
            }

            if (_powerSource is not null)
            {
                _ = Engine.StrategicMap.Players[Player].MagicControl.UnregisterPowerSource(_powerSource);
            }

            if (_incomeSource is not null)
            {
                Engine.StrategicMap.Players[Player].UnregisterIncomeSource(_incomeSource);
            }
        }

        ProductionControl.Deactivate();
        base.Deactivate();
    }

    // PrdPlace.pas:391
    public override void SetRazed(bool isRazed)
    {
        if (isRazed)
        {
            ProductionControl.ExecuteDeleteProductions();
            SetPlayer(null);
            RazedState = 1;
        }
        else
        {
            RazedState = 0;
        }

        // refresh after either state change
        ApplyStoredTerrainImage();
    }

    // PrdPlace.pas:388
    public override bool IsRazed => RazedState == 1;

    // PrdPlace.pas:655
    public override void NewDay()
    {
        base.NewDay();
        if (Engine.StrategicMap.Day == 1)
        {
            if (Player == PlayerId.Independent)
            {
                GenerateDefenders();
            }

            ResetProductions();
        }
    }

    // PrdPlace.pas:686
    public override void NewTurn(PlayerId player)
    {
        base.NewTurn(player);
        ProductionControl.NewTurn(player);
    }

    // PrdPlace.pas:665
    public override void BuildingDone()
    {
        base.BuildingDone();
        ResetProductions();
    }

    /// <summary>False when <see cref="GetCurrentActivityText"/> says that the place does nothing.</summary>
    public bool HasCurrentActivity
        => ProductionControl.Queue.Count != 0 || (PlayerIdExtensions.ToOriginal(Player) > 0 && (MagicSphere != MagicSphere.None || BaseIncome != 0));

    // PrdPlace.pas:434
    public override string GetCurrentActivityText()
    {
        if (ProductionControl.Queue.Count == 0)
        {
            return PlayerIdExtensions.ToOriginal(Player) > 0
                ? MagicSphere != MagicSphere.None
                    ? GetPower() != 0 ? AbilityRules.TranslateResourceString(Engine, text: GameText.GeneratingExtraPowerText) : "-"
                    : BaseIncome != 0
                        ? AbilityRules.TranslateResourceString(Engine, text: GameText.ProducingMerchandiseText)
                        : AbilityRules.TranslateResourceString(Engine, text: GameText.NoneText)
                : LowerCase(AbilityRules.TranslateResourceString(Engine, text: GameText.NoneText));
        }
        else
        {
            ProductionItem? queue = ProductionControl.Queue[0];
            return ProductionControl.GetProductionNameProgressive(queue);
        }
    }

    // PrdPlace.pas:607
    public override AITargetData UpdateAITarget(in AITargetInfo info, AITargetData data)
    {
        if (!IsRazed)
        {
            switch (info.Mode)
            {
                case AITargetMode.Attack:
                case AITargetMode.Raid:
                    if (info.Player != Player)
                    {
                        if (Player == PlayerId.Independent)
                        {
                            data = data with { Priority = 50 };
                        }
                        else
                        {
                            if (AbilityRules.ValidAttackRelation(info.Player, info.IndependentRelation, targetPlayer: Player, targetIndependentRelation: 0, engine: Engine))
                            {
                                Player? player = Engine.StrategicMap.Players[info.Player];
                                data = data with { Priority = Math.Clamp(50 + (player.Income / 2), 25, 75) };
                            }
                        }
                    }

                    break;
                case AITargetMode.Produce:
                    if (info.Player == Player)
                    {
                        data = data with { Priority = data.Priority | AITargetData.OwnProduce };
                    }

                    break;
                case AITargetMode.Defend:
                    if (info.Player == Player)
                    {
                        data = data with { Priority = 30 };
                    }

                    break;
                case AITargetMode.Recruit:
                case AITargetMode.Hunt:
                case AITargetMode.Fortify:
                case AITargetMode.GuardArea:
                case AITargetMode.AttackArmies:
                default:
                    break;
            }
        }

        return data;
    }

    // PrdPlace.pas:536
    public override void Update()
    {
        base.Update();
        if (_incomeSource is not null && PlayerIdExtensions.ToOriginal(Player) >= 0)
        {
            Engine.StrategicMap.Players[Player].UpdateIncome();
        }

        if (_powerSource is not null && PlayerIdExtensions.ToOriginal(Player) >= 0)
        {
            Engine.StrategicMap.Players[Player].MagicControl.Update();
        }
    }

    // PrdPlace.pas:294
    public override bool CanDoubleClick() => Engine.StrategicMap.SeatedPlayer == Player && MagicSphere == MagicSphere.None;

    // PrdPlace.pas:586
    public override void SetPlayer(PlayerId? player)
    {
        if (player != Player)
        {
            ProductionControl.PlayerChanged();
            if (Player is not null)
            {
                if (_powerSource is not null)
                {
                    _ = Engine.StrategicMap.Players[Player].MagicControl.UnregisterPowerSource(_powerSource);
                }

                if (_incomeSource is not null)
                {
                    Engine.StrategicMap.Players[Player].UnregisterIncomeSource(_incomeSource);
                }

                if (MagicSphere == MagicSphere.None)
                {
                    _ = Engine.StrategicMap.Players[Player].ProductionControls.Remove(ProductionControl);
                }
            }

            base.SetPlayer(player);
            if (Player is not null)
            {
                if (_powerSource is not null)
                {
                    _ = Engine.StrategicMap.Players[Player].MagicControl.RegisterPowerSource(_powerSource);
                }

                if (_incomeSource is not null)
                {
                    Engine.StrategicMap.Players[Player].RegisterIncomeSource(_incomeSource);
                }

                if (MagicSphere == MagicSphere.None)
                {
                    _ = Engine.StrategicMap.Players[Player].ProductionControls.Add(ProductionControl);
                }
            }
        }
    }

    /// <summary>
    /// The place makes goods for its income. A place without an order does it too. An order that names no action does
    /// not count here, and it counts in a city (<see cref="City.ProducesMerchandise"/>).
    /// </summary>
    private bool ProducesMerchandise => ProductionControl.Status != ProductionControlStatus.Producing || ProductionControl.Queue[0].Order is Trade;

    // PrdPlace.pas:375. A place with a magic sphere has no income source, so it pays no gold. The
    // original answers its base income, and only the window reads that (deviations.md section 172).
    public override int GetIncome()
    {
        int income = BaseIncome;
        if (MagicSphere == MagicSphere.None)
        {
            if (ProducesMerchandise)
            {
                income += Round(income * 0.25);
            }
        }
        else if (!GateSwitches.EmulateOriginalBugs)
        {
            return 0;
        }

        return income;
    }

    // PrdPlace.pas:643. Weak gives nothing. Each level above it gives 25 gold more.
    private const int DefenderBudgetStep = 25;

    // The power of a place with a magic sphere (GetPower).
    private const int BaseNodePower = 10;
    private const int PowerPerSpherePick = 5;

    // PrdPlace.pas:358
    public override int GetPower()
    {
        // { The original tests msCosmos, rather than msNone, here. }
        if (PlayerIdExtensions.ToOriginal(Player) > 0 && MagicSphere != MagicSphere.Cosmos && !IsRazed && !Building)
        {
            MagicSphere magicSphere = MagicSphere;
            // Every player above the independents has a leader.
            int result = Engine.StrategicMap.Players[Player].Leader!.GetSpherePicks(magicSphere);
            return result != 0 ? (result * PowerPerSpherePick) + BaseNodePower : 0;
        }
        else
        {
            return 0;
        }
    }

    // PrdPlace.pas:543
    public override void StructureCaptured(PlayerId? oldPlayer, PlayerId? newPlayer)
    {
        if (!IsRazed && !Building && oldPlayer == PlayerId.Independent && !Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting) && Status.Contains(MapObjectStatuses.Activated) && !Resource.Claimed)
        {
            ProductionPlaceEventLog log = new(null, holder: CreationHolder()) { Player = newPlayer };
            string editName = EditName();
            log.Text = Format(AbilityRules.TranslateResourceString(Engine, text: GameText.StructureCapturedFormat), args: [editName]);
            log.Location = new MapCoordinate(HexX, HexY, HexLevel);
            EventLog.DistributeLocationEventLog(y: HexY, x: HexX, log: log, player: Player, mapLevel: HexLevel, execute: false);
        }
    }

    // PrdPlace.pas:300
    public virtual ProductionPlaceControl CreateProductionControl() => new(null) { Holder = CreationHolder() };

    // PrdPlace.pas:625
    public virtual void GenerateDefenders()
    {
        if (_defenderLevel != ProductionPlaceDefendersMode.None)
        {
            if (_defenderLevel == ProductionPlaceDefendersMode.Random)
            {
                _defenderLevel = Engine.StrategicMap.Random(3) switch
                {
                    0 => ProductionPlaceDefendersMode.Weak,
                    1 => ProductionPlaceDefendersMode.Average,
                    _ => ProductionPlaceDefendersMode.Strong,
                };
            }

            int level = (int)_defenderLevel;
            int budget = ((level - (int)ProductionPlaceDefendersMode.Average) * DefenderBudgetStep) + DefenderBudgetStep;
            ArmyHexSprite? armyHexSprite = Owner.FindArmyHexSprite();
            if (armyHexSprite is not null)
            {
                budget -= armyHexSprite.Army.ObtainValue(TroopSelection.All(armyHexSprite.Army));
            }

            if (budget > 0)
            {
                Engine.Random.Seed = Engine.StrategicMap.Random(1_048_575);
                if (Resource.Defenders.GetRandomCollection(Engine.Random) is { } collectionIndex)
                {
                    UnitIndexList unitIndexes = new();
                    UnitIndexListCollection unitIndexListCollection = Resource.Defenders;
                    for (int i = unitIndexListCollection.GetCollectionCount(collectionIndex) - 1; i >= 0; i--)
                    {
                        unitIndexes.Items.Add(unitIndexListCollection.GetU(collectionIndex, index: i));
                    }

                    int hexY = HexY;
                    _ = AbilityRules.PlaceRandomUnits(HexX, hexY, mapLevel: HexLevel, player: PlayerId.Independent, unitIndexes: unitIndexes, level: 4, budget: budget, types: UnitTypes.Humanoid | UnitTypes.Creature, engine: Engine);
                    armyHexSprite = Owner.FindArmyHexSprite();
                    if (armyHexSprite is not null && armyHexSprite.Army.Player == PlayerId.Independent)
                    {
                        armyHexSprite.Army.SetBehavior(TroopSelection.All(armyHexSprite.Army), behavior: GroupBehavior.Guard);
                    }
                }
            }
        }
    }

    // PrdPlace.pas:369
    public virtual int BaseIncome => RazedState != 1 && !Building ? 10 : 0;

    // PrdPlace.pas:303
    public virtual MagicSphere MagicSphere => MagicSphere.None;

    // PrdPlace.pas:403
    public virtual void ListIncomeInfo(DelphiStringCollection names, DelphiStringCollection values)
    {
        if (MagicSphere == MagicSphere.None)
        {
            if (BaseIncome > 0)
            {
                _ = names.Add(AbilityRules.TranslateResourceString(Engine, text: GameText.BaseIncomeText));
                _ = values.Add(BaseIncome.ToString(CultureInfo.InvariantCulture));
                if (ProducesMerchandise)
                {
                    _ = names.Add(AbilityRules.TranslateResourceString(Engine, text: GameText.ProducingMerchandiseText));
                    _ = values.Add(Round(BaseIncome * 0.25).ToString(CultureInfo.InvariantCulture));
                }
            }
        }
        else
        {
            if (PlayerIdExtensions.ToOriginal(Player) > 0)
            {
                MagicSphere magicSphere = MagicSphere;
                // Every player above the independents has a leader.
                int picks = Engine.StrategicMap.Players[Player].Leader!.GetSpherePicks(magicSphere);
                // The rows add up to GetPower. The original leaves out the base and shows extra power for a
                // place that produces nothing, which GetPower does not give (deviations.md section 172).
                bool hasPower = GetPower() != 0;
                if (hasPower && !GateSwitches.EmulateOriginalBugs)
                {
                    _ = names.Add(AbilityRules.TranslateResourceString(Engine, text: GameText.BaseIncomeText));
                    _ = values.Add(BaseNodePower.ToString(CultureInfo.InvariantCulture));
                }

                MagicSphere magicSphereForText = MagicSphere;
                string magicSphereText = AbilityRules.TranslateResourceString(Engine, text: GameTables.MagicSphereTexts[(int)magicSphereForText]);
                _ = names.Add(Format(AbilityRules.TranslateResourceString(Engine, text: s_sphereCountFormat), args: [picks.ToString(CultureInfo.InvariantCulture), LowerCase(magicSphereText)]));
                int spherePower = hasPower || GateSwitches.EmulateOriginalBugs ? picks * PowerPerSpherePick : 0;
                _ = values.Add(spherePower.ToString(CultureInfo.InvariantCulture));
                if (GateSwitches.EmulateOriginalBugs && ProducesMerchandise)
                {
                    _ = names.Add(AbilityRules.TranslateResourceString(Engine, text: s_extraPowerText));
                    _ = values.Add(Round(picks * PowerPerSpherePick * 0.25).ToString(CultureInfo.InvariantCulture));
                }
            }
        }
    }

    // PrdPlace.pas:306
    public void MasterySpellCast(PlayerId player, MagicSphere sphere)
    {
        if (sphere == MagicSphere && PlayerIdExtensions.ToOriginal(Player) > 0)
        {
            int? masteryUnit = sphere switch
            {
                MagicSphere.Life => 216,
                MagicSphere.Death => 217,
                MagicSphere.Water => 227,
                MagicSphere.Fire => 226,
                MagicSphere.Earth => 225,
                MagicSphere.Air => 224,
                MagicSphere.Cosmos or MagicSphere.Secret or MagicSphere.None or _ => null,
            };
            if (masteryUnit is { } unitIndex)
            {
                Unit unit = new(null) { Holder = CreationHolder() };
                unit.SetUnitResource(Engine.GamePack.UnitResources.GetUnitResourceOrNull(unitIndex));
                unit.SetPlayer(Player);
                int hexY = HexY;
                ArmyHexSprite? armyHexSprite = unit.Place(HexX, hexY, mapLevel: HexLevel, Player, mode: UnitPlaceModes.ScanArea);
                if (armyHexSprite is not null)
                {
                    if (unit.ExpandAbility(AbilityId.Summoned))
                    {
                        UnitEnchantment enchantment = unit.GetAbilityData<UnitEnchantmentAbilityData>(AbilityId.Summoned).Enchantment;
                        enchantment.SetUpkeep(SummonedAbility.GetDefaultManaUpkeep(unit));
                        enchantment.SetSource(Player);
                        enchantment.DispelResistance = SummonedAbility.GetDefaultDispelResistance(unit).TruncateToSByte();
                    }

                    int armyHexSpriteHexY = armyHexSprite.HexY;
                    int hexX = armyHexSprite.HexX;
                    StrategicMap strategicMap = Engine.StrategicMap;
                    if (strategicMap.Visible(hexX, armyHexSpriteHexY, mapLevel: armyHexSprite.HexLevel, radius: 0))
                    {
                        ImageSequenceAnimation animation = new(null) { Holder = CreationHolder() };
                        animation.SetImageSequence(Engine.GamePack.SpellControl[SpellId.SummonFireElemental].CastImages.ItemOrNull(0));
                        _ = strategicMap.PlaceHex(animation, HexX, HexY, mapLevel: HexLevel);
                    }
                }

                unit.EndCreationHold();
            }
        }
    }

    // PrdPlace.pas:469
    public Verdict CanProduce(int index, bool isQueued) => ProductionControl.CanProduceUnit(index, isQueued);

    // PrdPlace.pas:472
    public bool Produce(int index, bool isQueued) => ProductionControl.ProduceUnit(index, isQueued);

    // PrdPlace.pas:484
    public Verdict CanResearch(int index, bool isQueued) => ProductionControl.CanResearchUnit(index, isQueued);

    // PrdPlace.pas:487
    public bool Research(int index, bool isQueued) => ProductionControl.ResearchUnit(index, isQueued);

    // PrdPlace.pas:499
    public Verdict CanTrade(bool isQueued)
    {
        MagicSphere magicSphere = MagicSphere;
        if (magicSphere == MagicSphere.None)
        {
            return BaseIncome != 0 ? Verdict.Allow : new Verdict.Refused(AbilityRules.TranslatePortText(PortText.PlaceProducesNoMerchandise));
        }

        // The owner asks this for its own node, and an owner has a leader.
        return Engine.StrategicMap.Players[Player].Leader!.GetSpherePicks(magicSphere) > 0
            ? Verdict.Allow
            : new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: s_youCannotChannelPowerFromThisNodeText));
    }

    // PrdPlace.pas:511
    public bool Trade(bool isQueued)
    {
        if (CanTrade(isQueued).IsAllowed && !Engine.StrategicMap.Players[Player].IsBusy)
        {
            ProductionItem item = new(null)
            {
                Holder = CreationHolder(),
                Order = isQueued ? new Trade(1) : new Trade(-1)
            };

            _ = ProductionControl.Produce(item, isQueued);
            item.Dispose();
            return true;
        }
        else
        {
            return false;
        }
    }

    // PrdPlace.pas:671
    public void ResetProductions()
    {
        ProductionControl.UnitProductions.Clear();
        if (MagicSphere == MagicSphere.None)
        {
            // Unit lists live on the production resource. Another resource throws, as the old cast did.
            ProductionPlaceResource resource = GetResource<ProductionPlaceResource>();
            foreach (CatalogSlot<int> unitRow in CatalogSequence.Forward(resource.Units.Items))
            {
                int unitIndex = unitRow.Entry;
                ProductionControl.UnitProductions.Add(unitIndex, isResearched: false);
            }

            ProductionControl.UnitProductions.SortOnLevel();
            ProductionControl.UnitProductions[0].Researched = true;
        }
    }

    private static readonly string s_extraPowerText = "Extra Power";
    private static readonly string s_sphereCountFormat = "%0:sx %1:s sphere";
    private static readonly string s_youCannotChannelPowerFromThisNodeText = "You cannot channel power from this node";
}
