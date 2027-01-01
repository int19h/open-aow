using System.Buffers.Binary;
using System.Collections.Immutable;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 778. Checks an open window at one size of the image: every visible and enabled control is inside the image
/// and its window, and a press at its middle is its own. The picture goes to the folder of AOW_LAYOUT_PICTURES as a
/// PNG file. Without that variable the window is drawn and no file is written.
/// </summary>
internal static class WindowLayoutCheck
{
    // The limit of the Android host. No image of a test is lower, so one game can go through all sizes.
    private static readonly (int Width, int Height) s_minimumImage = (640, 320);

    /// <summary>The desktop preset, the iPhone app, the Pixel 3, and the smallest image that the Android host allows.</summary>
    public static ImmutableArray<(int Width, int Height)> SmallImages { get; } = [(734, 372), (852, 393), (720, 360), s_minimumImage];

    // A run with this variable shows every window with the texts of another language, for a look at the pictures.
    private static GameSettings.Language DefaultLanguage
        => Enum.TryParse(Environment.GetEnvironmentVariable("AOW_LAYOUT_LANGUAGE"), result: out GameSettings.Language language) ? language : GameSettings.Language.English;

    /// <summary>Starts the game with an image of this size. <see cref="Resize"/> changes it later.</summary>
    public static void Boot(int width, int height, Action<MainForm, HeadlessDisplayHost> body, bool loadSave = false, GameSettings.Language? language = null, MemorySettingsStore? settings = null, Action<string, ISettingsStore>? prepare = null)
        => TitleSceneSizeTests.Boot(
            fullscreen: false,
            allowSwitches: false,
            displayWidth: 640,
            displayHeight: 480,
            desktopWidth: 1_920,
            desktopHeight: 1_080,
            windowWidth: width,
            windowHeight: height,
            body: body,
            loadSave: loadSave,
            minimumImage: s_minimumImage,
            language: language ?? DefaultLanguage,
            settings: settings,
            prepare: prepare);

    /// <summary>Gives the running game an image of another size, the way a resized desktop window does.</summary>
    public static void Resize(MainForm form, int width, int height)
    {
        form.Display.ResizeBackSurfaces(width, height);
        TitleSceneSizeTests.Step(form);
        Assert.Equal((width, height), (form.UI.General.Manager.WinWidth, form.UI.General.Manager.WinHeight));
    }

    /// <summary>Draws the open window, saves the picture under this name and fails on every control that is outside or covered.</summary>
    public static void Check(MainForm form, BaseWindow window, string pictureName)
    {
        Draw(form, pictureName);
        IReadOnlyList<string> faults = Faults(form, window);
        Assert.True(faults.Count == 0, userMessage: string.Join('\n', values: faults));
    }

