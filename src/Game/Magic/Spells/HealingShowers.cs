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

public class HealingShowers : GlobalTargetSpell
{
    public override SpellPurpose Purpose => SpellPurpose.MendArea;

    // GlobalTargetSpells.pas:2277
    public HealingShowers(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.HealingShowers)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_healingShowersText);
        BaseManaCost = 5;
        SpellLevel = 3;
        MagicSphere = MagicSphere.Water;
    }

    // GlobalTargetSpells.pas:2295
    public override void SetupTargetSelection(Troop source, TargetSelectionControl targetSelection)
    {
        TargetSelectionControl target = targetSelection;
        base.SetupTargetSelection(source, targetSelection: target);
        target.HexNumbers.Clear();
        for (int i = 0, last = HexGeometry.RadiusToHexNumber(2) - 1; i <= last; i++)
        {
            target.HexNumbers.Add(0);
        }
    }

    // GlobalTargetSpells.pas:2308
    public override bool TargetSelected(Troop source, int x, int y, int mapLevel)
    {
        HealingShowersTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
        tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
        tokenEvent.SetLocation(x.TruncateToSByte(), y.TruncateToSByte(), layer: mapLevel.TruncateToSByte());
        TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(source.Player);
        tokenControl.AddEvent(tokenEvent);
        return true;
    }

    private static readonly string s_healingShowersText = "Healing Showers";
}
