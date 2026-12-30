// Translated from GlobalTargetSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class Rejuvenate : GlobalTargetSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Effect;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;

    // GlobalTargetSpells.pas:1074
    public Rejuvenate(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Rejuvenate)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_rejuvenateText);
        BaseManaCost = 5;
        SpellLevel = 1;
        MagicSphere = MagicSphere.Life;
        AboveGroundOnly = true;
    }

    // GlobalTargetSpells.pas:1095
    public override void SetupTargetSelection(Troop source, TargetSelectionControl targetSelection)
    {
        TargetSelectionControl target = targetSelection;
        base.SetupTargetSelection(source, targetSelection: target);
        target.HexNumbers.Clear();
        for (int i = 0, last = HexGeometry.RadiusToHexNumber(3) - 1; i <= last; i++)
        {
            target.HexNumbers.Add(0);
        }
    }

    // GlobalTargetSpells.pas:1107
    public override bool TargetSelected(Troop source, int x, int y, int mapLevel)
    {
        RejuvenateTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
        tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
        tokenEvent.SetLocation(x.TruncateToSByte(), y.TruncateToSByte(), layer: mapLevel.TruncateToSByte());
        TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(source.Player);
        tokenControl.AddEvent(tokenEvent);
        return true;
    }

    // GlobalTargetSpells.pas:1090
    public override bool ValidTargetSelectionMapField(MapField field) => base.ValidTargetSelectionMapField(field) && field.TerrainNumber is >= (sbyte)TerrainType.Desert and <= (sbyte)TerrainType.Wasteland;

    // GlobalTargetSpells.pas:1085
    public override bool ValidTargetMapField(MapField field) => base.ValidTargetMapField(field) && field.TerrainNumber is >= (sbyte)TerrainType.Desert and <= (sbyte)TerrainType.Wasteland;

    private static readonly string s_rejuvenateText = "Rejuvenate";
}
