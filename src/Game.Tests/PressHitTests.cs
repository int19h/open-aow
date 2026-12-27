using System.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 735. A screen lower than a window squeezes the window. A control aligned to the bottom
/// moves up and a panel aligned to the top stays, and the two overlap. The hit test walks children
/// from the last to the first and gives the press to the control that claims it. This lays out
/// every window at the phone size and at the desktop sizes, with no display window, and asks
/// <see cref="Window.CheckMouseDown"/> who receives a press at the middle of each control that
/// takes one.
/// </summary>
public sealed partial class PressHitTests(ITestOutputHelper output)
{
    private static readonly (int Width, int Height) Phone = (852, 393);

    private static readonly (int Width, int Height)[] Desktop =
    [
        (640, 480),
        (800, 600),
        (1_024, 768),
        (1_280, 1_024),
    ];

    [InstalledFact]
    public void APressOnAVisibleControlReachesThatControl()
    {
        List<string> phone = [];
        List<string> phoneOutside = [];
        List<string> desktop = [];
        List<string> desktopOutside = [];
        List<string> faults = [];
        List<string> traces = [];
        TitleSceneSizeTests.Boot(
            fullscreen: false,
            allowSwitches: false,
            displayWidth: 640,
            displayHeight: 480,
            desktopWidth: 1_920,
            desktopHeight: 1_080,
            windowWidth: 1_280,
            windowHeight: 1_024,
            body: (form, _) =>
            {
                // SetSize writes the squeezed height back into the window, and a later larger
                // screen does not grow it. The picture at each size starts from the sizes the
                // layouts built.
                Dictionary<UIComponent, RestoredBox> boxes = Snapshot(form.UI.General.Manager);
                foreach ((int width, int height) in Desktop)
                {
                    Survey(
                        form,
                        size: (width, height),
                        findings: desktop,
                        outside: desktopOutside,
                        faults: faults,
                        traces: traces,
                        boxes: boxes);
                }

                Survey(
                    form,
                    size: Phone,
                    findings: phone,
                    outside: phoneOutside,
                    faults: faults,
                    traces: traces,
                    boxes: boxes);
                ProbeSpellPage(form, boxes: boxes, traces: traces, faults: faults);
            });

        string report = Report(
            phone,
            phoneOutside: phoneOutside,
            desktop: desktop,
            desktopOutside: desktopOutside,
            faults: faults,
            traces: traces);
        output.WriteLine(report);
        Assert.Equal(expected: Normalize(DesktopKeys), actual: Keys(desktop));
        Assert.Equal(expected: Normalize(PhoneKeys), actual: Keys(phone));
        Assert.Equal(expected: Normalize(OutsideKeys), actual: string.Join('\n', values: phoneOutside.Order(comparer: StringComparer.Ordinal)));
        Assert.Empty(desktopOutside);
        string? spell = null;
        foreach (string line in traces)
        {
            if (line.StartsWith("spell page ", comparisonType: StringComparison.Ordinal))
            {
                spell = line;
            }
        }

        Assert.True(
            spell is not null && spell.EndsWith("got SpellBook/Dlg/Cancel", comparisonType: StringComparison.Ordinal),
            userMessage: spell ?? "spell page probe missing");
    }

    // Issue 735. The replay close is covered at 393. The press goes down on it and up on it, and the window hides.
    [InstalledFact]
    public void APressAndReleaseOfReplayCloseHidesTheWindow()
    {
        TitleSceneSizeTests.Boot(
            fullscreen: false,
            allowSwitches: false,
            displayWidth: 640,
            displayHeight: 480,
            desktopWidth: 1_920,
            desktopHeight: 1_080,
            windowWidth: 1_280,
            windowHeight: 1_024,
            body: (form, _) =>
            {
                Window window = form.UI.FastBattleWindow.MainWindow;
                LayOut(form, window, size: Phone);
                UIComponent close = Required(window, name: "CloseBut");
                Assert.True(window.Visible);
                (int x, int y) = Center(close);
                PressAndRelease(window, x, y);
                Assert.False(window.Visible);
            });
    }

    // Issue 735. The spell ribbon is covered at 393. The press goes down on it and up on it, and the book hides.
    [InstalledFact]
    public void APressAndReleaseOfTheSpellRibbonHidesTheBook()
    {
        TitleSceneSizeTests.Boot(
            fullscreen: false,
            allowSwitches: false,
            displayWidth: 640,
            displayHeight: 480,
            desktopWidth: 1_920,
            desktopHeight: 1_080,
            windowWidth: 1_280,
            windowHeight: 1_024,
            body: (form, _) =>
            {
                SpellBook book = form.UI.SpellBook;
                book.SetPageKind(1);
                BookWindow window = book.Book;
                LayOut(form, window, size: Phone);
                UIComponent cancel = Required(window, name: "Cancel");
                // CancelClick reads the world map. The title has none. A map with no battle lets the click hide the book.
                form.UI.Engine.StrategicMap = new StrategicMap(null, holder: form.UI.Engine);
                Assert.True(window.Visible);
                (int x, int y) = Center(cancel);
                PressAndRelease(window, x, y);
                Assert.False(window.Visible);
            });
    }

