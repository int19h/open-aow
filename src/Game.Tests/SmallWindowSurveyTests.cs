using System.Collections.Immutable;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 778. Lays out every window of the game at the three small sizes and compares the controls that are outside
/// or covered there, and that are neither at 640x480, with the known cases. The known cases are the work that is
/// left. An item that repairs a window removes the lines of that window.
/// </summary>
/// <remarks>
/// The windows have the content that they start with, and the game fills some of them when it opens them. A page or a
/// control that is hidden at the start is laid out as well. A control of such a page is compared only with the
/// controls of the same page, because the test does not know which pages the game shows together.
/// </remarks>
public sealed partial class SmallWindowSurveyTests
{
    [InstalledFact]
    public void TheControlsThatASmallImageCutsOffOrCoversAreTheKnownOnes()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, displayHost) =>
        {
            // The menu of the game type page comes in once in a game. It has its place after that.
            _ = SmallWindowTests.OpenGameType(form);
            WindowManager manager = form.UI.General.Manager;
            BaseWindow[] windows = [.. manager.Children.OfType<BaseWindow>()];
            foreach (BaseWindow window in windows)
            {
                window.SetVisibleWithoutUpdate(false);
            }

            HashSet<UIComponent> hidden = [.. windows.SelectMany(WindowLayoutCheck.Walk).Where(control => !control.Visible)];
            HashSet<string> full = [.. Faults(manager, windows, hidden: hidden)];
            SortedDictionary<string, List<string>> sizes = [with(StringComparer.Ordinal)];
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                Survey(width, height);
            }

            manager.WinWidth = 640;
            manager.WinHeight = 480;
            Assert.Equal(full.Order(comparer: StringComparer.Ordinal), Faults(manager, windows, hidden: hidden).Distinct().Order(comparer: StringComparer.Ordinal));
            foreach ((int width, int height) in s_portraitImages)
            {
                Survey(width, height);
            }

            ImmutableArray<string> actual = [.. sizes.Select(static fault => $"{fault.Key}: {string.Join(' ', values: fault.Value)}")];
            if (Environment.GetEnvironmentVariable("AOW_LAYOUT_PICTURES") is { Length: > 0 } directory)
            {
                _ = Directory.CreateDirectory(directory);
                File.WriteAllLines(Path.Combine(directory, "survey.txt"), contents: actual);
            }

            string[] known = KnownFaults.Split('\n', options: StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string[] differences = [.. actual.Except(known).Select(static line => "new: " + line), .. known.Except(actual).Select(static line => "gone, remove the line: " + line)];
            Assert.True(differences.Length == 0, userMessage: string.Join('\n', values: differences));

            void Survey(int width, int height)
            {
                manager.WinWidth = width;
                manager.WinHeight = height;
                foreach (string fault in Faults(manager, windows, hidden: hidden).Where(fault => !full.Contains(fault)).Distinct())
                {
                    if (!sizes.TryGetValue(fault, out List<string>? sizesOfFault))
                    {
                        sizesOfFault = [];
                        sizes.Add(fault, value: sizesOfFault);
                    }

                    sizesOfFault.Add($"{width}x{height}");
                }
            }
        });

    private static IEnumerable<string> Faults(WindowManager manager, BaseWindow[] windows, HashSet<UIComponent> hidden)
    {
        List<string> faults = [];
        foreach (BaseWindow window in windows)
        {
            // The first pass takes the layout of the image, and a small one can hide or show controls.
            LayOut(window);
            UIComponent[] shown = [.. WindowLayoutCheck.Walk(window).Where(hidden.Contains).Where(control => !control.Visible)];
            foreach (UIComponent control in shown)
            {
                control.SetVisibleWithoutUpdate(true);
                control.Sized = false;
                control.Aligned = false;
            }

            LayOut(window);
            UIComponent[] targets = [.. WindowLayoutCheck.PressTargets(window, takesHidden: false)];
            foreach (UIComponent control in shown)
            {
                control.SetVisibleWithoutUpdate(false);
            }

            foreach (UIComponent target in targets)
            {
                if (Fault(manager, target) is { } fault)
                {
                    faults.Add($"{WindowLayoutCheck.Place(target)} {fault}");
                }
            }

            window.SetVisibleWithoutUpdate(false);
        }

        return faults;
    }

    private static void LayOut(BaseWindow window)
    {
        window.SetVisibleWithoutUpdate(true);
        window.Sized = false;
        window.Aligned = false;
        window.Setup();
    }

    private static string? Fault(WindowManager manager, UIComponent target)
    {
        Rect area = AreaOf(target);
        bool isHiddenPage = false;
        // The innermost hidden page around the control, or else the window.
        BaseWindow page = (BaseWindow)target.OwnerComponent!;
        for (UIComponent owner = page; owner != manager; owner = owner.OwnerComponent!)
        {
            Rect ownerArea = AreaOf(owner);
            if (area.Left < ownerArea.Left || area.Top < ownerArea.Top || area.Right > ownerArea.Right || area.Bottom > ownerArea.Bottom)
            {
                return "outside";
            }

            if (!isHiddenPage)
            {
                page = (BaseWindow)owner;
                isHiddenPage = !owner.Visible;
            }
        }

        if (area.Left < 0 || area.Top < 0 || area.Right > manager.WinWidth || area.Bottom > manager.WinHeight)
        {
            return "outside";
        }

        bool isHidden = !target.Visible;
        target.SetVisibleWithoutUpdate(true);
        UIComponent? receiver = WindowLayoutCheck.PressReceiver(page, x: (area.Left + area.Right) / 2, y: (area.Top + area.Bottom) / 2);
        target.SetVisibleWithoutUpdate(!isHidden);
        return receiver is not null && WindowLayoutCheck.IsOwnPress(receiver, target: target)
            ? null
            : "covered";
    }

    private static Rect AreaOf(UIComponent control)
        => new(control.AbsoluteLeft, control.AbsoluteTop, control.AbsoluteLeft + control.WinWidth, control.AbsoluteTop + control.WinHeight);
}
