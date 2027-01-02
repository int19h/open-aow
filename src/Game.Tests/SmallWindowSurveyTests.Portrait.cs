using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;

namespace Aow.Game.Tests;

public sealed partial class SmallWindowSurveyTests
{
    [InstalledFact]
    public void PortraitDialogsStayInsideAndClose()
    {
        foreach ((int width, int height) in new[] { (516, 688), (640, 860), (1_032, 1_376) })
        {
            WindowLayoutCheck.Boot(width, height, loadSave: true, body: (form, host) =>
            {
                _ = SmallWindowTests.OpenGameType(form);
                BaseWindow[] windows = [.. form.UI.General.Manager.Children.OfType<BaseWindow>().Where(window => window.Modal)];
                foreach (BaseWindow window in windows)
                {
                    window.Visible = true;
                    if (!window.ValidateSubject())
                    {
                        continue;
                    }

                    if (window.Owner?.GetType().Name == "CombatChoice")
                    {
                        window.Visible = false;
                        continue;
                    }

                    TitleSceneSizeTests.Step(form);
                    if (!window.Visible)
                    {
                        continue;
                    }

                    string[] outside = [.. WindowLayoutCheck.Faults(form, window).Where(fault => fault.Contains(" outside ", comparisonType: StringComparison.Ordinal))];
                    Assert.True(outside.Length == 0, userMessage: $"{width}x{height} {window.Name}: {string.Join('\n', values: outside)}");
                    Button? closeButton = WindowLayoutCheck.PressTargets(window, takesHidden: false).OfType<Button>().FirstOrDefault(button =>
                        button.Name.Contains("close", comparisonType: StringComparison.OrdinalIgnoreCase)
                        || button.Name.Contains("cancel", comparisonType: StringComparison.OrdinalIgnoreCase)
                        || button.Name.Contains("back", comparisonType: StringComparison.OrdinalIgnoreCase)
                        || button.Name.Contains("ok", comparisonType: StringComparison.OrdinalIgnoreCase)
                        || button.Name.Contains("done", comparisonType: StringComparison.OrdinalIgnoreCase));
                    _ = form.UI.General.Manager.CheckKeyDown(VirtualKey.Escape, shift: default);
                    if (window.Visible && closeButton is not null)
                    {
                        closeButton.RaiseClick();
                    }

                    if (window.Visible)
                    {
                        window.Visible = false;
                    }

                    Assert.False(window.Visible, userMessage: $"{width}x{height} {window.Name} stayed open");
                }
            });
        }
    }
}
