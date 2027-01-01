using System.Runtime.CompilerServices;
using Aow.Game.UI.Windows;
using Aow.Rtl.Localize;

namespace Aow.Game.UI.Controls;

internal static class LocalizationProperties
{
    [ModuleInitializer]
    internal static void Register()
    {
        TranslatorProperties.Register<Label>("Text", read: control => control.Text, (control, value) => control.Text = value);
        TranslatorProperties.Register<Button>("Text", read: control => control.Text, (control, value) => control.Text = value);
        TranslatorProperties.Register<CheckBox>("Text", read: control => control.Text, (control, value) => control.Text = value);
        TranslatorProperties.Register<Edit>("Text", read: control => control.Text, (control, value) => control.Text = value);
        TranslatorProperties.RegisterStrings<Control>("ToolTipText", control => control.ToolTipText);
        TranslatorProperties.RegisterStrings<ComboBox>("Items", control => control.Items);
        TranslatorProperties.RegisterStrings<HtmlMemo>("Items", control => control.Items);
        TranslatorProperties.RegisterStrings<ListBox>("Items", control => control.Items);
        TranslatorProperties.RegisterStrings<Memo>("Items", control => control.Items);
        TranslatorProperties.RegisterStrings<TabPanel>("Items", control => control.Items);
        TranslatorProperties.RegisterStrings<Menu>("Items", read: menu => menu.Items);
        TranslatorProperties.RegisterStrings<MenuBar>("Items", read: bar => bar.Items);
    }
}
