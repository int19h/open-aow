// Translated from GlobalEnchantmentSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

using Aow.Game.Session;

using Aow.Game.World.Map;

using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class WaterMasteryEnchantment : GlobalEnchantment
{
    // GlobalEnchantmentSpells.pas:760
    public new const int ClassId = 135_956;

    // GlobalEnchantmentSpells.pas:752
    public WaterMasteryEnchantment(CustomNode? owner, EngineObject holder) : base(owner)
    {
        Holder = holder;
        Name = AbilityRules.TranslateResourceString(GetEngine(), text: GameText.WaterMasteryText);
        EnchantmentType = GlobalEnchantmentType.None;
        DispelMana = 175;
    }

    // GlobalEnchantmentSpells.pas:765
    public override int GetAIUpkeepPriority() => 1_250;

    // GlobalEnchantmentSpells.pas:791
    public override bool Deactivate(PlayerId? player)
    {
        _ = base.Deactivate(player);
        StrategicMap strategicMap = GetEngine().StrategicMap;
        Player playerLocal = strategicMap.Players.GetPlayers(PlayerIndex);
        strategicMap.Players.GetPlayers(PlayerIndex).MagicControl.SetActiveEnchantments(playerLocal.MagicControl.ActiveEnchantments & ~PlayerEnchantmentTypes.WaterMastery);
        strategicMap.UpdateVisibility();
        // { Original uses Fire for Water Mastery. }
        GetEngine().StrategicMap.GlobalMagicControl.DecrementDoubleSphereManaCount(MagicSphere.Fire);
        return true;
    }

    // GlobalEnchantmentSpells.pas:770
    public override Verdict CanActivate(PlayerId? player)
    {
        Verdict verdict = base.CanActivate(player);
        return verdict.IsAllowed && GetEngine().StrategicMap.Players.GetPlayers(player).MagicControl.ActiveEnchantments.Contains(PlayerEnchantmentTypes.WaterMastery)
            ? new Verdict.Refused(DelphiFormat.Format(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.IsAlreadyActiveFormat), args: [GetName()]))
            : verdict;
    }

    // GlobalEnchantmentSpells.pas:781
    public override bool Activate(PlayerId? player)
    {
        _ = base.Activate(player);
        StrategicMap strategicMap = GetEngine().StrategicMap;
        Player playerLocal = strategicMap.Players.GetPlayers(PlayerIndex);
        strategicMap.Players.GetPlayers(PlayerIndex).MagicControl.SetActiveEnchantments(playerLocal.MagicControl.ActiveEnchantments | PlayerEnchantmentTypes.WaterMastery);
        strategicMap.UpdateVisibility();
        // { Original uses Fire for Water Mastery. }
        GetEngine().StrategicMap.GlobalMagicControl.IncrementDoubleSphereManaCount(MagicSphere.Fire);
        return true;
    }
}
