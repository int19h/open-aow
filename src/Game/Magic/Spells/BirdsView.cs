// Translated from GlobalSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Commands;
using Aow.Game.Draw;

using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Magic.Spells;

// inherited name, spell ID, mana, sphere, level, spell type
public class BirdsView : Spell
{
    public override SpellPurpose Purpose => SpellPurpose.Scout;

    // GlobalSpells.pas:489
    public BirdsView(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.BirdsView)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_birdsViewText);
        SpellType = SpellType.Global;
        BaseManaCost = 5;
        SpellLevel = 1;
        MagicSphere = MagicSphere.Air;
    }

    // GlobalSpells.pas:505
    public override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        _ = base.ExecuteTokenEvent(tokenEvent, source, executeCount);
        CastingDone(source, mana: tokenEvent.EventMana);
        MapCoordinate location = source.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        if (Engine.StrategicMap.SeatedPlayer == source.Player)
        {
            BirdsViewHexSprite birdsViewHexSprite = new(null) { Holder = CreationHolder() };
            birdsViewHexSprite.StartAnimation(x, y, layer: mapLevel, radius: 14);
        }

        _ = Engine.StrategicMap.ExploreArea(x, y, mapLevel, source.Player, range: 14);
        return false;
    }

    // GlobalSpells.pas:500
    public override bool IsEnabled => Engine.StrategicMap.ExplorationEnabled;

    // GlobalSpells.pas:518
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

    // GlobalSpells.pas:534
    public override bool Activate(Troop source)
    {
        _ = base.Activate(source);
        if (CanActivate(source).IsAllowed && !Engine.StrategicMap.Players[source.Player].IsBusy)
        {
            SpellTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
            tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
            TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(source.Player);
            tokenControl.AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    private static readonly string s_birdsViewText = "Bird's View";
}
