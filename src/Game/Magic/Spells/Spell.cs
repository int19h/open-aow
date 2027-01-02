// Translated from AoWE.pas.
using System.Globalization;
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Engine.Storage;
using Aow.Formats.Tree;
using Aow.Game.AI;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Game.Commands;
using Aow.Game.Draw.Animations;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Spells;

// (name, control types, spell ID, base mana cost, sphere, level, type, text, sounds, images.
// remain unresolved Integers)
public partial class Spell(SpellId spellId, CustomNode? owner) : EngineObject(owner), IStableOrdered<CatalogKey>, ICatalogText
{
    // Spells.PAS:187. The share of upkeep the computer still counts as an expense.
    private const double CountedUpkeepShare = 0.8;

    // Spells.PAS:10
    public Spell(CustomNode? owner, EngineObject holder, SpellId spellId) : this(spellId, owner)
    {
        Holder = holder;
        SpellText = [];
        CastSounds = new SfxLibrary(null) { Holder = CreationHolder(), ListName = SpellId.ToName(SpellId.Value) ?? SpellId.Value.ToString(CultureInfo.InvariantCulture) };
        // An spell is built for one engine and takes the image library manager of that engine's pack.
        // Construction needs a holder or an owner that reaches an engine, and no global pack stands in.
        GameEngine engine = FindEngine() ?? throw new InvalidOperationException($"{GetType().Name} is built with no holder or owner that reaches an engine.");
        CastImages = new ImageSequenceList(engine.GamePack.ImageLibraryManager, imageLibrary: null);
        ResearchCost = 1;
        SpellControlTypes = SpellControlTypes.Global;
    }

    public string SpellName { get; protected init; } = "";
    public SpellControlTypes SpellControlTypes { get; protected init; }
    public SpellId SpellId { get; } = spellId;

    /// <summary>The catalog key. The mod half is <see cref="CatalogKey.BaseModId"/> until milestone 10.5. The name half is the member name.</summary>
    string? ICatalogText.TextEntry => SpellId.ToName(SpellId.Value) is { } name ? $"spells.{name}" : null;

    public CatalogKey StableKey
    {
        get
        {
            string name = SpellId.ToName(SpellId.Value)
                ?? throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, handler: $"Spell {SpellId.Value} has no catalog name."));

