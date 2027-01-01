using Aow.Game;

using Aow.Rtl;

namespace Aow.Engine.Nodes;

public partial class EngineObjectEditor
{
    // The popup hooks of the editor shell. No editor class overrides them yet: they join the
    // IEngineObjectEditorClass descriptor when the first one does.
    public static void UpdateMultiPopupMenu(EngineObject engineObject, GameEngine engine, in EditModes handled, PopupMenu menu, List<EngineObject?> objects) { }

    public static void UpdatePopupMenu(EngineObject engineObject, GameEngine engine, in EditModes handled, PopupMenu menu) { }
}
