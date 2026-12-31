namespace Aow.Game.Tests;

public sealed partial class SmallWindowSurveyTests
{
    // One line for each control: the module, the window, the panels, the control, the fault, and the sizes that have
    // it. No line is ever added. A later item of issue 778 removes the lines of the windows that it repairs.
    private const string KnownFaults = """
        CampaignTransferDialog/TransBookWin/PnlL/LItemPnl/LItem1 covered: 734x372 720x360
        CampaignTransferDialog/TransBookWin/PnlL/LItemPnl/LItem2 covered: 734x372 720x360
        CampaignTransferDialog/TransBookWin/PnlL/LItemPnl/LItem3 covered: 734x372 720x360
        CampaignTransferDialog/TransBookWin/PnlL/LItemPnl/LItem4 covered: 734x372 720x360
        CampaignTransferDialog/TransBookWin/PnlL/LItemPnl/LItemLB covered: 734x372 720x360
        CampaignTransferDialog/TransBookWin/PnlL/LItemPnl/LItemRB covered: 734x372 720x360
        CampaignTransferDialog/TransBookWin/PnlL/LUnitPnl/LUnitLB covered: 734x372 852x393 720x360
        CampaignTransferDialog/TransBookWin/PnlL/LUnitPnl/LUnitRB covered: 734x372 852x393 720x360
        CampaignTransferDialog/TransBookWin/PnlR/RItemPnl/RItem1 covered: 734x372 720x360
        CampaignTransferDialog/TransBookWin/PnlR/RItemPnl/RItem2 covered: 734x372 720x360
        CampaignTransferDialog/TransBookWin/PnlR/RItemPnl/RItem3 covered: 734x372 720x360
        CampaignTransferDialog/TransBookWin/PnlR/RItemPnl/RItem4 covered: 734x372 720x360
        CampaignTransferDialog/TransBookWin/PnlR/RItemPnl/RItemLB covered: 734x372 720x360
        CampaignTransferDialog/TransBookWin/PnlR/RItemPnl/RItemRB covered: 734x372 720x360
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
        FastBattleWindow/FCWin/LCtrlPnl/EndLbl covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/LCtrlPnl/FinalView covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/LCtrlPnl/InitialView covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/LCtrlPnl/PauseBtn covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/LCtrlPnl/PlayBtn covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/LCtrlPnl/SequencePositionSld covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/LCtrlPnl/StartLBl covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/Party1Pnl/Part1Dead covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/Party1Pnl/Party1Bg covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/RCtrlPnl/CloseBut covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/RCtrlPnl/FastLbl covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/RCtrlPnl/NextSeqBtn covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/RCtrlPnl/PrevSeqBtn covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/RCtrlPnl/SequenceSpeedSld covered: 734x372 852x393 720x360
        FastBattleWindow/FCWin/RCtrlPnl/SlowLbl covered: 734x372 852x393 720x360
        FileDialogWindow/FileDialog/SavePnl/SavedInfo covered: 720x360
        HeroUpgradeDialog/Dlg/UpgradePnl/AvailableAbilitiesSort covered: 734x372 852x393 720x360
        HeroUpgradeDialog/Dlg/UpgradePnl/AvailableAbilityCostSort covered: 734x372 852x393 720x360
        HeroUpgradeDialog/Dlg/UpgradePnl/SelectedAbilitiesCostSort covered: 734x372 852x393 720x360
        HeroUpgradeDialog/Dlg/UpgradePnl/SelectedAbilitiesSort covered: 734x372 852x393 720x360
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
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoPlayerPnl/PIFrame/PIStatPnl/PlStatIcn outside: 734x372 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoPlayerPnl/PIFrame/PIStatPnl/PlStatLbl outside: 734x372 852x393 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoPlayerPnl/PIFrame/PIStatPnl/PlStatV outside: 734x372 852x393 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoPlayerPnl/PIFrame/PTypePnl/APlyrIcon outside: 734x372 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoPlayerPnl/PIFrame/PTypePnl/APlyrType outside: 734x372 852x393 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoRacePnl/RIFrame/RAlignPnl/AAlignment outside: 734x372 852x393 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoRacePnl/RIFrame/RAlignPnl/AAlignmentLbl outside: 734x372 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoRacePnl/RIFrame/RIRelPnl/RIRelLbl outside: 734x372 852x393 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoRacePnl/RIFrame/RIRelPnl/RlRelIcn outside: 734x372 852x393 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoRacePnl/RIFrame/RIRelPnl/RlRelV outside: 734x372 852x393 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/RNewActionPnl/AExit outside: 734x372 852x393 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/RNewActionPnl/ASelect outside: 734x372 852x393 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/RSBribePnl/RSBribe2 covered: 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/RSBribePnl/SBGold/SBGoldSlid covered: 734x372 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/RSBribePnl/SBGold/SBGoldV covered: 734x372 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/RSBribePnl/SBMana/SBManaSlid covered: 734x372 720x360
        RelationWindow/RelWin/RelPnl/ActionPnl/RSBribePnl/SBMana/SBManaV covered: 734x372 720x360
        SpellBook/Dlg/Cancel covered: 734x372 852x393 720x360
        SpellBook/Dlg/CombatBtn outside: 734x372 852x393 720x360
        SpellBook/Dlg/GlobalBtn outside: 734x372 852x393 720x360
        SpellBook/Dlg/InfoBtn outside: 734x372 852x393 720x360
        SpellBook/Dlg/UnitBtn outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/CharGenPnl/LeaderTypePnl/CustomBtn outside: 720x360
        TitleWindow/TitleWin/CharGenPnl/LeaderTypePnl/DefaultBtn outside: 720x360
        TitleWindow/TitleWin/CharGenPnl/ScrollTextDB outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/DeadPnl/PyreAnimation outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/FactionPnl/DarkPnl/DBack outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/FactionPnl/DarkPnl/DStart outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/FactionPnl/LightPnl/LBack outside: 734x372 852x393 720x360
        TitleWindow/TitleWin/FactionPnl/LightPnl/LStart outside: 734x372 852x393 720x360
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
