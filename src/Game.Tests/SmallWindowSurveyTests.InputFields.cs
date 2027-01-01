using System.Reflection;
using Aow.Game.Draw;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Platform;

namespace Aow.Game.Tests;

public sealed partial class SmallWindowSurveyTests
{
    // Highest and lowest letters. An empty field hides that something covers a part of it.
    private const string InputText = "\u00C5gjl|_";

    // A small image has no room for the chat below the sides of a network game.
    private const string LeftOutField = "TitleWindow/TitleWin/ScenSetupPnl/SidesPnl/ChatPnl/ChatEdit is not there, ChatPnl is hidden";

    /// <summary>
    /// Issue 791. Every input field and every combo box has a text, at 640x480 and at the small sizes. The rows of the
    /// text are inside the field, the panels and the image, and no neighbor that is drawn later lies over them.
    /// </summary>
    [InstalledFact]
    public void TheTextOfEveryInputFieldIsWhole()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, displayHost) =>
        {
            _ = SmallWindowTests.OpenGameType(form);
            WindowManager manager = form.UI.General.Manager;
            BaseWindow[] windows = [.. manager.Children.OfType<BaseWindow>()];
            foreach (BaseWindow window in windows)
            {
                window.SetVisibleWithoutUpdate(false);
            }

            // A control that only a small layout hides is not one of them.
            HashSet<UIComponent> closedPages = [.. windows.SelectMany(WindowLayoutCheck.Walk).Where(static control => !control.Visible)];
            List<string> faults = [];
            int fieldCount = 0;
            foreach ((int width, int height) in new[] { (640, 480), (852, 393), (734, 372), (720, 360), (640, 320) })
            {
                manager.WinWidth = width;
                manager.WinHeight = height;
                foreach (BaseWindow window in windows)
                {
                    foreach (Control field in WindowLayoutCheck.Walk(window).Where(static control => control is Edit or ComboBox).Cast<Control>().ToArray())
                    {
                        fieldCount++;
                        faults.AddRange(InputFaults(form, window, field: field, closedPages: closedPages).Select(fault => $"{WindowLayoutCheck.Place(field)} {fault}: {width}x{height}"));
                    }

                    window.SetVisibleWithoutUpdate(false);
                }
            }

            manager.WinWidth = 640;
            manager.WinHeight = 480;
            Assert.True(fieldCount > 100, userMessage: $"{fieldCount} fields");
            Assert.Equal(4, faults.RemoveAll(static fault => fault.StartsWith(LeftOutField, comparisonType: StringComparison.Ordinal)));
            Assert.True(faults.Count == 0, userMessage: string.Join('\n', values: faults));
        });

    /// <summary>The check finds a list that covers the first rows of the field below it, as in issue 791.</summary>
    [InstalledFact]
    public void AListOverTheTopOfAnInputFieldIsFound()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, displayHost) =>
        {
            _ = SmallWindowTests.OpenGameType(form);
            BaseWindow window = form.UI.FileDialogWindow.Window;
            UIComponent[] controls = [.. WindowLayoutCheck.Walk(window)];
            Control field = controls.OfType<Edit>().Single(static control => control.Name == "SFileName");
            UIComponent list = controls.Single(static control => control.Name == "SaveLBFr");
            HashSet<UIComponent> closedPages = [.. controls.Where(static control => !control.Visible)];
            Assert.Empty(InputFaults(form, window, field: field, closedPages: closedPages));
            list.WinHeight += 18;
            // The list itself and a control in it lie over the field.
            List<string> faults = InputFaults(form, window, field: field, closedPages: closedPages);
            Assert.StartsWith("is under FileDialogWindow/FileDialog/SavePnl/SaveLBFr, rows 0 to", faults[0], comparisonType: StringComparison.Ordinal);
            Assert.StartsWith("is under FileDialogWindow/FileDialog/SavePnl/SaveLBFr/", Assert.Single(faults.Skip(1)), comparisonType: StringComparison.Ordinal);
        });

    private static List<string> InputFaults(MainForm form, BaseWindow window, Control field, HashSet<UIComponent> closedPages)
    {
        // The page of the field is open.
        UIComponent[] chain = [.. Owners(field)];
        UIComponent[] shown = [.. chain.Where(control => !control.Visible && closedPages.Contains(control))];
        SetText(field, text: InputText);
        foreach (UIComponent control in shown)
        {
            control.SetVisibleWithoutUpdate(true);
            control.Sized = control.Aligned = false;
        }

        field.Sized = false;
        LayOut(window);
        if (chain.FirstOrDefault(static control => !control.Visible) is { } hidden)
        {
            SetText(field, text: "");
            return [$"is not there, {hidden.Name} is hidden"];
        }

        // A password shows one character for each letter.
        string text = field is Edit { PassWordChar: not 0 } password ? new string(Cp1252.Text((byte)password.PassWordChar)[0], count: InputText.Length) : InputText;
        int left = field.AbsoluteLeft + field.BorderWidth;
        int top = field.AbsoluteTop + field.BorderHeight;
        (int firstWhole, int lastWhole) = Rows(form, drawBefore: DrawEmpty, draw: surface =>
        {
            field.Font.Color = field.Color;
            field.Font.SetText(left, top, text: text, lockedSurface: surface);
        });
        (int firstDrawn, int lastDrawn) = Rows(form, drawBefore: DrawEmpty, draw: surface =>
        {
            ShowText(InputText);
            field.Draw(surface);
        });
        List<string> faults = [];
        // Some fields light up with a text, so they can change more rows.
        if (firstDrawn > firstWhole || lastDrawn < lastWhole)
        {
            faults.Add($"draws the rows {firstDrawn} to {lastDrawn} of {firstWhole} to {lastWhole}");
        }

        Rect rows = new(left, firstWhole, left + field.Font.GetTextWidth(text), lastWhole + 1);
        WindowManager manager = form.UI.General.Manager;
        foreach (UIComponent owner in chain.Append(manager))
        {
            Rect area = AreaOf(owner);
            if (rows.Top < area.Top || rows.Bottom > area.Bottom || rows.Left < area.Left || rows.Right > area.Right)
            {
                faults.Add($"ends at the edge of {owner.Name}");
            }
        }

        foreach (UIComponent control in chain.Where(control => control != window))
        {
            Rect area = AreaOf(control);
            foreach (UIComponent neighbor in control.OwnerComponent!.Children.SkipWhile(child => child != control).Skip(1).Where(IsNeighbor).SelectMany(ShownControls))
            {
                if (AreaOf(neighbor).Intersect(rows) is { } common && common.Right > common.Left && common.Bottom > common.Top)
                {
                    faults.Add($"is under {WindowLayoutCheck.Place(neighbor)}, rows {common.Top - rows.Top} to {common.Bottom - rows.Top} of {rows.Bottom - rows.Top}");
                }
            }

            // A neighbor over the whole control is another page of the same place. A FogPnl is the shade over controls that are off.
            bool IsNeighbor(UIComponent neighbor)
            {
                Rect neighborArea = AreaOf(neighbor);
                bool isOverAll = neighborArea.Left <= area.Left && neighborArea.Top <= area.Top && neighborArea.Right >= area.Right && neighborArea.Bottom >= area.Bottom;
                return neighbor.Visible && !isOverAll && !neighbor.Name.EndsWith("FogPnl", comparisonType: StringComparison.Ordinal);
            }
        }

        foreach (UIComponent control in shown)
        {
            control.SetVisibleWithoutUpdate(false);
        }

        SetText(field, text: "");
        return faults;

        void DrawEmpty(LockedSurface surface)
        {
            ShowText("");
            field.Draw(surface);
        }

        void ShowText(string shownText)
        {
            SetText(field, text: shownText);
            field.Sized = false;
            field.Setup();
        }

        // A control of a neighbor can lie outside that neighbor.
        static IEnumerable<UIComponent> ShownControls(UIComponent control)
            => control.Children.Where(static child => child.Visible).SelectMany(ShownControls).Prepend(control);

        static IEnumerable<UIComponent> Owners(UIComponent control)
        {
            for (UIComponent? owner = control; owner is not null and not WindowManager; owner = owner.OwnerComponent)
            {
                yield return owner;
            }
        }
    }

    // The handlers of a field expect an open game, so they do not hear about this text.
    private static void SetText(Control field, string text)
    {
        typeof(UIComponent).GetField("<Text>k__BackingField", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(field, value: text);
        if (field is ComboBox comboBox)
        {
            comboBox.Items.Clear();
            _ = comboBox.Items.Add(text);
            MemberNames.Field(typeof(ComboBox), name: "_selected")!.SetValue(comboBox, value: 0);
        }
    }

    // The first and the last row that the drawing changes.
    private static (int First, int Last) Rows(MainForm form, Action<LockedSurface> drawBefore, Action<LockedSurface> draw)
    {
        Surface back = form.Display.ActiveDisplayController!.GetSurface(1)!;
        SurfaceLock surfaceLock = back.Lock();
        Assert.True(surfaceLock.IsReady);
        LockedSurface surface = surfaceLock.Surface;
        Span<byte> pixels = surface.Data.AsSpan(surface.DataIndex, length: surface.Height * surface.Pitch);
        pixels.Clear();
        drawBefore(surface);
        byte[] before = [.. pixels];
        draw(surface);
        int first = -1;
        int last = -1;
        for (int row = 0; row < surface.Height; row++)
        {
            if (!pixels.Slice(row * surface.Pitch, length: surface.Pitch).SequenceEqual(before.AsSpan(row * surface.Pitch, length: surface.Pitch)))
            {
                first = first == -1 ? row : first;
                last = row;
            }
        }

        _ = back.Unlock();
        return (first, last);
    }
}
