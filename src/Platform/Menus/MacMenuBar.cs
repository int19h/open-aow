using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Aow.AppIcon;
using Aow.Game.UI.Commands;
using Aow.Rtl;
using static Aow.Platform.Menus.NativeObject;

namespace Aow.Platform.Menus;

/// <summary>
/// The menu bar of macOS (docs/specs/platform.md section 3.1). SDL made the menu of the program and the Window menu. This
/// class puts the menus of the game between them.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed unsafe class MacMenuBar : IMenuBar
{
    // The callback of the one menu bar of the process finds it here.
    private static MacMenuBar? s_shown;

    private const nint ControlKey = 1 << 18;
    private const nint CommandKey = 1 << 20;
    private const int TagsPerMenu = 1_000;

    private readonly NativeObject _target;
    private readonly NativeObject _mainMenu;
    private readonly Dictionary<MenuPlace, NativeMenu> _menus = [];
    private Action<GameCommand>? _pick;

    /// <summary>A menu, its rows of the game and the commands behind them. The system adds rows of its own to some menus.</summary>
    private sealed class NativeMenu(NativeObject menu)
    {
        public NativeObject Menu { get; } = menu;

        public List<NativeObject> Rows { get; } = [];

        public ImmutableArray<MenuItem> Items { get; set; } = [];
    }

    private MacMenuBar(NativeObject mainMenu)
    {
        _mainMenu = mainMenu;
        _target = MakeClass(
            "OpenAoWMenuTarget",
            ("pick:", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&RowPicked),
            ("showAbout:", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&AboutPicked)).Send("alloc").Send("init");
        PrepareSystemMenus();
    }

    /// <summary>Gives the menu bar to the game that runs in this window.</summary>
    public static void Attach(MainForm form, SdlDisplayHost display)
        => InPool(() =>
        {
            NativeObject mainMenu = Application.Send("mainMenu");
            if (mainMenu == 0)
            {
                HostLog.Warning(RtlHost.Logger, text: "macOS: the program has no main menu, so the commands of the game have no menu.");
                return;
            }

            s_shown = new MacMenuBar(mainMenu);
            form.ShowMenus(s_shown, dialogs: display.SaveDialogs());
            display.MenuPastes = true;
        });

    public void Show(IReadOnlyList<MenuView> menus, Action<GameCommand> pick)
        => InPool(() =>
        {
            _pick = pick;
            foreach (MenuView view in menus)
            {
                if (!_menus.TryGetValue(view.Place, out NativeMenu? menu))
                {
                    menu = new NativeMenu(AddMenu(view));
                    _menus.Add(view.Place, menu);
                }

                ShowRows(menu, view);
            }
        });

    // Help stands last and gets the search field of the system. The others follow the menu of the program.
    private NativeObject AddMenu(MenuView view)
    {
        NativeObject title = Text(view.Title);
        NativeObject menu = New("NSMenu");
        menu.Do("setTitle:", title);
        menu.Do("setAutoenablesItems:", 0);
        NativeObject holder = New("NSMenuItem");
        holder.Do("setTitle:", title);
        holder.Do("setSubmenu:", menu);
        if (view.Place == MenuPlace.Help)
        {
            _mainMenu.Do("addItem:", holder);
            Application.Do("setHelpMenu:", menu);
        }
        else
        {
            _mainMenu.Do("insertItem:atIndex:", holder, _menus.Count + 1);
        }

        return menu;
    }

    private void ShowRows(NativeMenu menu, MenuView view)
    {
        if (menu.Rows.Count != view.Items.Length)
        {
            foreach (NativeObject row in menu.Rows)
            {
                menu.Menu.Do("removeItem:", row);
            }

            menu.Rows.Clear();
            for (int i = 0; i < view.Items.Length; i++)
            {
                NativeObject row = New("NSMenuItem");
                row.Do("setTarget:", _target);
                row.Do("setAction:", Selector("pick:"));
                row.Do("setTag:", ((int)view.Place * TagsPerMenu) + i);
                menu.Menu.Do("insertItem:atIndex:", row, i);
                menu.Rows.Add(row);
            }
        }

        menu.Items = view.Items;
        foreach ((NativeObject row, MenuItem item) in menu.Rows.Zip(view.Items))
        {
            MenuRow shown = item.Row;
            // The menus of the system have one character for the three dots.
            row.Do("setTitle:", Text(shown.Text.Replace("...", newValue: "\u2026")));
            row.Do("setEnabled:", shown.IsPossible ? 1 : 0);
            row.Do("setState:", shown.IsChecked ? 1 : 0);
            row.Do("setKeyEquivalent:", Text(shown.Shortcut is { } shortcut ? shortcut.Letter.ToString() : ""));
            row.Do("setKeyEquivalentModifierMask:", shown.Shortcut is { WithControl: true } ? ControlKey | CommandKey : CommandKey);
        }
    }

    private void Pick(nint tag)
    {
        (nint place, nint row) = Math.DivRem(tag, TagsPerMenu);
        if (_menus.TryGetValue((MenuPlace)place, out NativeMenu? menu) && row < menu.Items.Length)
        {
            _pick?.Invoke(menu.Items[(int)row].Command);
        }
    }

    // About of SDL shows no icon and no version when the program starts from its plain folder. Its Settings does nothing. The
    // full screen moves to View, where the game says whether it is possible, and the system adds no second row for it.
    private void PrepareSystemMenus()
    {
        NativeObject defaults = New("NSMutableDictionary");
        defaults.Do("setObject:forKey:", Class("NSNumber").Send("numberWithBool:", 0), Text("NSFullScreenMenuItemEverywhere"));
        Class("NSUserDefaults").Send("standardUserDefaults").Do("registerDefaults:", defaults);
        for (nint i = _mainMenu.Send("numberOfItems").Handle - 1; i >= 0; i--)
        {
            NativeObject menu = _mainMenu.Send("itemAtIndex:", i).Send("submenu");
            for (nint j = menu.Send("numberOfItems").Handle - 1; j >= 0; j--)
            {
                NativeObject row = menu.Send("itemAtIndex:", j);
                nint action = row.Send("action");
                if (action == Selector("orderFrontStandardAboutPanel:"))
                {
                    row.Do("setTarget:", _target);
                    row.Do("setAction:", Selector("showAbout:"));
                }
                else if (action == Selector("toggleFullScreen:") || row.Send("keyEquivalent").Asks("isEqualToString:", Text(",")))
                {
                    RemoveRow(menu, row: j);
                }
            }
        }
    }

    // The line above a group goes with the last row of the group.
    private static void RemoveRow(NativeObject menu, nint row)
    {
        menu.Do("removeItemAtIndex:", row);
        if (row > 0 && IsLine(row - 1) && (row == menu.Send("numberOfItems") || IsLine(row)))
        {
            menu.Do("removeItemAtIndex:", row - 1);
        }

        bool IsLine(nint index) => menu.Send("itemAtIndex:", index).Asks("isSeparatorItem");
    }

    private static void ShowAbout()
    {
        NativeObject options = New("NSMutableDictionary");
        options.Do("setObject:forKey:", Text(ApplicationIdentity.VersionText(SdlApplication.Version)), Text("ApplicationVersion"));
        // The build of the bundle is the same number. An empty text leaves it out.
        options.Do("setObject:forKey:", Text(""), Text("Version"));
        if (!SdlDisplayHost.RunningInMacBundle())
        {
            options.Do("setObject:forKey:", Text(ApplicationIdentity.Name), Text("ApplicationName"));
            byte[] png = WindowIcon.PngBytes(parchment: true);
            fixed (byte* bytes = png)
            {
                NativeObject data = Class("NSData").Send("dataWithBytes:length:", (nint)bytes, png.Length);
                NativeObject icon = Class("NSImage").Send("alloc").Send("initWithData:", data).Send("autorelease");
                if (icon != 0)
                {
                    options.Do("setObject:forKey:", icon, Text("ApplicationIcon"));
                }
            }
        }

        Application.Do("orderFrontStandardAboutPanelWithOptions:", options);
    }

    // An exception cannot pass AppKit, so both end here. Neither touches the game.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void RowPicked(nint self, nint selector, nint row)
    {
        try
        {
            s_shown?.Pick(new NativeObject(row).Send("tag"));
        }
        catch (Exception error)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: "MacMenuBar.RowPicked");
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void AboutPicked(nint self, nint selector, nint row)
    {
        try
        {
            ShowAbout();
        }
        catch (Exception error)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: "MacMenuBar.AboutPicked");
        }
    }

    private static NativeObject Application => Class("NSApplication").Send("sharedApplication");
}

