using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

// The window on a small image (issue 778). It has the height of the image, and the two lists of songs have fewer
// entries. On a very low image the ornament below the title goes away, and everything moves up (issue 788).
public sealed partial class SoundDialog
{
    // The free rows below the two frames of the sound options.
    private const int FreeRowsBelowOptions = 40;

    private const int OrnamentRows = 27;

    public override void Loaded()
    {
        base.Loaded();
        Window.SmallLayout = ArrangeSmall;
        Window.TouchAreas = new TouchAreas([MusicVolumeSlider, EffectsVolumeSlider]);
    }

    private void ArrangeSmall()
    {
        int cut = Math.Max(0, val2: Window.WinHeight - Window.WindowManager.WinHeight);
        int lift = cut - Math.Min(cut, val2: FreeRowsBelowOptions);
        if (lift > 0)
        {
            NamedControl("TopLine").Visible = false;
            NamedControl("AOWImage4").Visible = false;
            NamedControl("SoundTab").Alignment.TopOffset -= lift;
            foreach (string name in (ReadOnlySpan<string>)["MainPnl", "HarpL", "HarpR"])
            {
                // The rest comes from the free rows above the tabs.
                NamedControl(name).Alignment.TopOffset -= Math.Min(lift, val2: OrnamentRows);
            }
        }

        PlayListPanel.WinHeight -= cut - lift;
        UIComponent settings = NamedControl("SettingsPnl");
        settings.WinHeight -= cut - lift;
        settings.WinTop -= lift;
        NamedControl("SQPnl").Alignment.BottomOffset -= Math.Min(cut, val2: FreeRowsBelowOptions);
        NamedControl("SFXPnl").Alignment.BottomOffset -= Math.Min(cut, val2: FreeRowsBelowOptions);
    }
}
