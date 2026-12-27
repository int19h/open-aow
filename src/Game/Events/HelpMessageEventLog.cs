// Translated from EventLog.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

using Aow.Rtl;

namespace Aow.Game.Events;

// message, help title, mode
public partial class HelpMessageEventLog : EventLog
{
    // EventLog.pas:860
    public HelpMessageEventLog(CustomNode? owner, EngineObject holder) : base(owner, holder: holder)
    {
        Message = [];
        HelpFileName = AbilityRules.TranslateResourceString(GetEngine(), text: s_helpText);
        Mode = 0;
    }

    public DelphiStringList Message { get; }
    public string HelpFileName { get; set; } = "";
    public int Mode { get; }

    private static readonly string s_helpText = "Help";
}