/// <summary>
/// An object or a class of the Objective-C runtime of macOS. The desktop build has no binding of AppKit, and its menu needs
/// only messages with pointers and whole numbers.
/// </summary>
internal readonly record struct NativeObject(nint Handle)
{
    public static implicit operator nint(NativeObject value) => value.Handle;

    public static NativeObject Class(string name) => new(GetClass(name));

    /// <summary>A new object. The object that takes it keeps it, and the pool frees another one.</summary>
    public static NativeObject New(string type) => Class(type).Send("alloc").Send("init").Send("autorelease");

    public static NativeObject Text(string text)
    {
        nint bytes = Marshal.StringToCoTaskMemUTF8(text);
        try
        {
            return Class("NSString").Send("stringWithUTF8String:", bytes);
        }
        finally
        {
            Marshal.FreeCoTaskMem(bytes);
        }
    }

    /// <summary>Sends a message and gives the answer, which is nothing for a message to nothing.</summary>
    public NativeObject Send(string selector, params ReadOnlySpan<nint> arguments)
        => new(SendMessage(Handle, selector: Selector(selector), first: arguments.Length > 0 ? arguments[0] : 0, second: arguments.Length > 1 ? arguments[1] : 0));

    public void Do(string selector, params ReadOnlySpan<nint> arguments) => _ = Send(selector, arguments);

    /// <summary>The answer of a message that says yes or no. It has one byte.</summary>
    public bool Asks(string selector, params ReadOnlySpan<nint> arguments) => (Send(selector, arguments).Handle & 0xFF) != 0;

    /// <summary>A class with methods of this program. Each one takes the object that sent the message.</summary>
    public static NativeObject MakeClass(string name, params ReadOnlySpan<(string Selector, nint Method)> methods)
    {
        nint type = AllocateClass(Class("NSObject"), name: name, extraBytes: 0);
        foreach ((string selector, nint method) in methods)
        {
            _ = AddMethod(type, selector: Selector(selector), implementation: method, types: "v@:@");
        }

        RegisterClass(type);
        return new NativeObject(type);
    }

    private const string Library = "/usr/lib/libobjc.A.dylib";

    // Both registers of an argument that the message does not take are free, so one form of the function fits all.
    [DllImport(Library, EntryPoint = "objc_msgSend")]
    private static extern nint SendMessage(nint receiver, nint selector, nint first, nint second);

    [DllImport(Library, EntryPoint = "objc_getClass")]
    private static extern nint GetClass([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(Library, EntryPoint = "sel_registerName")]
    internal static extern nint Selector([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [DllImport(Library, EntryPoint = "objc_allocateClassPair")]
    private static extern nint AllocateClass(nint parent, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, nint extraBytes);

    [DllImport(Library, EntryPoint = "class_addMethod")]
    private static extern byte AddMethod(nint type, nint selector, nint implementation, [MarshalAs(UnmanagedType.LPUTF8Str)] string types);

    [DllImport(Library, EntryPoint = "objc_registerClassPair")]
    private static extern void RegisterClass(nint type);

    [DllImport(Library, EntryPoint = "objc_autoreleasePoolPush")]
    private static extern nint PushPool();

    [DllImport(Library, EntryPoint = "objc_autoreleasePoolPop")]
    private static extern void PopPool(nint pool);

    /// <summary>Runs code that makes objects outside of an event of AppKit, and frees them.</summary>
    public static void InPool(Action action)
    {
        nint pool = PushPool();
        try
        {
            action();
        }
        finally
        {
            PopPool(pool);
        }
    }
}
