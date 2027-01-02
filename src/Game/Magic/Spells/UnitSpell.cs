// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.AI;
using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Magic.Spells;

// (multiple targets, range, dispel resistance, AI value)
public class UnitSpell : Spell
{
    public override SpellPurpose Purpose => SpellPurpose.Strengthen;

    // Spells.PAS:1210
    public UnitSpell(CustomNode? owner, EngineObject holder, SpellId spellId) : base(owner, holder: holder, spellId: spellId)
    {
        SpellType = SpellType.Unit;
        AllowMultipleTargets = true;
        TargetRange = 0;
    }

    public bool AllowMultipleTargets { get; protected init; }

    /// <summary>The <see cref="TargetRange"/> of a spell that reaches every unit of the map.</summary>
    public const int UnlimitedRange = -1;

    // The number of a spell without a value for a computer player in the original.
    private const int OriginalNoAIValue = -1;

    public int TargetRange { get; protected init; }
    public int UnitDispelResistance { get; protected init; }

    // What the spell adds to the level of its target for a computer player, and null when it never casts the spell.
    public int? AIValue { get; protected init; }

    // Spells.PAS:1444
    public override void AIPrefetchCastSpellActions(Troop source, AICastSpellActionList actions)
    {
        if (AIValue is not null && source.Owner is Army)
        {
            bool canCast = AIRequestCastSpellExpense(source, budget: CastingManaWithOriginalSlip, mana: ManaUpkeep, upkeep: 0);
            canCast = canCast && source.Owner is Army;
            canCast = canCast && source.CanCastSpell(SpellId).IsAllowed;
            if (canCast && AIRetrieveOptimalTargetUnit(source, targets: source.OwnerUnits) is { } best)
            {
                AICastSpellAction action = CreateCastSpellAction();
                SetupCastSpellAction(source, action);
                action.Priority = best.Priority;
                action.SetOwner(actions);
            }
        }
    }

