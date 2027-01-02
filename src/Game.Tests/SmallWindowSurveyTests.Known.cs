namespace Aow.Game.Tests;

public sealed partial class SmallWindowSurveyTests
{
    // One line for each control: the module, the window, the panels, the control, the fault, and the sizes that have
    // it. The ornament in front of the picture of a city ends behind the panel below the picture on a very low image. The
    // game never shows StatusGlow. SlotBack and ItemPic are the picture behind the slots of the body, which goes up with
    // them below the tabs. An upright image surveys the same fixed layouts without giving them their opening content.
    private const string KnownFaults = """
        CampaignTransferDialog/TransBookWin/PnlL/LHeroPnl/LHero3 covered: 516x688 640x860 1032x1376
        CampaignTransferDialog/TransBookWin/PnlL/LItemPnl/LItem3 covered: 516x688 640x860 1032x1376
        CampaignTransferDialog/TransBookWin/PnlL/LUnitPnl/LUnit3 covered: 516x688 640x860 1032x1376
        CampaignTransferDialog/TransBookWin/PnlR/RHeroPnl/RHero3 covered: 516x688
        CampaignTransferDialog/TransBookWin/PnlR/RItemPnl/RItem3 covered: 516x688
        CampaignTransferDialog/TransBookWin/PnlR/RUnitPnl/RUnit3 covered: 516x688
        CityScreen/Dlg/ActivityPnl/P10CB outside: 516x688 640x860 1032x1376
        CityScreen/Dlg/ActivityPnl/P11CB outside: 516x688 640x860 1032x1376
        CityScreen/Dlg/ActivityPnl/P12CB outside: 516x688 640x860 1032x1376
        CityScreen/Dlg/ActivityPnl/SepBar outside: 516x688 640x860 1032x1376
        CityScreen/Dlg/InfoPnl/IIPnl/IncomeGoldMemo covered: 516x688 640x860 1032x1376
        CityScreen/Dlg/InfoPnl/IPPnl/IPVSB covered: 516x688 640x860 1032x1376
        CityScreen/Dlg/InfoPnl/InfoSep outside: 516x688 640x860 1032x1376
        CityScreen/Dlg/MapView outside: 516x688 640x860 1032x1376
        CityScreen/Dlg/Oval covered: 640x320
        CityScreen/Dlg/Oval outside: 516x688 640x860 1032x1376
        CityScreen/Dlg/RightPnl/AoWFrame1 covered: 516x688 640x860 1032x1376
        CityScreen/Dlg/RightPnl/CityBtn1 covered: 516x688 640x860 1032x1376
        CityScreen/Dlg/RightPnl/CityBtn3 covered: 516x688 640x860 1032x1376
        CityScreen/Dlg/RightPnl/PNext covered: 516x688 640x860 1032x1376
        CityScreen/Dlg/RightPnl/PPrev covered: 516x688 640x860 1032x1376
        FastBattleWindow/FCWin/RCtrlPnl/NextSeqBtn covered: 516x688 640x860 1032x1376
        FastBattleWindow/FCWin/RCtrlPnl/PrevSeqBtn covered: 516x688 640x860 1032x1376
        FastBattleWindow/FCWin/RCtrlPnl/SlowLbl covered: 516x688 640x860 1032x1376
        FastBattleWindow/FCWin/RShieldUser outside: 516x688 640x860 1032x1376
        ProductionScreen/Dlg/ActivityPnl/SepBar outside: 516x688 640x860 1032x1376
        ProductionScreen/Dlg/ActivityPnl/UnitPnl/UCostPnl/CostFr/UCost covered: 516x688 640x860 1032x1376
        ProductionScreen/Dlg/ActivityPnl/UnitPnl/UCostPnl/TurnsFr/TurnsLbl covered: 516x688 640x860 1032x1376
        ProductionScreen/Dlg/ActivityPnl/UnitPnl/UCostPnl/TurnsFr/UTurns covered: 516x688 640x860 1032x1376
        ProductionScreen/Dlg/InfoPnl/InfoSep outside: 516x688 640x860 1032x1376
        ProductionScreen/Dlg/InfoPnl2/ActiveActionPnl/CurrentActionImage covered: 516x688 640x860 1032x1376
        ProductionScreen/Dlg/MapView outside: 516x688 640x860 1032x1376
        ProductionScreen/Dlg/Oval outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoPlayerPnl/PIFrame/PIStatPnl/PlStatIcn outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/ActionPnl/LInfoPlayerPnl/PIFrame/PTypePnl/APlyrIcon outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/ActionPnl/RMsgEditPnl/MsgLbl outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/ActionPnl/RMsgRecPnl/RMCancelBtn outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/ActionPnl/RMsgRecPnl/RMReplyBtn covered: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/ActionPnl/RSBribePnl/SBGold/SBGoldIcn covered: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/ActionPnl/RSBribePnl/SBGold/SBGoldSlid covered: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/ActionPnl/RSBribePnl/SBGold/SBGoldV covered: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/ActionPnl/RSBribePnl/SBIcon covered: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/P10CB outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/P10I outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/P11CB outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/P11I outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/P12CB outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/P12I outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/R10CB outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/R10I outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/R11CB outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/R11I outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/R12CB outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/R12I outside: 516x688 640x860 1032x1376
        RelationWindow/RelWin/RelPnl/StatusGlow covered: 640x320
        TitleWindow/TitleWin/DeadPnl/PyreAnimation outside: 516x688
        TitleWindow/TitleWin/FactionPnl/LightPnl/LName outside: 516x688
        TitleWindow/TitleWin/FactionPnl/LightPnl/LStart outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/ButtonPnl/NextBtn outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/AbilityPnl/UAbilities outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/LeaderLbl outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/LeaderName outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/MainFace outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/MainFaceFr outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/SideNameLbl outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/StatPnl/UStatP1/UAttack outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/StatPnl/UStatP1/UDefense outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/StatPnl/UStatP1/UMoves outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/StatPnl/UStatP2/UDamage outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/StatPnl/UStatP2/UHits outside: 516x688
        TitleWindow/TitleWin/LeaderPnl/LMainPnl/StatPnl/UStatP2/UResistance outside: 516x688
        TitleWindow/TitleWin/ResultsPnl/ExitBtn outside: 516x688
        TitleWindow/TitleWin/ResultsPnl/FaceGrid outside: 516x688
        TitleWindow/TitleWin/ResultsPnl/P10CB outside: 516x688
        TitleWindow/TitleWin/ResultsPnl/P11CB outside: 516x688
        TitleWindow/TitleWin/ResultsPnl/P12CB outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/PlayerNameLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/AOWLabel1 outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/AlliedVictoryCB outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/AlliedVictoryLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/AlwaysViewTCCB outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/AlwaysViewTCLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/CustomizeLeaders outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/CustomizeLeadersLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/DurFr outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/DurationLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/ExitGame outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/Exploration outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/ExplorationLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/LFr outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/LeadersOnMapCB outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/MiscLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/PickScenarioBtn outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/PlayModeCB outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/PreferredRaceCB outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/PreferredRaceLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/StartBtn outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/TacticalCombatCB outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/TacticalCombatLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/TurnLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/TurnTimeLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/TurnTimeSl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/TurnTimeVal outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/TurnsLbl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/TurnsSl outside: 516x688
        TitleWindow/TitleWin/ScenSetupPnl/SettingsPnl/TurnsVal outside: 516x688
        TitleWindow/TitleWin/WorldPnl/InfoPnl/Burbatak outside: 516x688
        TitleWindow/TitleWin/WorldPnl/InfoPnl/ElvenC outside: 516x688
        TitleWindow/TitleWin/WorldPnl/InfoPnl/IoLG outside: 516x688
        TitleWindow/TitleWin/WorldPnl/InfoPnl/Pass outside: 516x688
        TitleWindow/TitleWin/WorldPnl/InfoPnl/VoW outside: 516x688
        TitleWindow/TitleWin/WorldPnl/QuitBtn outside: 516x688
        TitleWindow/TitleWin/WorldPnl/SetBtn outside: 516x688
        TitleWindow/TitleWin/WorldPnl/ShowBtn outside: 516x688
        UnitWindow/UnitWin/T3Panel/ItemUsePnl/ItemPic outside: 640x320
        UnitWindow/UnitWin/T3Panel/SlotBack outside: 640x320
        """;
}
