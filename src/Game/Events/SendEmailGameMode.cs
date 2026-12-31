namespace Aow.Game.Events;

/// <summary>
/// How the turn file of an email game goes out: the choice in the send dialog, which stays in
/// <see cref="SendEmailGameEventLog.Mode"/>.
/// </summary>
public enum SendEmailGameMode
{
    /// <summary>The game sends the file by SMTP.</summary>
    Automated = 0,

    /// <summary>The player saves the file and sends it.</summary>
    Manual = 1,

    /// <summary>
    /// No choice. The next human's turn opens the dialog with it, and the dialog picks the check box
    /// from the SMTP server setting. The exit button leaves it, and the game ends without a send.
    /// </summary>
    None = 2,
}
