namespace Aow.Game.UI.Dialogs;

public sealed partial class MagicWindow
{
    public override void Loaded()
    {
        base.Loaded();
        PowerSourceList?.WheelScrollBar = PowerScrollBar;

        GlobalEnchantmentList?.WheelScrollBar = GlobalEnchantmentScrollBar;

        GlobalNameList?.WheelScrollBar = GlobalEnchantmentScrollBar;

        EnchantmentList?.WheelScrollBar = EnchantmentScrollBar;

        BindingList?.WheelScrollBar = EnchantmentScrollBar;

        // The original keeps a new place of this window only when its size changes too (deviations.md section 365).
        Window.Changed += (_, _) => DlgResize();
    }
}
