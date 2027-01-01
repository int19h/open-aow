// Translated from Storms.pas.
using Aow.Engine.Nodes;
using Aow.Game.AI;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw.Animations;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

// targeting storm, caster
public class StormSpell : Spell
{
    public override SpellPurpose Purpose => SpellPurpose.Strike;

    // Storms.pas:889. The cast is worth it when net damage exceeds this share of the mana cost.
    private const double DamageWorthManaShare = 0.75;

    // Storms.pas:890. Priority is this much for each point of net damage, plus this base.
    private const int PriorityPerDamage = 5;
    private const int StormPriorityBase = 750;

    private Storm? _targetStorm;

    // Storms.pas:762
    public StormSpell(CustomNode? owner, EngineObject holder, SpellId spellId) : base(owner, holder: holder, spellId: spellId) => SpellType = SpellType.Global;

    // Storms.pas:888
    public override void AIPrefetchCastSpellActions(Troop source, AICastSpellActionList actions)
    {
        if (AIRequestCastSpellExpense(source, budget: CastingManaWithOriginalSlip, mana: 0, upkeep: 0))
        {
            if (AICastSpellPriority(source) is { } priority)
            {
                AICastSpellAction action = CreateCastSpellAction();
                SetupCastSpellAction(source, action);
                action.Priority = priority;
                action.SetOwner(actions);
            }
        }
    }

    // Storms.pas:906
    public override bool AIExecuteCastSpellAction(Troop source)
    {
        bool result;
        if (AICastSpellPriority(source) is not null)
        {
            _ = AICastSpellExpenseMade(source, budget: CastingManaWithOriginalSlip, mana: ManaUpkeep, upkeep: 0);
            if (source.CanCastSpellInstantly(SpellId, mana: CastingManaWithOriginalSlip).IsAllowed)
            {
                MapCoordinate location = source.Location;
                int x = location.X;
                int y = location.Y;
                int mapLevel = location.MapLevel;
                Storm storm = CreateStorm();
                if (storm.GetBestTarget(source.Player, x, y, mapLevel, range: 12) is ({ } target, _))
                {
                    _ = ExecuteStormSpell(source, target.X, target.Y, mapLevel: target.MapLevel);
                    result = true;
                }
                else
                {
                    result = false;
                }

                storm.Dispose();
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

        return result;
    }

    // Storms.pas:809
    public override Verdict CanActivate(Troop source)
    {
        Verdict verdict = base.CanActivate(source);
        if (verdict.IsAllowed)
        {
            MapCoordinate location = source.Location;
            _ = location.X;
            _ = location.Y;
            int mapLevel = location.MapLevel;
            if (mapLevel != 0)
            {
                return new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: GameText.CannotCastSpellInUndergroundText));
            }
        }

        return verdict;
    }

    // Storms.pas:825
    public override bool Activate(Troop source)
    {
        _ = base.Activate(source);
        if (CanActivate(source).IsAllowed)
        {
            MapCoordinate location = source.Location;
            int x = location.X;
            int y = location.Y;
            int mapLevel = location.MapLevel;
            TargetSelectionControl selection = Engine.StrategicMap.TargetSelection;
            _targetStorm = CreateStorm();
            // The original names the spell as the source, so the selection does not end with the caster
            // (deviations.md section 141).
            selection.Initialize(source);
            selection.TargetMode |= TargetSelectionModes.ValidateDistance | TargetSelectionModes.ExternalFloater;
            selection.SourceLocation = new MapCoordinate((sbyte)x, (sbyte)y, (sbyte)mapLevel);
            Engine.StrategicMap.MakeVisible(x, y, mapLevel, radius: 5);
            string name = _targetStorm.Name();
            string message = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.SelectTargetLocationForOnMapFormat), arguments: [name]);
            selection.Text.Text = message;
            selection.Title = SpellName;
            selection.CancelText = AbilityRules.TranslateResourceString(Engine, text: GameText.CancelText);
            selection.Range = 12;
            selection.Changed += TargetSelection_Changed;
            GamePack gamePack = Engine.GamePack;
            selection.SourceImage = gamePack.SpellControl[SpellId].CastImages.ImageSequences[20].GetPreviewImage();
            selection.ValidTargetImage = gamePack.SpellControl[SpellId].CastImages.ImageSequences[21].GetPreviewImage();
            selection.InvalidTargetImage = gamePack.SpellControl[SpellId].CastImages.ImageSequences[22].GetPreviewImage();
            selection.Activate();
            _targetStorm.UpdateTargetSelection(Engine.StrategicMap.TargetSelection);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Storms.pas:156
    public virtual Storm CreateStorm() => throw AbstractErrorException.Create("Abstract Error");

    internal override bool AllowsTarget(Troop source, Troop? target, MapCoordinate place) => IsInReach(source, place: place, range: MapTargetRange);

    internal override bool CastAt(Troop source, Troop? target, MapCoordinate place) => ExecuteStormSpell(source, place.X, place.Y, mapLevel: place.MapLevel);

    // Storms.pas:768
    public virtual bool ExecuteStormSpell(Troop source, int x, int y, int mapLevel)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (!strategicMap.Players[source.Player].IsBusy)
        {
            StormSpellTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
            tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
            tokenEvent.Location = new MapCoordinate((sbyte)x, (sbyte)y, (sbyte)mapLevel);
            TokenControl tokenEventControl = strategicMap.TokenManager.GetTokenControl(source.Player);
            tokenEventControl.AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Storms.pas:860. The priority of the cast for a computer player, and null when it does not cast.
    public virtual int? AICastSpellPriority(Troop source)
    {
        int? result;
        if (CanActivate(source).IsAllowed)
        {
            result = null;
            MapCoordinate location = source.Location;
            int x = location.X;
            int y = location.Y;
            int mapLevel = location.MapLevel;
            if (mapLevel == 0)
            {
                Storm storm = CreateStorm();
                if (storm.GetBestTarget(source.Player, x, y, mapLevel, range: 12) is (_, { } info))
                {
                    int damage = info.EnemyDamage - info.FriendlyDamage;
                    if ((double)(CastingManaWithOriginalSlip * DamageWorthManaShare) < damage)
                    {
                        result = (damage * PriorityPerDamage) + StormPriorityBase;
                    }
                }

                storm.Dispose();
            }
        }
        else
        {
            return null;
        }

        return result;
    }

    // Storms.pas:786
    public void TargetSelection_Changed(object? sender, TargetSelectionChangedEventArgs e)
    {
        TargetSelectionControl selection = (TargetSelectionControl)sender!;
        switch (e.Change)
        {
            case TargetSelectionChange.Deactivated:
                Storm? targetStorm = _targetStorm;
                _targetStorm = null;
                selection.Changed -= TargetSelection_Changed;
                targetStorm?.Dispose();
                break;
            case TargetSelectionChange.Selected:
                // A refused target leaves the choice open, and the next click counts (deviations.md section 181).
                // The control names the caster while the choice is open. The spell outlives the world and keeps no unit of it.
                Troop source = (Troop)selection.Source!;
                if (source.HasLeftGame || ExecuteStormSpell(source, selection.Target.X, selection.Target.Y, mapLevel: selection.Target.MapLevel))
                {
                    selection.Deactivate();
                }

                break;
            case TargetSelectionChange.None:
            case TargetSelectionChange.Activated:
            default:
                break;
        }
    }
}
