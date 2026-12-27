// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.World.Structures;

public class ConstructionControl(CustomNode? owner) : EngineObject(owner)
{

    // AoWAb.PAS:5494
    public virtual (string Text, int Gold, int Days) GetInfo(Troop troop)
    {
        string text = "";
        int gold = 0;
        int days = 0;
        return (text, gold, days);
    }

    // AoWAb.PAS:5500
    public virtual Verdict CanConstruct(Troop troop)
    {
        int gold = GetInfo(troop).Gold;
        return GetEngine().StrategicMap.Players.GetPlayers(troop.Player).Gems < gold
            ? new Verdict.Refused(AbilityRules.TranslateResourceString(GetEngine(), S: GameText.NotEnoughGoldText))
            : Verdict.Allow;
    }

    // AoWAb.PAS:5513
    public virtual bool Construct(Troop troop) => false;

    // AoWAb.PAS:5517
    public virtual int Id() => 0;

}