            return new(CatalogKey.BaseModId, Name: name);
        }
    }

    /// <summary>Equal when the catalog names match.</summary>
    public override bool Equals(object? obj) => obj is Spell other && StableKey.Equals(other.StableKey);

    /// <summary>The catalog name key.</summary>
    public override int GetHashCode() => StableKey.GetHashCode();

    public int BaseManaCost { get; protected set; }
    public int ResearchCost { get; private set; }
    public int ManaUpkeep { get; protected set; }
    public MagicSphere MagicSphere { get; protected set; }
    public int SpellLevel { get; protected set; }

    public override string ToString() => Describe(() => string.Create(CultureInfo.InvariantCulture, handler: $"{(string.IsNullOrEmpty(SpellName) ? "<no name>" : SpellName)} id={SpellId} {MagicSphere} L{SpellLevel}"));

    public SpellType SpellType { get; protected init; }
    // stGlobal guard
    // The constructor with the holder, the only caller of the primary one, sets the next three.
    public DelphiStringList SpellText { get; } = null!;
    public SfxLibrary CastSounds { get; } = null!;
    public ImageSequenceList CastImages { get; internal set; } = null!;
    public int CastDuration { get; protected init; }

    /// <summary>Tactical battle target classes reached when this spell triggers an area strike.</summary>
    public virtual StrikeTargets StrikeReach => StrikeTargets.None;

    // Spells.PAS:31
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        persister.Lines(name: "SpellText", lines: SpellText);
        persister.Object("CastSounds", persistable: CastSounds);
        persister.ImageSequences(name: "CastImages", list: CastImages);
        BaseManaCost = persister.Int32("BaseManaCost", value: BaseManaCost);
        ManaUpkeep = persister.Int32("ManaUpkeep", value: ManaUpkeep);
        ResearchCost = persister.Int32("ResearchCost", value: ResearchCost);
        MagicSphere = persister.Enum("MagicSphere", value: MagicSphere);
        SpellLevel = persister.Byte("SpellLevel", value: SpellLevel.TruncateToByte());
        // Spells.PAS:41 stores the byte with no range check. A value outside 1 to 4 is refused here.
        if (persister.Loading)
        {
            LevelCap.Require(field: "SpellLevel", value: SpellLevel, objectName: SpellName.Length > 0 ? SpellName : GetType().Name);
        }
    }

    // Spells.PAS:224
    public virtual void PlayDefaultCastEffects(PlayerId? player, int x, int y, int mapLevel)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.Visible(x, y, mapLevel: mapLevel, radius: 0))
        {
            _ = strategicMap.ValidateObservation(player, x, y, mapLevel, radius: 0);
            GamePack gamePack = Engine.GamePack;
            if (gamePack.SpellControl[SpellId].CastImages.ItemOrNull(0) is not null)
            {
                ImageSequenceAnimation animation = new(null) { Holder = CreationHolder() };
                animation.SetImageSequence(gamePack.SpellControl[SpellId].CastImages.ItemOrNull(0));
                _ = Engine.StrategicMap.PlaceHex(animation, x, y, mapLevel: mapLevel);
            }

            StrategicMap engineStrategicMap = Engine.StrategicMap;
            if (engineStrategicMap.SeatedPlayer == player || engineStrategicMap.Watching(x, y, mapLevel: mapLevel, radius: 0))
            {
                _ = Engine.GamePack.SpellControl[SpellId].CastSounds.Play(0);
            }
        }
    }

    // Spells.PAS:312
    public virtual bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount) => false;

    // Spells.PAS:413
    public virtual void AIPrefetchCastSpellActions(Troop source, AICastSpellActionList actions)
    {
    }

    // Spells.PAS:415
    public virtual bool AIExecuteCastSpellAction(Troop source) => false;

    // Spells.PAS:27
    public virtual bool IsEnabled => true;

    // Spells.PAS:43
    public virtual Verdict CanActivate(Troop source)
        => SpellType == SpellType.Global && Engine.StrategicMap.GlobalMagicControl.ActiveEnchantments.Contains(GlobalEnchantmentTypes.SpellWard)
            ? new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: GameText.CannotCastGlobalEnchantmentWhenSpellWardIsActiveText))
            : Verdict.Allow;

    // Spells.PAS:54
    public virtual bool Activate(Troop source)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.SeatedPlayer == source.Player)
        {
            MapCoordinate location = source.Location;
            int x = location.X;
            int y = location.Y;
            int mapLevel = location.MapLevel;
            if (location.IsPlaced)
            {
                strategicMap.MakeVisible(x, y, mapLevel, radius: 3);
            }
        }

        // { Original returns False after optionally centering the view. }
        return false;
    }

    /// <summary>
    /// Starts the spell and answers with the reason when it does not start. A spell that refuses for a reason that the player
    /// can learn from gives a text. The default answer is silent, for a busy player (issue 733). <see cref="Activate"/> stays
    /// the answer of the rules, and the computer player never calls this.
    /// </summary>
    public virtual Verdict ActivateWithVerdict(Troop source) => Activate(source) ? Verdict.Allow : new Verdict.Refused();

    /// <summary>How far a spell with a place on the map reaches.</summary>
    private protected const int MapTargetRange = 12;

    /// <summary>What a cast on the map is good for.</summary>
    public virtual SpellPurpose Purpose => SpellPurpose.Other;

    /// <summary>Whether the map accepts this target for the spell. The price and the caster have their own test.</summary>
    /// <param name="target">The unit of a spell on units, or null.</param>
    /// <param name="place">The field of the target. A spell without a target gets the field of its caster.</param>
    internal virtual bool AllowsTarget(Troop source, Troop? target, MapCoordinate place) => true;

    /// <summary>Casts on a known target, so no window asks for it. Only after <see cref="AllowsTarget"/> agreed.</summary>
    /// <returns>Whether the cast is on its way.</returns>
    internal virtual bool CastAt(Troop source, Troop? target, MapCoordinate place) => ActivateWithVerdict(source).IsAllowed;

    private protected static bool IsInReach(Troop source, MapCoordinate place, int range)
        => source.Location is var location && location.MapLevel == place.MapLevel && HexGeometry.DeltaHexToRadius(location.X, location.Y, place.X, place.Y) <= range;

    // Spells.PAS:90
    public virtual bool ActivateCombat(Troop source)
    {
        if (CanActivateCombat(source).IsAllowed)
        {
            IPlayerInput input = Engine.LocalInput;
            CombatSpellCaster caster = new(null)
            {
                Holder = CreationHolder(),
                CombatCasterSpellId = SpellId,
                CombatCasterSource = source,
            };
            input.ChooseCombatSpellTarget(caster);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:158
    public virtual CombatAction? CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana) => default;

    // The caller names the action this spell builds. Another action class throws. Null stays null.
    public TAction CreateCombatAction<TAction>(CombatObject source, CombatObject target, bool chargeMana) where TAction : CombatAction
    {
        CombatAction? built = CreateCombatAction(source, target: target, chargeMana: chargeMana);
        // The caller asks for the action of a spell that builds one, so it reads on without a null test.
        return (TAction)built!;
    }

    // Spells.PAS:178
    public virtual int GetCombatDamageValue(CombatObject source, CombatObject target) => 0;

    // Spells.PAS:182
    public virtual AbilityDamageValues GetCombatDamageValues(CombatObject source, CombatObject target) => default;

    // Spells.PAS:326
    public virtual AbilityDamageValues TacticalBattleGetDamageValues(CombatObject source, CombatObject target) => GetCombatDamageValues(source, target);

    // Spells.PAS:339
    public virtual int TacticalBattleGetDamageValue(CombatObject source, CombatObject target) => GetCombatDamageValue(source, target);

    // Spells.PAS:320
    public virtual void FastBattlePrefetchCombatCommands(FastBattleCommandList commands)
    {
    }

    // Spells.PAS:322
    public virtual bool FastBattleExecuteCombatCommand(FastBattleUnit source, FastBattleCommand command) => false;

    // Spells.PAS:316
    // The result builds on the values that come in: Animate Dead and Recall Spirits keep a part of them.
    public virtual AbilityDamageValues FastBattleGetDamageValues(CombatObject source, CombatObject target, WallSituation wallSituation, AbilityDamageValues values) => default;

    // Hero.PAS:2098. The price of a cast now. A Mastery doubles the prices of the opposite sphere for every
    // player, its caster included. Every test of the price, every charge and every display takes it from here
    // (deviations.md section 156).
    public int CastingMana => Engine.StrategicMap.GlobalMagicControl.GetSphereManaDoubled(MagicSphere) ? BaseManaCost * 2 : BaseManaCost;

    // The price for the places where the original reads the base cost and misses the doubling. The original-bug
    // switch gives them the base cost back (deviations.md section 156).
    public int CastingManaWithOriginalSlip => GateSwitches.EmulateOriginalBugs ? BaseManaCost : CastingMana;

    // Spells.PAS:193
    public void CastingDone(Troop? source, int mana)
    {
        if (source is Hero hero)
        {
            hero.CastingDone(SpellId, mana);
        }
    }

    // Spells.PAS:198
    public void CombatCastingDone(CombatObject? source, int mana)
    {
        if (source is CombatUnit combatUnit && combatUnit.Troop is Hero hero)
        {
            hero.CastingDone(SpellId, mana);
            combatUnit.UpdateWallCombatFeatures();
            // Spells.PAS:198 tests the battle. A fast battle creates only fast battle units, and a
            // plain battle also creates them (the replay viewer), so both tests stay.
            if (source is FastBattleUnit { Combat: FastBattle } fastUnit)
            {
                fastUnit.UpdateWallSiegeObjectRegistration();
            }
        }
    }

    // Spells.PAS:371
    public bool AIRequestCastSpellExpense(Troop source, int budget, int mana, int upkeep)
    {
        if (upkeep > 0)
        {
            mana -= Engine.StrategicMap.Players[source.Player].MagicControl.AIRequestOverrideUpkeep(Round(upkeep * CountedUpkeepShare));
            if (mana < 0)
            {
                mana = 0;
            }
        }

        StrategicMap strategicMap = Engine.StrategicMap;
        AIBudgetManager manager = strategicMap.Players[source.Player].AIBudget;
        return strategicMap.Players[source.Player].MagicControl.CanCheat || manager.RequestBudgetExpense(0, mana: budget, goldUpkeep: 0, manaUpkeep: mana, budget: manager.DefaultBudget, usePool: 1 != 0);
    }

    // Spells.PAS:396
    public bool AICastSpellExpenseMade(Troop source, int budget, int mana, int upkeep)
    {
        if (AIRequestCastSpellExpense(source, budget, mana, upkeep))
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            AIBudgetManager manager = strategicMap.Players[source.Player].AIBudget;
            return strategicMap.Players[source.Player].MagicControl.CanCheat || manager.BudgetExpenseMade(0, mana: budget, goldUpkeep: 0, manaUpkeep: mana, budget: manager.DefaultBudget, mode: AIBudgetManager.ExpenseMode.PoolThenBudget);
        }
        else
        {
            return false;
        }
    }

    public virtual Verdict CanActivateCombat(Troop source) => Engine.StrategicMap.Combat is not null ? Verdict.Allow : new Verdict.Refused();

    public virtual SpellCombatInfo GetCombatInfo(Troop? source) => new() { RepeatCount = 1 };

    public virtual AICastSpellAction CreateCastSpellAction()
    {
        AICastSpellAction action = new(null) { Holder = CreationHolder() };
        // TEObject.Create only calls SetOwner. It bypasses descendant constructor bodies.
        try
        {
            action.SetOwner(null);
        }
        catch
        {
            action.Dispose();
            throw;
        }
        return action;
    }

    public virtual void SetupCastSpellAction(Troop source, AICastSpellAction action)
    {
        action.SpellId = SpellId;
        action.Source = source;
    }

    // Spells.PAS:215. The casting view aliases the combat unit's hero.
    public void CombatSpellCast(CombatUnit source)
        => CombatCastingDone(source, mana: source.Troop.CastingMana(this));
}
