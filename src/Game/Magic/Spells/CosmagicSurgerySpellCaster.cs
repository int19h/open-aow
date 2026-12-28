// Translated from UnitSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Magic.Spells;

// replacement face index, target unit
public class CosmagicSurgerySpellCaster(CustomNode? owner) : SpellCaster(owner)
{
    public override SpellCasterView InputView => SpellCasterView.CosmagicSurgery;

    public int FaceIndex { get; set; }
    public Troop? Target { get; set; }

    public override bool Valid() => base.Valid() && Target is { IsInPlay: true };

    // UnitSpells.pas:875
    public override bool Cast()
    {
        GetEngine().GamePack.SpellControl.GetSpell<UnitSpell>(SpellId.CosmagicSurgery).ResetTargetSelection();
        StrategicMap strategicMap = GetEngine().StrategicMap;
        // CanCast refuses a caster and a target that left the game.
        if (Source is { } source && Target is { } target && CanCast().IsAllowed && !strategicMap.Players.GetPlayers(source.Player).GetBusy())
        {
            UnitSpellTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
            Spell? spell = GetEngine().GamePack.SpellControl[SpellId.CosmagicSurgery];
            tokenEvent.Initialize(CasterSpellId, source, targets: null, mana: spell.GetCastingManaWithOriginalSlip());
            tokenEvent.TargetUnitIds.Add(target.UnitId);
            tokenEvent.SpellData[0] = FaceIndex;
            tokenEvent.TargetPlayer = PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(target.Player));
            TokenControl tokenControl = strategicMap.TokenManager.GetTokenControl(source.Player);
            tokenControl.AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }
}
