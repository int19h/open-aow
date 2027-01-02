using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;

namespace Aow.Game.Tests;

public sealed partial class SmallWindowSurveyTests
{
    private static readonly (int Width, int Height)[] s_portraitImages = [(516, 688), (640, 860), (1_032, 1_376)];

    [InstalledFact]
    public void PortraitDialogsWithRealContentStayInsideAndClose()
    {
        foreach ((int width, int height) in s_portraitImages)
        {
            WindowLayoutCheck.Boot(width, height, body: (form, _) =>
            {
                MultiWindow gameType = SmallWindowTests.OpenGameType(form);
                AssertInside(form, window: form.UI.TitleWindow.MainWindow);
                gameType.BackButtonClick();
                Assert.False(gameType.MultiPanel.Visible);

                SmallWindowTests.OpenFiles(form);
                FileDialogWindow files = form.UI.FileDialogWindow;
                AssertInside(form, window: files.Window);
                files.CloseClick();
                Assert.False(files.Window.Visible);

                Menu settings = (Menu)form.UI.PopupWindows.FindComponent("SettingsMenu")!;
                settings.SelectedItem = 0;
                form.UI.PopupWindows.SettingsMenuSelect(settings);
                VideoDialog video = form.UI.VideoDialog;
                Assert.True(video.Window.Visible);
                AssertInside(form, window: video.Window);
                video.CloseButClick();
                Assert.False(video.Window.Visible);
            });

            WindowLayoutCheck.Boot(width, height, loadSave: true, body: (form, _) =>
            {
                StrategicMap map = SmallWindowTests.Map(form);
                form.UI.Engine.Hooks.SuppressAI = true;
                Player player = map.Players[map.SeatedPlayer];
                Hero leader = player.Leader!;
                Army army = (Army)leader.Owner!;
                City city = player.Structures.OfType<City>().First();

                form.UI.CityScreen.ShowCity(city);
                AssertInside(form, window: form.UI.CityScreen.Window);
                form.UI.CityScreen.CityBtn3Click();
                Assert.False(form.UI.CityScreen.Window.Visible);

                ArmyInfoEventLog armyInfo = ArmyInfo(form, army);
                ArmyInfoDialog.ShowArmyInfo(form.UI.ArmyInfoDialog, eventLog: armyInfo, done: static _ => { });
                AssertInside(form, window: form.UI.ArmyInfoDialog.Window);
                form.UI.ArmyInfoDialog.CloseBtnClick();
                Assert.False(form.UI.ArmyInfoDialog.Window.Visible);

                HeroInfoDialog.ShowHeroInfo(form.UI.HeroInfoDialog, eventLog: ArmyInfo(form, army), done: static _ => { });
                AssertInside(form, window: form.UI.HeroInfoDialog.Window);
                form.UI.HeroInfoDialog.CloseBtnClick();
                Assert.False(form.UI.HeroInfoDialog.Window.Visible);

                CombatTypeRequestEventLog request = new(null, holder: form.UI.Engine)
                {
                    AttackerPlayer = map.SeatedPlayer,
                    Location = army.Location,
                };
                CombatChoice.ShowCombatType(form.UI.CombatChoice, eventLog: request, done: static _ => { });
                AssertInside(form, window: form.UI.CombatChoice.Window);
                form.UI.CombatChoice.CancelBtnClick();
                Assert.False(form.UI.CombatChoice.Window.Visible);
            });
        }
    }

    private static ArmyInfoEventLog ArmyInfo(MainForm form, Army army)
    {
        ArmyInfoEventLog log = new(null, holder: form.UI.Engine);
        log.ArmyView.Setup(army, units: TroopSelection.All(army));
        log.SelectCopies(TroopSelection.Of(log.ArmyView.Units, selected: [log.ArmyView.Units[0]]));
        return log;
    }

    private static void AssertInside(MainForm form, BaseWindow window)
    {
        TitleSceneSizeTests.Step(form);
        Assert.True(window.Visible, userMessage: $"{window.Name} is not open");
        string[] outside = [.. WindowLayoutCheck.Faults(form, window).Where(fault => fault.Contains(" outside ", comparisonType: StringComparison.Ordinal))];
        Assert.True(outside.Length == 0, userMessage: string.Join('\n', values: outside));
    }
}
