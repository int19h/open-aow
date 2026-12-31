using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

public sealed partial class ItemsFoundDialog
{
    public override void Loaded()
    {
        base.Loaded();
        Window.TouchAreas = new TouchAreas([LeftButton, RightButton]);
    }
}
