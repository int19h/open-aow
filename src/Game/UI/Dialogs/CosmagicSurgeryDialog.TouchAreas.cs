using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

public sealed partial class CosmagicSurgeryDialog
{
    public override void Loaded()
    {
        base.Loaded();
        Window.TouchAreas = new TouchAreas([(Button)NamedControl("PrevFaceBtn"), (Button)NamedControl("NextFaceBtn")]);
    }
}
