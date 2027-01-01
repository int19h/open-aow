namespace Aow.Game.Tests;

public sealed partial class SmallWindowSurveyTests
{
    // One line for each control: the module, the window, the panels, the control, the fault, and the sizes that have
    // it. The ornament in front of the picture of a city ends behind the panel below the picture on a very low image. The
    // game never shows StatusGlow. SlotBack and ItemPic are the picture behind the slots of the body, which goes up with
    // them below the tabs.
    private const string KnownFaults = """
        CityScreen/Dlg/Oval covered: 640x320
        RelationWindow/RelWin/RelPnl/StatusGlow covered: 640x320
        UnitWindow/UnitWin/T3Panel/ItemUsePnl/ItemPic outside: 640x320
        UnitWindow/UnitWin/T3Panel/SlotBack outside: 640x320
        """;
}
