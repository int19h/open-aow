namespace Aow.Game.UI.Dialogs;

/// <summary>The button samples <see cref="General.PlayButtonSound"/> plays. The value is the
/// kind the original passed. The sample file is named in the method.</summary>
public enum ButtonSound : byte
{
    /// <summary>The ordinary button. The sample is Sfx\Int\Btn1.wav.</summary>
    Click = 0,

    /// <summary>A box becoming checked. The sample is Sfx\Int\Btn5.wav. The city and production
    /// screens play this sample on every change of an activity box.</summary>
    Check = 1,

    /// <summary>A box becoming clear. The sample is Sfx\Int\Btn6.wav.</summary>
    Uncheck = 2,

    /// <summary>The start menu. The sample is Sfx\Int\Btn3.wav.</summary>
    Menu = 3,
}
