using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Aow.Game.UI.Commands;
using Aow.Platform;
using Aow.Rtl;
using ObjCRuntime;

namespace Aow.Ios;

/// <summary>
/// The menu bar of iPadOS 26 and later (docs/specs/platform.md section 3.1). The system builds it when it likes, so this
/// class keeps the last menus of the game and asks for a new build when they change.
/// </summary>
[SupportedOSPlatform("ios26.0")]
internal sealed unsafe class SystemMenuBar : IMenuBar
{
    private const string PickSelector = "openAoWPick:";

    // The system knows this name as the wish of the player to paste. The text field of SDL refuses it, so it comes here too.
    private const string PasteSelector = "paste:";

    private static readonly (MenuPlace Place, UIMenuIdentifier Identifier)[] s_places =
    [
        (MenuPlace.File, UIMenuIdentifier.File),
        (MenuPlace.Edit, UIMenuIdentifier.Edit),
        (MenuPlace.View, UIMenuIdentifier.View),
        (MenuPlace.Help, UIMenuIdentifier.Help),
    ];

    // The callback of the one menu bar of the process finds it here.
    private static SystemMenuBar? s_shown;

    private IReadOnlyList<MenuView> _menus = [];
    private Action<GameCommand>? _pick;

    // The commands with a key of the last build. The system gives the place in this list back.
    private readonly List<GameCommand> _keyCommands = [];
    private readonly PastedText _pastedText = new(RtlHost.Clipboard);
    private readonly KeyView _keys;
    private GameCommand? _paste;

    private SystemMenuBar(UIViewController controller)
    {
        // A key goes to a method of an object between the picture of the game and the application, and SDL made all of them.
        // The name of the method is ours, so it replaces nothing.
        _ = AddMethod(controller.Class.Handle, selector: Selector.GetHandle(PickSelector), implementation: (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&KeyPicked, types: "v@:@");
        _ = AddMethod(controller.Class.Handle, selector: Selector.GetHandle(PasteSelector), implementation: (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&PastePicked, types: "v@:@");
        RtlHost.Clipboard = _pastedText;
        _keys = new KeyView(controller);
        UIMainMenuSystem.SharedSystem.SetBuildConfiguration(new UIMainMenuSystemConfiguration(), buildHandler: Build);
    }

    public static void Attach(MainForm form, SdlDisplayHost display)
    {
        if (display.UIKitWindowHandle is var handle and not 0 && Runtime.GetNSObject<UIWindow>(handle) is { RootViewController: { } controller })
        {
            s_shown = new SystemMenuBar(controller);
            form.ShowMenus(s_shown, dialogs: new DocumentDialogs(controller));
            display.MenuPastes = true;
        }
        else
        {
            HostLog.Warning(RtlHost.Logger, text: "iPadOS: SDL's view controller is unavailable, so the commands of the game have no menu.");
        }
    }

    public void Show(IReadOnlyList<MenuView> menus, Action<GameCommand> pick)
    {
        _menus = menus;
        _pick = pick;
        _keys.TakeKeys();
        UIMainMenuSystem.SharedSystem.SetNeedsRebuild();
    }

    private void Build(IUIMenuBuilder builder)
    {
        _keyCommands.Clear();
        _paste = null;
        builder.RemoveMenu(Name(UIMenuIdentifier.Format));
        // The game has its own settings. The row of the system opens the page of the application in the Settings app.
        builder.RemoveMenu(Name(UIMenuIdentifier.Preferences));
        foreach ((MenuPlace place, UIMenuIdentifier identifier) in s_places)
        {
            MenuView? view = _menus.FirstOrDefault(menu => menu.Place == place);
            UIMenuElement[] rows = view is null ? [] : [.. view.Items.Select(Row)];
            if (view is null || place == MenuPlace.Help)
            {
                // The search field of the system stays in Help.
                builder.ReplaceChildrenOfMenu(Name(identifier), _ => rows);
            }
            else
            {
                builder.ReplaceMenu(Name(identifier), replacementMenu: UIMenu.Create(view.Title, image: null, identifier: identifier, options: 0, children: rows));
            }
        }
    }

    private static string Name(UIMenuIdentifier identifier) => identifier.GetConstant()!.ToString();

    private UIMenuElement Row(MenuItem item)
    {
        MenuRow row = item.Row;
        // The menus of the system have one character for the three dots.
        string title = row.Text.Replace("...", newValue: "\u2026");
        UIMenuElementAttributes attributes = row.IsPossible ? 0 : UIMenuElementAttributes.Disabled;
        UIMenuElementState state = row.IsChecked ? UIMenuElementState.On : UIMenuElementState.Off;
        if (row.Shortcut is not { } shortcut)
        {
            UIAction action = UIAction.Create(title, image: null, identifier: null, handler: _ => _pick?.Invoke(item.Command));
            action.Attributes = attributes;
            action.State = state;
            return action;
        }

        // Only a key command shows a key. Two of them with one selector need different property lists.
        UIKeyModifierFlags modifiers = UIKeyModifierFlags.Command | (shortcut.WithControl ? UIKeyModifierFlags.Control : 0);
        bool isPaste = item.Command.IsPaste;
        UIKeyCommand command = UIKeyCommand.Create(
            title,
            image: null,
            action: new Selector(isPaste ? PasteSelector : PickSelector),
            input: shortcut.Letter.ToString(),
            modifierFlags: modifiers,
            propertyList: isPaste ? null : NSNumber.FromInt32(_keyCommands.Count));
        command.Attributes = attributes;
        command.State = state;
        if (isPaste)
        {
            _paste = item.Command;
        }
        else
        {
            _keyCommands.Add(item.Command);
        }

        return command;
    }

    // An exception cannot pass UIKit.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void KeyPicked(nint self, nint selector, nint sender)
    {
        try
        {
            if (s_shown is { } shown
                && Runtime.GetNSObject<UICommand>(sender) is { PropertyList: NSNumber number }
                && number.Int32Value is var index
                && index < shown._keyCommands.Count)
            {
                shown._pick?.Invoke(shown._keyCommands[index]);
            }
        }
        catch (Exception error)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: "SystemMenuBar.KeyPicked");
        }
    }

    // The system lets the application read the clipboard here, because the player asked for it. The command runs later.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void PastePicked(nint self, nint selector, nint sender)
    {
        try
        {
            if (s_shown is { _paste: { } paste } shown)
            {
                shown._pastedText.Picked = UIPasteboard.General.String ?? "";
                shown._pick?.Invoke(paste);
            }
        }
        catch (Exception error)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: "SystemMenuBar.PastePicked");
        }
    }

    [DllImport(Constants.ObjectiveCLibrary, EntryPoint = "class_addMethod")]
    private static extern byte AddMethod(nint type, nint selector, nint implementation, [MarshalAs(UnmanagedType.LPUTF8Str)] string types);
}
