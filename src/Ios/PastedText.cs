using Aow.Rtl.Host;

namespace Aow.Ios;

/// <summary>
/// The clipboard of the game on a system that gives its text only while the player picks Paste. The menu reads the text at
/// the pick, and the game takes it once, between two updates.
/// </summary>
internal sealed class PastedText(IClipboardService clipboard) : IClipboardService
{
    /// <summary>The text of the pick that the game did not take yet.</summary>
    public string? Picked { private get; set; }

    public string Text
    {
        get
        {
            string? picked = Picked;
            Picked = null;
            return picked ?? clipboard.Text;
        }
    }
}
