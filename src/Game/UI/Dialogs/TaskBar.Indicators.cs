using Aow.Game.Session;

namespace Aow.Game.UI.Dialogs;

public sealed partial class TaskBar
{
    // The indicator has a flag for each player, and a mark below the flag of the player who has the turn.
    private const int PlayerColumnWidth = 5;
    private const int IndicatorFrameColumns = 4;
    private const int FlagLeft = 3;
    private const int FlagTop = 2;
    private const int CurrentPlayerMarkLeft = 2;
    private const int CurrentPlayerMarkTop = 11;

    // The field for messages ends where the indicator starts. These columns are the rest of the bar on the right.
    private const int ColumnsRightOfIndicator = 278;

    // Original writes Alignment.RightOffset and FAligned
    public void UpdatePlayerIndicator()
    {
        World.Map.StrategicMap strategicMap = UI.Engine.StrategicMap;
        int count = strategicMap.Players.Count(static player => player.Status == PlayerStatus.Playing);

        PlayerIndicatorFrame.WinWidth = (count * PlayerColumnWidth) + IndicatorFrameColumns;
        PlayerIndicatorFrame.Aligned = false;
        WorldMessageEdit.Alignment.RightOffset = PlayerIndicatorFrame.WinWidth + ColumnsRightOfIndicator;
        WorldMessageEdit.Aligned = false;
    }

    // The companion routine at 00457584 sizes the tactical indicator and message field.
    public void UpdateCombatPlayerIndicator()
    {
        int count = UI.Engine.CombatMap.Players.Count;
        CombatPlayerIndicatorFrame.WinWidth = (count * PlayerColumnWidth) + IndicatorFrameColumns;
        CombatPlayerIndicatorFrame.Aligned = false;
        CombatMessageEdit.Alignment.RightOffset = CombatPlayerIndicatorFrame.WinWidth + ColumnsRightOfIndicator;
        CombatMessageEdit.Aligned = false;
    }
}
