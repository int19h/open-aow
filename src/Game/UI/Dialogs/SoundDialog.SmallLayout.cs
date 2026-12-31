using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

// The window on a small image (issue 778). It has the height of the image, and the two lists of songs have fewer
// entries.
public sealed partial class SoundDialog
{
    // The free rows below the two frames of the sound options.
    private const int FreeRowsBelowOptions = 40;

    public override void Loaded()
    {
        base.Loaded();
        Window.SmallLayout = ArrangeSmall;
        Window.TouchAreas = new TouchAreas([MusicVolumeSlider, EffectsVolumeSlider]);
    }

    private void ArrangeSmall()
    {
        int cut = Math.Max(0, val2: Window.WinHeight - Window.WindowManager.WinHeight);
        PlayListPanel.WinHeight -= cut;
        NamedControl("SettingsPnl").WinHeight -= cut;
        NamedControl("SQPnl").Alignment.BottomOffset -= Math.Min(cut, val2: FreeRowsBelowOptions);
        NamedControl("SFXPnl").Alignment.BottomOffset -= Math.Min(cut, val2: FreeRowsBelowOptions);
    }
}
