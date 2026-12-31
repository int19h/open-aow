using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

public sealed partial class DisjunctionDialog
{
    public override void Loaded()
    {
        base.Loaded();
        EnchantmentList?.WheelScrollBar = EnchantmentsScrollBar;

        Window.SmallLayout = ArrangeSmall;
        Window.TouchAreas = new TouchAreas([ChanceSlider]);
    }
}
