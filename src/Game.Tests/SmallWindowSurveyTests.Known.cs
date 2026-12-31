namespace Aow.Game.Tests;

public sealed partial class SmallWindowSurveyTests
{
    // One line for each control: the module, the window, the panels, the control, the fault, and the sizes that have
    // it. No line is ever added. A later item of issue 778 removes the lines of the windows that it repairs.
    private const string KnownFaults = """
        CityScreen/Dlg/ActivityPnl/UnitPnl/UCostPnl/CostFr/CostLbl outside: 720x360
        CityScreen/Dlg/ActivityPnl/UnitPnl/UCostPnl/CostFr/UCost outside: 734x372 852x393 720x360
        CityScreen/Dlg/ActivityPnl/UnitPnl/UCostPnl/TurnsFr/TurnsLbl outside: 720x360
        CityScreen/Dlg/ActivityPnl/UnitPnl/UCostPnl/TurnsFr/UTurns outside: 734x372 852x393 720x360
        CityScreen/Dlg/ActivityPnl/UnitPnl/UStatPnl/UInfoFr/UAlignment outside: 734x372 852x393 720x360
        CityScreen/Dlg/ActivityPnl/UnitPnl/UStatPnl/UInfoFr/ULevel outside: 734x372 852x393 720x360
        CityScreen/Dlg/ActivityPnl/UpgradePnl/UpgCostPnl/UpgCostFr/UpgCostLbl covered: 734x372 852x393 720x360
        CityScreen/Dlg/ActivityPnl/UpgradePnl/UpgCostPnl/UpgCostFr/UpgradeCost covered: 734x372 720x360
        CityScreen/Dlg/ActivityPnl/UpgradePnl/UpgradeLbl covered: 734x372 852x393 720x360
        CityScreen/Dlg/ActivityPnl/UpgradePnl/UpgradeMemoFr/UpgradeMemo covered: 720x360
        CityScreen/Dlg/InfoPnl/IPPnl/IPVSB outside: 734x372 720x360
        FileDialogWindow/FileDialog/SavePnl/SavedInfo covered: 720x360
        ProductionScreen/Dlg/ActivityPnl/UnitPnl/UCostPnl/CostFr/CostLbl outside: 720x360
        ProductionScreen/Dlg/ActivityPnl/UnitPnl/UCostPnl/CostFr/UCost outside: 734x372 852x393 720x360
        ProductionScreen/Dlg/ActivityPnl/UnitPnl/UCostPnl/TurnsFr/TurnsLbl outside: 720x360
        ProductionScreen/Dlg/ActivityPnl/UnitPnl/UCostPnl/TurnsFr/UTurns outside: 734x372 852x393 720x360
        ProductionScreen/Dlg/ActivityPnl/UnitPnl/UStatPnl/UInfoFr/UAlignment outside: 734x372 852x393 720x360
        ProductionScreen/Dlg/ActivityPnl/UnitPnl/UStatPnl/UInfoFr/ULevel outside: 734x372 852x393 720x360
        ProductionScreen/Dlg/ActivityPnl/UpgradePnl/UpgCostPnl/UpgCostFr/UpgCostLbl outside: 720x360
        ProductionScreen/Dlg/ActivityPnl/UpgradePnl/UpgCostPnl/UpgCostFr/UpgradeCost outside: 734x372 852x393 720x360
        ProductionScreen/Dlg/ActivityPnl/UpgradePnl/UpgCostPnl/UpgTurnsFr/UpgTurnsLbl outside: 720x360
        ProductionScreen/Dlg/ActivityPnl/UpgradePnl/UpgCostPnl/UpgTurnsFr/UpgradeTurns outside: 734x372 852x393 720x360
        ProductionScreen/Dlg/InfoPnl2/QueueInfo/QueueLbl covered: 734x372
        ProductionScreen/Dlg/QueuePnl/QueueLB covered: 734x372 720x360
        ProductionScreen/Dlg/RightPnl/MainBtn1 covered: 720x360
        TitleWindow/TitleWin/CharGenPnl/LeaderTypePnl/CustomBtn outside: 720x360
        TitleWindow/TitleWin/CharGenPnl/LeaderTypePnl/DefaultBtn outside: 720x360
        TitleWindow/TitleWin/CharGenPnl/ScrollTextDB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/DeadPnl/PyreAnimation outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/FactionPnl/DarkPnl/DBack outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/FactionPnl/DarkPnl/DStart outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/FactionPnl/LightPnl/LBack outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/FactionPnl/LightPnl/LStart outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/ContinueBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/ExitBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/FaceGrid outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/LoadBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P10CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P11CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P12CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P1CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P2CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P3CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P4CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P5CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P6CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P7CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P8CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ResultsPnl/P9CB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/WorldPnl/InfoPnl/Ally1Pnl outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/WorldPnl/InfoPnl/Ally2Pnl outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/WorldPnl/InfoPnl/Ally3Pnl outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/WorldPnl/InfoPnl/Azrac outside: 734x372 720x360
        TitleWindow/TitleWin/WorldPnl/InfoPnl/Frame/AlliesLnl outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/WorldPnl/InfoPnl/HeroPnl outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/WorldPnl/QuitBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/WorldPnl/SetBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/WorldPnl/ShowBtn outside: 734x372 852x393 720x360
        UnitWindow/UnitWin/T2Panel/T2Alignnl/AlFr covered: 720x360
        UnitWindow/UnitWin/T2Panel/T2RelPnl/RelFr covered: 720x360
        UnitWindow/UnitWin/T2Panel/T2RelPnl/RelRing covered: 734x372 720x360
        UnitWindow/UnitWin/T2Panel/T2TypePnl/TypeFr covered: 720x360
        UnitWindow/UnitWin/T3Panel/BP3 outside: 720x360
        UnitWindow/UnitWin/T3Panel/BP4 outside: 734x372 852x393 720x360
        UnitWindow/UnitWin/T3Panel/BP7 outside: 720x360
        UnitWindow/UnitWin/T3Panel/BP8 outside: 734x372 852x393 720x360
        UnitWindow/UnitWin/T3Panel/Gnd1 outside: 734x372 852x393 720x360
        UnitWindow/UnitWin/T3Panel/Gnd2 outside: 734x372 852x393 720x360
        UnitWindow/UnitWin/T3Panel/Gnd3 outside: 734x372 852x393 720x360
        UnitWindow/UnitWin/T3Panel/Gnd4 outside: 734x372 852x393 720x360
        UnitWindow/UnitWin/T3Panel/Gnd5 outside: 734x372 852x393 720x360
        UnitWindow/UnitWin/T3Panel/GndLbl outside: 720x360
        UnitWindow/UnitWin/T3Panel/ItemUsePnl/ItemPic outside: 734x372 852x393 720x360
        UnitWindow/UnitWin/T3Panel/SlotBack outside: 734x372 852x393 720x360
        """;
}