    // Issue 735. The screen is tall again and the window has its first height. The controls stay where
    // the short layout put them, so the overlap remains, and the walk is the original one.
    [InstalledFact]
    public void AWindowAtItsLaidOutHeightUsesTheOriginalWalk()
    {
        TitleSceneSizeTests.Boot(
            fullscreen: false,
            allowSwitches: false,
            displayWidth: 640,
            displayHeight: 480,
            desktopWidth: 1_920,
            desktopHeight: 1_080,
            windowWidth: 1_280,
            windowHeight: 1_024,
            body: (form, _) =>
            {
                Window window = form.UI.FastBattleWindow.MainWindow;
                LayOut(form, window, size: (1_280, 1_024));
                UIComponent portrait = Required(window, name: "Party4Bg");
                (int fullX, int fullY) = Center(portrait);
                Assert.Equal(expected: "Party4Bg", actual: Press(window, x: fullX, y: fullY)?.Name);

                LayOut(form, window, size: Phone);
                (int x, int y) = Center(portrait);
                Assert.True(window.LaidOutHeight > window.WinHeight);
                Assert.Equal(expected: "CloseBut", actual: Press(window, x, y)?.Name);

                form.UI.General.Manager.WinWidth = 1_280;
                form.UI.General.Manager.WinHeight = 1_024;
                window.SetWinHeightWithoutInvalidate(window.LaidOutHeight);
                Assert.Equal(expected: "Party4Bg", actual: Press(window, x, y)?.Name);
            });
    }

    private static void LayOut(MainForm form, BaseWindow window, (int Width, int Height) size)
    {
        WindowManager manager = form.UI.General.Manager;
        manager.WinWidth = size.Width;
        manager.WinHeight = size.Height;
        window.SetVisibleWithoutUpdate(true);
        window.Aligned = false;
        window.Sized = false;
        window.Setup();
    }

    private static UIComponent Required(BaseWindow window, string name)
    {
        foreach (UIComponent control in Walk(window))
        {
            if (control.Name == name)
            {
                return control;
            }
        }

        throw new InvalidOperationException(name);
    }

    private static (int X, int Y) Center(UIComponent control)
        => (control.AbsoluteLeft + (control.WinWidth / 2), control.AbsoluteTop + (control.WinHeight / 2));

    private static void PressAndRelease(BaseWindow window, int x, int y)
    {
        ClearMarks(window);
        window.CheckMouseDown(MouseButton.Left, shift: ShiftStates.None, X: x, Y: y);
        window.CheckMouseUp(MouseButton.Left, shift: ShiftStates.None, x: x, y: y);
    }

    private static UIComponent? Press(BaseWindow window, int x, int y)
    {
        ClearMarks(window);
        window.CheckMouseDown(MouseButton.Left, shift: ShiftStates.None, X: x, Y: y);
        return DeepestHandled(window);
    }

    private readonly record struct RestoredBox(int Left, int Top, int Width, int Height, bool Visible);

    private static Dictionary<UIComponent, RestoredBox> Snapshot(WindowManager manager)
    {
        Dictionary<UIComponent, RestoredBox> boxes = [];
        foreach (UIComponent control in Walk(manager))
        {
            boxes.Add(
                control,
                value: new RestoredBox(control.WinLeft, control.WinTop, control.WinWidth, control.WinHeight, Visible: control.Visible));
        }

        return boxes;
    }

    private static void Restore(Dictionary<UIComponent, RestoredBox> boxes)
    {
        foreach ((UIComponent control, RestoredBox box) in boxes)
        {
            control.SetWinLeftWithoutInvalidate(box.Left);
            control.SetWinTopWithoutInvalidate(box.Top);
            control.SetWinWidthWithoutInvalidate(box.Width);
            control.SetWinHeightWithoutInvalidate(box.Height);
            control.SetVisibleWithoutUpdate(box.Visible);
            control.Sized = false;
            control.Aligned = false;
        }
    }