    // Spells.PAS:1466
    public override bool AIExecuteCastSpellAction(Troop source)
    {
        if (source.CanCastSpell(SpellId).IsAllowed)
        {
            _ = AICastSpellExpenseMade(source, budget: CastingManaWithOriginalSlip, mana: ManaUpkeep, upkeep: 0);
            if (source.CanCastSpellInstantly(SpellId, mana: CastingManaWithOriginalSlip).IsAllowed)
            {
                if (source.Owner is IHeroHolder)
                {
                    return false;
                }
                else if (AIRetrieveOptimalTargetUnit(source, targets: source.OwnerUnits) is { } best)
                {
                    UnitSpellTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
                    tokenEvent.Initialize(SpellId, source, targets: null, mana: CastingManaWithOriginalSlip);
                    tokenEvent.TargetPlayer = PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player));
                    tokenEvent.TargetUnitIds.Add(best.Troop.UnitId);
                    TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(source.Player);
                    tokenControl.AddEvent(tokenEvent);
                    return true;
                }
                else
                {
                    return false;
                }
            }
            else
            {
                if (source.CastingSpellId != SpellId)
                {
                    _ = source.ExecuteStartCasting(SpellId);
                    return true;
                }
                else
                {
                    return true;
                }
            }
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:1355
    public override bool Activate(Troop source)
    {
        _ = base.Activate(source);
        if (CanActivate(source).IsAllowed)
        {
            if (TargetRange == 0)
            {
                if (source.Owner is IHeroHolder)
                {
                    using UnitUserList empty = new(null) { Holder = CreationHolder() };
                    Engine.LocalInput.ChooseSpellTargets(CreateCaster(source, targets: empty.Units));
                }
                else
                {
                    Engine.LocalInput.ChooseSpellTargets(CreateCaster(source, targets: source.OwnerUnits));
                }
            }
            else
            {
                SetupTargetSelection(source, control: Engine.StrategicMap.TargetSelection);
                Engine.StrategicMap.TargetSelection.Activate();
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:1379. A unit spell of the map only (Concealment, Cosmagic Surgery) has no place in a battle. The book of a
    // battle still offers one that the hero prepared before the battle.
    public override Verdict CanActivateCombat(Troop source)
        => SpellControlTypes.Contains(SpellControlTypes.Combat)
            ? base.CanActivateCombat(source)
            : new Verdict.Refused(AbilityRules.TranslateAddedRefusal(Engine, text: GameText.CannotCastSpellInCombatText));

    // Spells.PAS:1385
    public override CombatAction? CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        if (SpellControlTypes.Contains(SpellControlTypes.Combat))
        {
            UnitSpellCombatAction action = new(null) { Holder = CreationHolder(), SpellId = SpellId, SourceId = source.Id, TargetId = target.Id };
            if (chargeMana)
            {
                action.Mana = CastingManaWithOriginalSlip;
            }

            return action;
        }
        else
        {
            return null;
        }
    }

    // Spells.PAS:1218
    public override SpellCombatInfo GetCombatInfo(Troop? source)
        => base.GetCombatInfo(source) with { TargetTypes = CombatTargetTypes.Friend, Range = SpellCombatInfo.UnlimitedRange };

    // Spells.PAS:1226
    public virtual bool ValidTargetUnit(Troop source, Troop target) => true;

    // Spells.PAS:1228
    public virtual TroopSelection ValidateUnitSelection(Troop? source, UnitUserList targets, TroopSelection units)
        => TroopSelection.Of(targets.Units, selected: units.Where(troop => ValidTargetUnit(source!, target: troop)));

    // Spells.PAS:1238
    public virtual void SetupUnitSelectionControl(UnitSpellCaster caster, Troop source, UnitCollection targets)
    {
        caster.CasterUnit = source;
        caster.CasterSpellId = SpellId;
        for (int unitIndex = 0, last = targets.Count - 1; unitIndex <= last; unitIndex++)
        {
            // Concealment lives on an army. Another holder keeps no such record, so none of its
            // troops is concealed.
            if (targets.Holder is not Army holder || !holder.GetUnitConcealedForPlayer(unitIndex, source.Player))
            {
                Troop? troop = targets[unitIndex];
                _ = caster.TargetUnits.AddUnit(troop);
            }
        }

        caster.TargetUnits.SortUnits();
        caster.AllowMultipleTargets = AllowMultipleTargets;
        caster.ValidUnits = TroopSelection.Of(caster.TargetUnits.Units, selected: caster.TargetUnits.Units.Where(troop => ValidTargetUnit(source, target: troop)));
    }

    // Spells.PAS:1254
    public virtual bool CastSpell(Troop source, UnitUserList targets)
    {
        ResetTargetSelection();
        StrategicMap strategicMap = Engine.StrategicMap;
        if (!strategicMap.Players[source.Player].IsBusy)
        {
            UnitSpellTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
            tokenEvent.Initialize(mana: source.CastingMana(this), spellId: SpellId, source: source, targets: targets);
            TokenControl tokenControl = strategicMap.TokenManager.GetTokenControl(source.Player);
            tokenControl.AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // The tests of the target selection and of the window with the units.
    internal override bool AllowsTarget(Troop source, Troop? target, MapCoordinate place)
        => target is { ArmyOwner: { } army } && army.FindArmyHexSprite() is { } party
            && (TargetRange == 0 ? army == source.ArmyOwner : TargetRange == UnlimitedRange || IsInReach(source, place: army.Location, range: TargetRange))
            && (army.Player == source.Player || !Engine.StrategicMap.MapContainer.GetField(party.HexX, party.HexY, party.HexLevel).IsMagicShieldActive())
            && ValidTargetParty(source, party) && ValidTargetUnit(source, target);

    internal override bool CastAt(Troop source, Troop? target, MapCoordinate place)
    {
        using UnitUserList targets = new(null) { Holder = CreationHolder() };
        return targets.AddUnit(target!) && CastSpell(source, targets);
    }

    // Spells.PAS:1344
    public virtual bool ValidTargetParty(Troop source, ArmyHexSprite party) => !party.Army.Status.Contains(ArmyStatuses.FullyConcealed);

    // Spells.PAS:1346
    public virtual void TargetPartySelected(Troop source, ArmyHexSprite party)
    {
        IPlayerInput input = Engine.LocalInput;
        input.ChooseSpellTargets(CreateCaster(source, targets: party.Army.Units));
    }

    private UnitSpellCaster CreateCaster(Troop source, UnitCollection targets)
    {
        UnitSpellCaster caster = new(null) { Holder = CreationHolder() };
        try
        {
            SetupUnitSelectionControl(caster, source, targets: targets);
            return caster;
        }
        catch
        {
            TeardownSequence.RunRelease(name: "spell caster", release: caster.Dispose);
            throw;
        }
    }

    // Spells.PAS:1224
    public virtual bool ExecuteSpell(Troop source, Troop target, int mana, Span<int> data) => false;

    // Spells.PAS:1400
    public virtual UnitSpellCombatAction? CreateCombatAction(CombatObject source, CombatObject target, int mana)
    {
        if (!SpellControlTypes.Contains(SpellControlTypes.Combat))
        {
            return null;
        }

        UnitSpellCombatAction action = new(null) { Holder = CreationHolder(), SpellId = SpellId, SourceId = source.Id, TargetId = target.Id };

        return action;
    }

    // Spells.PAS:1411
    public virtual void ExecuteCombatAction(Battle combat, UnitSpellCombatAction action)
    {
        CombatObject? source = combat.CombatData.FindId(action.SourceId);
        CombatObject? target = combat.CombatData.FindId(action.TargetId);
        if (source is CombatUnit sourceUnit && target is CombatUnit targetUnit)
        {
            if (ExecuteSpell(sourceUnit.Troop, target: targetUnit.Troop, action.Mana, data: action.SpellData))
            {
                if (action.Mana != 0 && combat.Status.Contains(CombatStatuses.Executing))
                {
                    Engine.GamePack.SpellControl[SpellId].CombatCastingDone(source, action.Mana);
                }
            }
        }
    }

    // Source-side mana charge when the target retired before UnitSpellCombatAction executed.
    internal void ExecuteCombatCastingDone(Battle combat, UnitSpellCombatAction action)
    {
        CombatObject? source = combat.CombatData.FindId(action.SourceId);
        if (source is CombatUnit && action.Mana != 0 && combat.Status.Contains(CombatStatuses.Executing))
        {
            Engine.GamePack.SpellControl[SpellId].CombatCastingDone(source, mana: action.Mana);
        }
    }

    // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
    public readonly record struct SpellTarget(Troop Troop, int Priority)
    {
        public bool Equals(SpellTarget other)
            => throw new NotSupportedException("SpellTarget does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("SpellTarget does not support identity hashing on the game thread (issue 417).");
    }

    // Spells.PAS:1422. The target with the highest priority, and null when no unit is a valid target.
    public virtual SpellTarget? AIRetrieveOptimalTargetUnit(Troop source, UnitCollection targets)
    {
        List<SpellTarget> list = [];
        for (int i = 0, last = targets.Count - 1; i <= last; i++)
        {
            if (ValidTargetUnit(source, target: targets[i]) && targets[i].UnitType != UnitType.Machine)
            {
                int targetPriority = targets[i].UnitLevel + (AIValue ?? OriginalNoAIValue);
                list.Add(new SpellTarget(targets[i], Priority: targetPriority));
            }
        }

        if (list.Count == 0)
        {
            return null;
        }

        list.SortDelphiDescending(key: spellTarget => spellTarget.Priority);
        return list[0];
    }

    // Spells.PAS:1269
    public bool OnValidateTarget(TargetSelectionControl control, sbyte x, sbyte y, sbyte mapLevel)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (control.Source is Troop { IsInPlay: true } source)
        {
            if (strategicMap.Visible(x, y, mapLevel: mapLevel, radius: 0))
            {
                ArmyHexSprite? party = strategicMap.MapContainer.GetField(x, y, mapLevel).FindArmyHexSprite();
                return party is not null && (party.Army.Player == source.Player || !strategicMap.MapContainer.GetField(x, y, mapLevel).IsMagicShieldActive()) && ValidTargetParty(source, party);
            }

            return false;
        }

        // The caster left the game. The selection ends and does not refuse the hex.
        ResetTargetSelection();
        return true;
    }

    // Spells.PAS:1289
    public void TargetSelection_Changed(object? sender, TargetSelectionChangedEventArgs e)
    {
        TargetSelectionControl control = (TargetSelectionControl)sender!;
        if (control.Source is Troop { IsInPlay: true } source)
        {
            switch (e.Change)
            {
                case TargetSelectionChange.Deactivated:
                    ResetTargetSelection();
                    break;
                case TargetSelectionChange.Selected:
                    if (control.Target.IsPlaced)
                    {
                        ArmyHexSprite? party = Engine.StrategicMap.MapContainer.GetField(control.Target.X, control.Target.Y, control.Target.MapLevel).FindArmyHexSprite();
                        if (party is not null && ValidTargetParty(source, party))
                        {
                            TargetPartySelected(source, party);
                        }
                    }

                    break;
                case TargetSelectionChange.None:
                case TargetSelectionChange.Activated:
                default:
                    break;
            }
        }
        else
        {
            ResetTargetSelection();
        }
    }

    // Spells.PAS:1310
    public void ResetTargetSelection()
    {
        TargetSelectionControl targetSelectionControl = Engine.StrategicMap.TargetSelection;
        targetSelectionControl.Changed -= TargetSelection_Changed;
        targetSelectionControl.Deactivate();
    }

    // Spells.PAS:1318
    public void SetupTargetSelection(Troop source, TargetSelectionControl control)
    {
        control.Initialize(source);
        control.TargetMode |= TargetSelectionModes.ExternalFloater;
        if (TargetRange != UnlimitedRange)
        {
            control.TargetMode |= TargetSelectionModes.ValidateDistance;
            control.Range = TargetRange;
        }
        else
        {
            control.Range = 0;
        }

        MapCoordinate location = source.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        control.SourceLocation = new MapCoordinate((sbyte)x, (sbyte)y, (sbyte)mapLevel);
        control.Changed += TargetSelection_Changed;
        control.SetValidateTargetHandler(OnValidateTarget);
        string message = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_selectTargetPartyFormat), arguments: [SpellName]);
        control.Text.Text = message;
        control.Title = SpellName;
        control.CancelText = AbilityRules.TranslateResourceString(Engine, text: GameText.CancelText);
        GamePack gamePack = Engine.GamePack;
        control.SourceImage = gamePack.SpellControl[SpellId].CastImages[20]!.GetPreviewImage();
        control.ValidTargetImage = gamePack.SpellControl[SpellId].CastImages[21]!.GetPreviewImage();
        control.InvalidTargetImage = gamePack.SpellControl[SpellId].CastImages[22]!.GetPreviewImage();
    }

    private static readonly string s_selectTargetPartyFormat = "Select target party for %s on map";
}
