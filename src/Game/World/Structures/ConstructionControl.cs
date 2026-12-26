// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.World.Structures;

public class ConstructionControl(CustomNode? owner) : EngineObject(owner)
{

    // AoWAb.PAS:5494
    public virtual void GetInfo(Troop troop, out string text, out int gold, out int days)
    {
        text = "";
        gold = 0;
        days = 0;
    }

    // AoWAb.PAS:5500
    public virtual Verdict CanConstruct(Troop troop)
    {
        GetInfo(troop, text: out _, out int gold, days: out _);
        return GetEngine().StrategicMap.Players.GetPlayers(troop.Player).Gems < gold
            ? new Verdict.Refused(AbilityRules.TranslateResourceString(GetEngine(), S: GameText.NotEnoughGoldText))
            : Verdict.Allow;
    }

    // AoWAb.PAS:5513
    public virtual bool Construct(Troop troop) => false;

    // AoWAb.PAS:5517
    public virtual int Id() => 0;

}