    private static void Survey(
        MainForm form,
        (int Width, int Height) size,
        List<string> findings,
        List<string> outside,
        List<string> faults,
        List<string> traces,
        Dictionary<UIComponent, RestoredBox> boxes)
    {
        Restore(boxes);
        WindowManager manager = form.UI.General.Manager;
        manager.WinWidth = size.Width;
        manager.WinHeight = size.Height;
        List<BaseWindow> windows = [.. manager.Children.OfType<BaseWindow>()];
        foreach (BaseWindow window in windows)
        {
            bool visible = window.Visible;
            if (!visible)
            {
                window.SetVisibleWithoutUpdate(true);
            }

            try
            {
                window.Aligned = false;
                window.Sized = false;
                window.Setup();
                TraceKnown(window, size: size, traces: traces);
                foreach (UIComponent control in PressTargets(window).ToList())
                {
                    // A press handler can show another page or move a control. The next press
                    // starts from the layout again.
                    Restore(boxes);
                    manager.WinWidth = size.Width;
                    manager.WinHeight = size.Height;
                    window.SetVisibleWithoutUpdate(true);
                    window.Aligned = false;
                    window.Sized = false;
                    window.Setup();
                    int x = control.AbsoluteLeft + (control.WinWidth / 2);
                    int y = control.AbsoluteTop + (control.WinHeight / 2);
                    if (x < 0 || y < 0 || x >= size.Width || y >= size.Height)
                    {
                        outside.Add($"{size.Width}x{size.Height} {Place(control)} {control.GetType().Name} at {x},{y}");
                        continue;
                    }

                    UIComponent? receiver = Receive(window, manager: manager, x: x, y: y, faults: faults, size: size);
                    if (receiver is null || ReferenceEquals(receiver, control) || Contains(control, child: receiver))
                    {
                        continue;
                    }

                    findings.Add($"{size.Width}x{size.Height} {Place(control)} {control.GetType().Name} {control.Alignment.AlignHeight} at {x},{y} got {Place(receiver)} {receiver.GetType().Name} {receiver.Alignment.AlignHeight}");
                }
            }
            catch (Exception error)
            {
                faults.Add($"{size.Width}x{size.Height} layout {Place(window)} {error.GetType().Name}: {FirstLine(error.Message)}");
            }
            finally
            {
                if (!visible)
                {
                    window.SetVisibleWithoutUpdate(false);
                }
            }
        }
    }

    private static void ProbeSpellPage(
        MainForm form,
        Dictionary<UIComponent, RestoredBox> boxes,
        List<string> traces,
        List<string> faults)
    {
        try
        {
            Restore(boxes);
            WindowManager manager = form.UI.General.Manager;
            manager.WinWidth = Phone.Width;
            manager.WinHeight = Phone.Height;
            SpellBook book = form.UI.SpellBook;
            book.SetPageKind(1);
            BookWindow window = book.Book;
            window.SetVisibleWithoutUpdate(true);
            window.Aligned = false;
            window.Sized = false;
            window.Setup();
            UIComponent? cancel = null;
            foreach (UIComponent control in Walk(window))
            {
                if (control.Name == "Cancel")
                {
                    cancel = control;
                }
            }

            if (cancel is null)
            {
                traces.Add("spell page Cancel missing");
                return;
            }

            int x = cancel.AbsoluteLeft + (cancel.WinWidth / 2);
            int y = cancel.AbsoluteTop + (cancel.WinHeight / 2);
            UIComponent? receiver = Receive(window, manager: manager, x: x, y: y, faults: faults, size: Phone);
            string receiverName = receiver is null ? "none" : Place(receiver);
            traces.Add($"spell page Cancel at {x},{y} got {receiverName}");
            book.SetPageKind(0);
        }
        catch (Exception error)
        {
            faults.Add($"spell page {error.GetType().Name}: {FirstLine(error.Message)}");
        }
    }

    private static UIComponent? Receive(BaseWindow window, WindowManager manager, int x, int y, List<string> faults, (int Width, int Height) size)
    {
        try
        {
            ClearMarks(window);
            manager.Handled = false;
            window.CheckMouseDown(MouseButton.Left, shift: ShiftStates.None, X: x, Y: y);
        }
        catch (Exception error)
        {
            faults.Add($"{size.Width}x{size.Height} press {Place(window)} at {x},{y} {error.GetType().Name}: {FirstLine(error.Message)}");
        }

        return DeepestHandled(window);
    }

    private static void TraceKnown(BaseWindow window, (int Width, int Height) size, List<string> traces)
    {
        if (window.Name is not ("FCWin" or "Dlg"))
        {
            return;
        }

        traces.Add($"{size.Width}x{size.Height} {Place(window)} window {window.WinLeft},{window.WinTop} {window.WinWidth}x{window.WinHeight}");
        foreach (UIComponent control in Walk(window))
        {
            if (control.Name is "CloseBut" or "Cancel" or "PlayBtn" or "PauseBtn" or "Party4Pnl" or "Party6Pnl" or "S4Pnl" or "S8Pnl")
            {
                traces.Add($"{size.Width}x{size.Height} {Place(control)} {control.GetType().Name} {control.Alignment.AlignHeight} {control.WinLeft},{control.WinTop} {control.WinWidth}x{control.WinHeight} visible {control.Visible}");
            }
        }
    }

