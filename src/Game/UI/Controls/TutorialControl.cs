// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;

using Aow.Formats.Tree;
using Aow.Game.Events;

using Aow.Game.Session;

using Aow.Game.World.Map;

namespace Aow.Game.UI.Controls;

// list of shown message IDs
public sealed class TutorialControl(CustomNode? owner) : EngineObject(owner)
{
    private readonly List<int> _shownMessages = [];

    // The stored default of _shownMessages, 0 from the constructor. A load keeps a different one.
    private int _shownMessagesDefault;

    // AoWHSMap.PAS:11
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        _shownMessagesDefault = persister.Int32List(name: "ShownMessages", list: _shownMessages, defaultValue: _shownMessagesDefault);
    }

    // AoWHSMap.PAS:16
    public void ShowMessage(int id, bool isImmediate, bool isShownOnce, bool showsDuringBattle = false)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.GameType == GameType.Tutorial && strategicMap.TextControl.FindId(id) is not null)
        {
            if (isShownOnce && _shownMessages.IndexOf(id) != -1)
            {
                return;
            }

            TutorialMessageEventLog log = new(null, holder: CreationHolder());
            TextControlItem? textControlItem = Engine.StrategicMap.TextControl.FindId(id);
            // The method tests the message number before it makes the log.
            log.Message.Assign(textControlItem!.Text);
            log.ShowsDuringBattle = showsDuringBattle;
            Engine.StrategicMap.TriggerExecuteEventLog(log, isImmediate: isImmediate, done: null);
            _shownMessages.Add(id);
        }
    }
}