    /// <summary>Draws one frame and saves it, with the size of the image behind the name.</summary>
    public static void Draw(MainForm form, string pictureName)
    {
        TitleSceneSizeTests.Step(form);
        if (Environment.GetEnvironmentVariable("AOW_LAYOUT_PICTURES") is { Length: > 0 } directory)
        {
            WindowManager manager = form.UI.General.Manager;
            _ = Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, $"{pictureName}-{manager.WinWidth}x{manager.WinHeight}.png"), bytes: Picture(form));
        }
    }

    /// <summary>One line for each visible and enabled control of the window that is outside or covered.</summary>
    public static IReadOnlyList<string> Faults(MainForm form, BaseWindow window)
    {
        WindowManager manager = form.UI.General.Manager;
        Assert.True(window.Visible, userMessage: $"{window.Name} is not open");
        Rect visible = new(
            Math.Max(0, val2: window.AbsoluteLeft),
            Math.Max(0, val2: window.AbsoluteTop),
            Math.Min(manager.WinWidth, val2: window.AbsoluteLeft + window.WinWidth),
            Math.Min(manager.WinHeight, val2: window.AbsoluteTop + window.WinHeight));
        List<string> faults = [];
        foreach (UIComponent control in PressTargets(window))
        {
            Rect area = new(control.AbsoluteLeft, control.AbsoluteTop, control.AbsoluteLeft + control.WinWidth, control.AbsoluteTop + control.WinHeight);
            string place = $"{Place(control)} {control.GetType().Name} at {area.Left},{area.Top} to {area.Right},{area.Bottom}";
            if (area.Left < visible.Left || area.Top < visible.Top || area.Right > visible.Right || area.Bottom > visible.Bottom)
            {
                faults.Add($"{place} is outside {visible.Left},{visible.Top} to {visible.Right},{visible.Bottom}");
                continue;
            }

            int x = (area.Left + area.Right) / 2;
            int y = (area.Top + area.Bottom) / 2;
            UIComponent? receiver = manager.WindowUnder(x, y) is { } top ? PressReceiver(top, x, y) : null;
            if (receiver is null || !IsOwnPress(receiver, target: control))
            {
                faults.Add($"{place} is covered by {(receiver is null ? "nothing that takes a press" : Place(receiver))}");
            }
        }

        return faults;
    }

    /// <summary>The control that gets a press at this point: the same walk as CheckMouseDown, without its effects.</summary>
    public static UIComponent? PressReceiver(UIComponent control, int x, int y)
    {
        if (control is BaseWindow)
        {
            foreach (UIComponent child in Enumerable.Reverse(control.Children).Where(child => child.Visible && child.CaptureInput))
            {
                if (PressReceiver(child, x, y) is { } receiver)
                {
                    return receiver;
                }
            }
        }

        return control.ContainsPoint(x, y) ? control : null;
    }

    /// <summary>
    /// The state of every control of the window that a small layout can change, for a comparison of two moments. The
    /// first line of a control has its place, its size and whether it is visible. Each other line has one property.
    /// </summary>
    public static string[] Layout(BaseWindow window) => [.. Walk(window).SelectMany(Describe)];

    /// <summary>
    /// Fails with the lines of <see cref="Layout"/> that differ. A line with one of the last texts in it does not
    /// count, because the game changes that value itself.
    /// </summary>
    public static void AssertSameLayout(string[] expected, string[] actual, params string[] setByTheGame)
    {
        string[] gone = Lines(expected, without: actual);
        string[] added = Lines(actual, without: expected);
        Assert.True(gone.Length + added.Length == 0, userMessage: string.Join('\n', values: [.. gone.Select(static line => "before: " + line), .. added.Select(static line => "now: " + line)]));

        string[] Lines(string[] lines, string[] without)
        {
            Dictionary<string, int> counts = without.CountBy(static line => line).ToDictionary();
            return [.. lines.CountBy(static line => line).Where(line => line.Value > counts.GetValueOrDefault(line.Key)).Select(static line => line.Key)
                .Where(line => !setByTheGame.Any(text => line.Contains(text, comparisonType: StringComparison.Ordinal)))];
        }
    }

    private static readonly PropertyInfo[] s_alignment = [.. typeof(Alignment).GetProperties().Where(static property => property.PropertyType == typeof(int) || property.PropertyType.IsEnum)];

    private static IEnumerable<string> Describe(UIComponent control)
    {
        string place = Place(control);
        yield return $"{place} {control.WinLeft},{control.WinTop} {control.WinWidth}x{control.WinHeight} {control.Visible}";
        yield return $"{place} Alignment={string.Join(' ', values: s_alignment.Select(property => $"{property.Name}:{property.GetValue(control.Alignment)}").Where(static value => !value.EndsWith(":0", comparisonType: StringComparison.Ordinal)))}";
        yield return $"{place} CaptureInput={control.CaptureInput}";
        yield return $"{place} Masked={control.Masked}";
        yield return $"{place} Priority={control.Priority}";
        yield return $"{place} Text={control.Text}";
        if (control is WindowControl limited)
        {
            yield return $"{place} Limits={limited.MinWidth}x{limited.MinHeight} {limited.MaxWidth}x{limited.MaxHeight}";
        }

        if (control is Panel panel)
        {
            yield return $"{place} TextureArea={panel.TextureArea}";
        }

        // The pictures: the libraries and the numbers in them.
        foreach (PropertyInfo property in control.GetType().GetProperties().Where(static property => property.GetIndexParameters().Length == 0
            && (property.Name.StartsWith("ImageLibrary", comparisonType: StringComparison.Ordinal) || property.Name == nameof(Image.CurrentImage))))
        {
            object? value = property.GetValue(control);
            yield return $"{place} {property.Name}={(value is ImageLibrary library ? library.Name : value)}";
        }
    }

    // A control without CaptureInput is not enabled. A panel takes every press inside it, so it is no target itself.
    private static IEnumerable<UIComponent> PressTargets(UIComponent parent)
        => PressTargets(parent, takesHidden: false);

    /// <summary>The enabled controls that take a press. The hidden ones are among them only when the caller wants them.</summary>
    public static IEnumerable<UIComponent> PressTargets(UIComponent parent, bool takesHidden)
    {
        foreach (UIComponent child in parent.Children.Where(child => (takesHidden || child.Visible) && child.CaptureInput))
        {
            if (child is BaseWindow)
            {
                foreach (UIComponent target in PressTargets(child, takesHidden: takesHidden))
                {
                    yield return target;
                }
            }
            else if (child is { WinWidth: > 0, WinHeight: > 0 } and (Button or CheckBox or TurnButton or Scanner or Image or HorizontalScrollBar
                or VerticalScrollBar or Gauge or Frame or Edit or ComboBox or MenuBar or Memo or ListBox or Label or TabPanel or UserDrawBox))
            {
                yield return child;
            }
        }
    }

    /// <summary>
    /// Tells whether a press on the target that this control received is right. A frame is drawn around other controls,
    /// so a press on one of those is right too.
    /// </summary>
    public static bool IsOwnPress(UIComponent receiver, UIComponent target)
        => IsInside(receiver, parent: target)
            || (target is Frame && receiver.OwnerComponent == target.OwnerComponent
                && receiver.WinLeft >= target.WinLeft && receiver.WinLeft + receiver.WinWidth <= target.WinLeft + target.WinWidth
                && receiver.WinTop >= target.WinTop && receiver.WinTop + receiver.WinHeight <= target.WinTop + target.WinHeight);

    private static bool IsInside(UIComponent control, UIComponent parent)
    {
        UIComponent? current = control;
        while (current is not null && current != parent)
        {
            current = current.OwnerComponent;
        }

        return current is not null;
    }

    /// <summary>The control and everything in it.</summary>
    public static IEnumerable<UIComponent> Walk(UIComponent control)
        => control.Children.SelectMany(Walk).Prepend(control);

    /// <summary>The names of the module, the window, the panels and the control.</summary>
    public static string Place(UIComponent control)
        => control.OwnerComponent is null or WindowManager ? $"{control.Owner?.GetType().Name}/{control.Name}" : $"{Place(control.OwnerComponent)}/{control.Name}";

    private static byte[] Picture(MainForm form)
    {
        Surface back = form.Display.ActiveDisplayController!.GetSurface(1)!;
        SurfaceLock surfaceLock = back.Lock();
        Assert.True(surfaceLock.IsReady);
        LockedSurface surface = surfaceLock.Surface;
        using MemoryStream rows = new();
        using (ZLibStream compressed = new(rows, mode: CompressionMode.Compress, leaveOpen: true))
        {
            for (int y = 0; y < surface.Height; y++)
            {
                compressed.WriteByte(0);
                for (int x = 0; x < surface.Width; x++)
                {
                    int pixel = BinaryPrimitives.ReadUInt16LittleEndian(surface.Data.AsSpan(surface.DataIndex + (y * surface.Pitch) + (x * 2)));
                    compressed.WriteByte((byte)(((pixel >> 10) & 0b1_1111) * 255 / 31));
                    compressed.WriteByte((byte)(((pixel >> 5) & 0b1_1111) * 255 / 31));
                    compressed.WriteByte((byte)((pixel & 0b1_1111) * 255 / 31));
                }
            }
        }

        _ = back.Unlock();
        byte[] header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, value: surface.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), value: surface.Height);
        // 8 bits for each of the three colors.
        (header[8], header[9]) = (8, 2);
        return [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Chunk("IHDR", data: header), .. Chunk("IDAT", data: rows.ToArray()), .. Chunk("IEND", data: [])];
    }

    private static byte[] Chunk(string name, byte[] data)
    {
        byte[] chunk = [0, 0, 0, 0, .. Encoding.ASCII.GetBytes(name), .. data, 0, 0, 0, 0];
        BinaryPrimitives.WriteInt32BigEndian(chunk, value: data.Length);
        uint checksum = 0xFFFF_FFFF;
        foreach (byte value in chunk.AsSpan(4..^4))
        {
            checksum ^= value;
            for (int i = 0; i < 8; i++)
            {
                checksum = (checksum & 1) == 0 ? checksum >> 1 : (checksum >> 1) ^ 0xEDB8_8320;
            }
        }

        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(^4), value: ~checksum);
        return chunk;
    }
}
