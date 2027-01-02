// Translated from GlobalTargetSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
namespace Aow.Game.Magic.Spells;

// FCasterID, FCasterPlayer, FAboveGroundOnly CanActivate/Activate and the target predicates
// return Boolean. Procedure declarations retained for shared TSpell and P7 overrides.
// ShowTargetSelection variants: reordered locals, split/inline radius, target with-scope, and
// inline map-field lookup. SetupTargetSelection variants: explicit class local, repeated casts,
// class with-scope, record fields, record with-scope and reversed coordinate local order
public class GlobalTargetSpell : Spell
{
    private PlayerId? _casterPlayer = PlayerId.Independent;

    public bool AboveGroundOnly { get; protected init; }

    // GlobalTargetSpells.pas:439
    public GlobalTargetSpell(CustomNode? owner, EngineObject holder, SpellId spellId) : base(owner, holder: holder, spellId: spellId) => SpellType = SpellType.Global;

    // GlobalTargetSpells.pas:569
    public override Verdict CanActivate(Troop source)
    {
        Verdict verdict = base.CanActivate(source);
        if (verdict.IsAllowed && AboveGroundOnly)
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

    // GlobalTargetSpells.pas:618
    public override bool Activate(Troop source)
    {
        _ = base.Activate(source);
        if (CanActivate(source).IsAllowed)
        {
            _casterPlayer = source.Player;
            SetupTargetSelection(source, Engine.StrategicMap.TargetSelection);
            Engine.StrategicMap.TargetSelection.Activate();
            return true;
        }
        else
        {
            return false;
        }
    }

    // GlobalTargetSpells.pas:445
    public virtual void ShowTargetSelection(TargetSelectionControl target, int hexNumber, int surfaceX, int surfaceY, in LockedSurface lockedSurface)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        MapLevel level = strategicMap.MapContainer.MapLevels[target.Target.MapLevel];
        (int x, int y) = HexGeometry.CenterHexNumberToHex(target.Target.X, target.Target.Y, hexNumber);
        // Issue 518 (docs/specs/deviations.md section 25): Width and Height are off the level. The
        // original test used <= and then read that field.
        if (x >= 0 && y >= 0 && x < level.Width && y < level.Height)
        {
            MapField mapField = level.Field[x, y];
            if (ValidTargetSelectionMapField(mapField))
            {
                int radius = HexGeometry.HexNumberToRadius(hexNumber);
                int intensity = (Math.Abs(((strategicMap.Frame + radius) % 9) - 4) * 20) + 20;
                ImageDraw.Required(target.ImageLibrary, index: 0).ShowBlended(surfaceX - 8, surfaceY, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[intensity]);
            }
            else
            {
                ImageDraw.Required(target.ImageLibrary, index: 1).Show(surfaceX - 8, surfaceY, lockedSurface);
            }
        }
    }

    // GlobalTargetSpells.pas:521
    public virtual void SetupTargetSelection(Troop source, TargetSelectionControl targetSelection)
    {
        targetSelection.Initialize(source);
        targetSelection.TargetMode |= TargetSelectionModes.OwnerDraw | TargetSelectionModes.ValidateDistance | TargetSelectionModes.ExternalFloater;
        MapCoordinate location = source.Location;
        int unitX = location.X;
        int unitY = location.Y;
        int unitLayer = location.MapLevel;
        targetSelection.SourceLocation = new MapCoordinate((sbyte)unitX, (sbyte)unitY, (sbyte)unitLayer);
        targetSelection.Range = 12;
        targetSelection.Changed += TargetSelection_Changed;
        targetSelection.SetShowHandler(ShowTargetSelection);
        string message = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.SelectTargetLocationForOnMapFormat), arguments: [SpellName]);
        targetSelection.Text.Text = message;
        targetSelection.Title = SpellName;
        targetSelection.CancelText = AbilityRules.TranslateResourceString(Engine, text: GameText.CancelText);
        GamePack gamePack = Engine.GamePack;
        targetSelection.SourceImage = gamePack.SpellControl[SpellId].CastImages.ImageSequences[20].GetPreviewImage();
        targetSelection.ValidTargetImage = gamePack.SpellControl[SpellId].CastImages.ImageSequences[21].GetPreviewImage();
        targetSelection.InvalidTargetImage = gamePack.SpellControl[SpellId].CastImages.ImageSequences[22].GetPreviewImage();
    }

    // GlobalTargetSpells.pas:544
    public virtual bool TargetSelected(Troop source, int x, int y, int mapLevel) => false;

    internal override bool AllowsTarget(Troop source, Troop? target, MapCoordinate place)
    {
        _casterPlayer = source.Player;
        return IsInReach(source, place: place, range: MapTargetRange) && ValidTargetSelectionMapField(Engine.StrategicMap.MapContainer.GetField(place.X, place.Y, place.MapLevel));
    }

    internal override bool CastAt(Troop source, Troop? target, MapCoordinate place) => TargetSelected(source, place.X, place.Y, mapLevel: place.MapLevel);

    // GlobalTargetSpells.pas:487
    public virtual bool ValidTargetSelection(TargetSelectionControl targetSelection) => true;

    // GlobalTargetSpells.pas:475
    public virtual bool ValidTargetSelectionMapField(MapField field)
    {
        if (Engine.StrategicMap.ExplorationEnabled && !field.GetExplored(_casterPlayer))
        {
            // Preserve the result for callers.
            return false;
        }

        return true;
    }

    // GlobalTargetSpells.pas:469
    public virtual bool ValidTargetMapField(MapField field) => true;

    // GlobalTargetSpells.pas:492. The recovered view aliases this control.
    public virtual void TargetSelection_Changed(object? sender, TargetSelectionChangedEventArgs e)
    {
        TargetSelectionControl target = (TargetSelectionControl)sender!;
        // The control names the caster until the event that ends the choice is over. The spell outlives the world and
        // keeps no unit of it.
        if (target.Source is not Troop { IsInPlay: true } caster || e.Change == TargetSelectionChange.Deactivated)
        {
            target.Changed -= TargetSelection_Changed;
            target.Deactivate();
        }
        else if (e.Change == TargetSelectionChange.Selected && ValidTargetSelection(target) &&
            TargetSelected(caster, target.Target.X, target.Target.Y, mapLevel: target.Target.MapLevel))
        {
            target.Changed -= TargetSelection_Changed;
            target.Deactivate();
        }
    }
}
