// Translated from GlobalEnchantmentSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

using Aow.Game.Session;

using Aow.Game.World.Map;

using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class AirMasteryEnchantment : GlobalEnchantment
{
    // GlobalEnchantmentSpells.pas:649
    public new const int ClassId = 135_966;

    // GlobalEnchantmentSpells.pas:641
    public AirMasteryEnchantment(CustomNode? owner, EngineObject holder) : base(owner)
    {
        Holder = holder;
        Name = AbilityRules.TranslateResourceString(GetEngine(), text: GameText.AirMasteryText);
        EnchantmentType = GlobalEnchantmentType.None;
        DispelMana = 175;
    }

    // GlobalEnchantmentSpells.pas:654
    public override int GetAIUpkeepPriority() => 1_250;

    // GlobalEnchantmentSpells.pas:679
    public override bool Deactivate(PlayerId? player)
    {
        _ = base.Deactivate(player);
        StrategicMap strategicMap = GetEngine().StrategicMap;
        Player playerLocal = strategicMap.Players.GetPlayers(PlayerIndex);
        strategicMap.Players.GetPlayers(PlayerIndex).MagicControl.SetActiveEnchantments(playerLocal.MagicControl.ActiveEnchantments & ~PlayerEnchantmentTypes.AirMastery);
        // { Original uses Earth. }
        strategicMap.GlobalMagicControl.DecrementDoubleSphereManaCount(MagicSphere.Earth);
        return true;
    }

    // GlobalEnchantmentSpells.pas:659
    public override Verdict CanActivate(PlayerId? player)
    {
        Verdict verdict = base.CanActivate(player);
        return verdict.IsAllowed && GetEngine().StrategicMap.Players.GetPlayers(player).MagicControl.ActiveEnchantments.Contains(PlayerEnchantmentTypes.AirMastery)
            ? new Verdict.Refused(DelphiFormat.Format(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.IsAlreadyActiveFormat), args: [GetName()]))
            : verdict;
    }

    // GlobalEnchantmentSpells.pas:670
    public override bool Activate(PlayerId? player)
    {
        _ = base.Activate(player);
        StrategicMap strategicMap = GetEngine().StrategicMap;
        Player playerLocal = strategicMap.Players.GetPlayers(PlayerIndex);
        strategicMap.Players.GetPlayers(PlayerIndex).MagicControl.SetActiveEnchantments(playerLocal.MagicControl.ActiveEnchantments | PlayerEnchantmentTypes.AirMastery);
        // { Original uses Earth. }
        strategicMap.GlobalMagicControl.IncrementDoubleSphereManaCount(MagicSphere.Earth);
        return true;
    }
}
