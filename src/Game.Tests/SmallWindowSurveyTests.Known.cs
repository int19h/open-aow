namespace Aow.Game.Tests;

public sealed partial class SmallWindowSurveyTests
{
    // One line for each control: the module, the window, the panels, the control, the fault, and the sizes that have
    // it. No line is ever added. A later item of issue 778 removes the lines of the windows that it repairs.
    private const string KnownFaults = """
        FileDialogWindow/FileDialog/SavePnl/SavedInfo covered: 720x360
        HeroUpgradeDialog/Dlg/UpgradePnl/AvailableAbilitiesSort covered: 734x372 852x393 720x360
        HeroUpgradeDialog/Dlg/UpgradePnl/AvailableAbilityCostSort covered: 734x372 852x393 720x360
        HeroUpgradeDialog/Dlg/UpgradePnl/SelectedAbilitiesCostSort covered: 734x372 852x393 720x360
        HeroUpgradeDialog/Dlg/UpgradePnl/SelectedAbilitiesSort covered: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/ButtonPnl/ClearBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/ButtonPnl/DefaultBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/ButtonPnl/NextBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/ButtonPnl/PrevBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/AbilityPnl/UAbilities outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase2Pnl/AddAbility outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase2Pnl/AvailableAbilities outside: 734x372 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase2Pnl/AvailableAbilitiesCost outside: 734x372 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase2Pnl/RemoveAbility outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase2Pnl/SelectedAbilities outside: 734x372 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase2Pnl/SelectedAbilitiesCost outside: 734x372 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase3Pnl/SphereSelectionPnl/Sel1 outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase3Pnl/SphereSelectionPnl/Sel2 outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase3Pnl/SphereSelectionPnl/Sel3 outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase3Pnl/SphereSelectionPnl/Sel4 outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase3Pnl/SphereSelectionPnl/Sel5 outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase3Pnl/SphereSelectionPnl/Sel6 outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/LeaderPnl/Phase3Pnl/SphereSelectionPnl/Sel7 outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/ExitGame outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/PickScenarioBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/PreferredRaceCB outside: 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/StartBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SidesPnl/ChatPnl/ChatEdit outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SidesPnl/ChatPnl/ChatFogPnl outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SidesPnl/ChatPnl/ChatMemo outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SidesPnl/ChatPnl/ConnectionPnl/EjectBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SidesPnl/ChatPnl/ConnectionPnl/MakeHostBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SidesPnl/ChatPnl/ConnectionPnl/PingList outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SidesPnl/ChatPnl/ConnectionPnl/PlayerList outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/ScenSetupPnl/SidesPnl/ChatPnl/ConnectionPnl/PreferredRaceList outside: 734x372 852x393 720x360
        """;
}