    private static IEnumerable<UIComponent> PressTargets(BaseWindow window)
    {
        foreach (UIComponent control in Walk(window))
        {
            if (control.Visible && control.CaptureInput && control.WinWidth > 0 && control.WinHeight > 0 && TakesPress(control) && AncestorsVisible(control))
            {
                yield return control;
            }
        }
    }

    // A panel and a window claim every point inside them. A press here is a control that claims
    // its own area and is the thing a person presses.
    private static bool TakesPress(UIComponent control)
        => control is Button or CheckBox or TurnButton or Scanner or Image or HorizontalScrollBar or VerticalScrollBar
            or Gauge or Frame or Edit or ComboBox or MenuBar or Memo or ListBox or Label or TabPanel or UserDrawBox;

    private static bool AncestorsVisible(UIComponent control)
    {
        for (UIComponent? current = control; current is not null; current = current.OwnerComponent)
        {
            if (!current.Visible)
            {
                return false;
            }
        }

        return true;
    }

    private static bool Contains(UIComponent parent, UIComponent child)
    {
        for (UIComponent? current = child.OwnerComponent; current is not null; current = current.OwnerComponent)
        {
            if (ReferenceEquals(current, parent))
            {
                return true;
            }
        }

        return false;
    }

    private static UIComponent? DeepestHandled(UIComponent node)
    {
        for (int i = node.Children.Count - 1; i >= 0; i--)
        {
            UIComponent child = node.Children[i]!;
            if (!child.Handled)
            {
                continue;
            }

            return DeepestHandled(child) ?? child;
        }

        return node.Handled ? node : null;
    }

    private static void ClearMarks(UIComponent node)
    {
        node.Handled = false;
        node.Redraw = false;
        foreach (UIComponent? child in node.Children)
        {
            ClearMarks(child!);
        }
    }

    private static IEnumerable<UIComponent> Walk(UIComponent node)
    {
        yield return node;
        foreach (UIComponent? child in node.Children)
        {
            foreach (UIComponent descendant in Walk(child!))
            {
                yield return descendant;
            }
        }
    }

    private static string Place(UIComponent control)
    {
        List<string> names = [];
        for (UIComponent? current = control; current is not (null or WindowManager); current = current.OwnerComponent)
        {
            names.Add(current.Name.Length == 0 ? current.GetType().Name : current.Name);
        }

        names.Reverse();
        string module = control.Owner is DataModule owner
            ? owner.Name.Length == 0 ? owner.GetType().Name : owner.Name
            : control.Owner?.GetType().Name ?? "";
        return module.Length == 0 ? string.Join('/', values: names) : module + "/" + string.Join('/', values: names);
    }

    private static string Report(
        List<string> phone,
        List<string> phoneOutside,
        List<string> desktop,
        List<string> desktopOutside,
        List<string> faults,
        List<string> traces)
    {
        StringBuilder report = new();
        _ = report.Append("phone findings ").Append(phone.Count).Append('\n');
        _ = report.Append("phone outside ").Append(phoneOutside.Count).Append('\n');
        _ = report.Append("desktop findings ").Append(desktop.Count).Append('\n');
        _ = report.Append("desktop outside ").Append(desktopOutside.Count).Append('\n');
        _ = report.Append("faults ").Append(faults.Count).Append('\n');
        Append(report, title: "phone findings", lines: phone);
        Append(report, title: "phone outside", lines: phoneOutside);
        Append(report, title: "desktop findings", lines: desktop);
        Append(report, title: "desktop outside", lines: desktopOutside);
        Append(report, title: "faults", lines: faults);
        Append(report, title: "traces", lines: traces);
        return report.ToString();
    }

    private static void Append(StringBuilder report, string title, List<string> lines)
    {
        _ = report.Append('\n').Append(title).Append('\n');
        foreach (string line in lines.Order(comparer: StringComparer.Ordinal))
        {
            _ = report.Append(line).Append('\n');
        }
    }

    private static string FirstLine(string message)
    {
        int end = message.IndexOf('\n', comparisonType: StringComparison.Ordinal);
        string line = end < 0 ? message : message[..end];
        return line.Trim();
    }

    private static string Keys(List<string> findings)
    {
        List<string> keys = [];
        foreach (string line in findings)
        {
            keys.Add(StripPoint(line));
        }

        keys.Sort(comparer: StringComparer.Ordinal);
        return string.Join('\n', values: keys);
    }

    private static string StripPoint(string line)
    {
        int at = line.IndexOf(" at ", comparisonType: StringComparison.Ordinal);
        int got = line.IndexOf(" got ", comparisonType: StringComparison.Ordinal);
        return at < 0 || got < 0 ? line : line[..at] + line[got..];
    }

    private static string Normalize(string keys) => keys.Replace("\r\n", newValue: "\n", comparisonType: StringComparison.Ordinal).Trim();
}
