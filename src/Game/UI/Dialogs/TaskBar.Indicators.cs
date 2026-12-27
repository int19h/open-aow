using Aow.Game.Session;

namespace Aow.Game.UI.Dialogs;

public sealed partial class TaskBar
{
    // Original writes Alignment.RightOffset and FAligned
    public void UpdatePlayerIndicator()
    {
        World.Map.StrategicMap strategicMap = UI.Engine.StrategicMap;
        int count = strategicMap.Players.Count(static player => player.Status == PlayerStatus.Playing);

        PlayerIndicatorFrame.WinWidth = (count * 5) + 4;
        PlayerIndicatorFrame.Aligned = false;
        WorldMessageEdit.Alignment.RightOffset = PlayerIndicatorFrame.WinWidth + 278;
        WorldMessageEdit.Aligned = false;
    }

    // The companion routine at 00457584 sizes the tactical indicator and message field.
    public void UpdateCombatPlayerIndicator()
    {
        int count = UI.Engine.CombatMap.Players.GetCount();
        CombatPlayerIndicatorFrame.WinWidth = (count * 5) + 4;
        CombatPlayerIndicatorFrame.Aligned = false;
        CombatMessageEdit.Alignment.RightOffset = CombatPlayerIndicatorFrame.WinWidth + 278;
        CombatMessageEdit.Aligned = false;
    }
}
