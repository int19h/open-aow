// Translated from AoWSoundDlg.pas.
using Aow.Game.Audio;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;
using static Aow.Rtl.RtlHost;
namespace Aow.Game.UI.Dialogs;

// sound quality, sound settings (rate, music, DirectSound, window, Sfx, voices)
public sealed partial class SoundDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public ListBox SongList { get; private set; } = null!;
    public Panel PlayListPanel { get; private set; } = null!;
    public ListBox PlayList { get; private set; } = null!;
    public Button AddButton { get; private set; } = null!;
    public Button RemoveButton { get; private set; } = null!;
    public Button PlayButton { get; private set; } = null!;
    public Label CurrentSongLabel { get; private set; } = null!;
    public Panel MainPanel { get; private set; } = null!;
    public CheckBox SoundQualityNoneCheckBox { get; private set; } = null!;
    public CheckBox SoundQualityLowCheckBox { get; private set; } = null!;
    public CheckBox SoundQualityMediumCheckBox { get; private set; } = null!;
    public CheckBox SoundQualityHighCheckBox { get; private set; } = null!;
    public CheckBox MusicEnabledCheckBox { get; private set; } = null!;
    public CheckBox EffectsEnabledCheckBox { get; private set; } = null!;
    public HorizontalScrollBar MusicVolumeSlider { get; private set; } = null!;
    public HorizontalScrollBar EffectsVolumeSlider { get; private set; } = null!;
    public VerticalScrollBar SongScrollBar { get; private set; } = null!;
    public CheckBox DirectSoundEnabledCheckBox { get; private set; } = null!;

    public int SoundQuality { get; set; }

    /// <summary>The settings of the sound quality. The registry holds this number, and a number that is not
    /// one of these stays as it is, so the quality is no enum.</summary>
    internal const int NoSound = 0;
    internal const int LowSoundQuality = 1;
    internal const int MediumSoundQuality = 2;
    internal const int HighSoundQuality = 3;

    public SoundSettings Settings { get; internal set; }

    // AoWSoundDlg.pas:108
    public void CloseClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    // AoWSoundDlg.pas:114
    public void MusicVolumeChange() => AudioPlayback.SetMusicVolume(MusicVolumeSlider.Position);

    // AoWSoundDlg.pas:119
    public void SFXVolumeChange() => AudioPlayback.SetSfxVolume(EffectsVolumeSlider.Position);

    // AoWSoundDlg.pas:124
    public void RemoveBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        AudioHost.SongPlayer.Songs.Delete(PlayList.Selected);
        if (AudioHost.SongPlayer.CurrentIndex == -1)
        {
            int count = AudioHost.SongPlayer.Songs.Count;
            if (PlayList.Selected < count)
            {
                _ = AudioHost.SongPlayer.Play(PlayList.Selected);
            }
            else
            {
                if (AudioHost.SongPlayer.Songs.Count != 0)
                {
                    int songsCount = AudioHost.SongPlayer.Songs.Count;
                    _ = AudioHost.SongPlayer.Play(songsCount - 1);
                }
            }
        }

        SoundSetup();
    }

    // AoWSoundDlg.pas:134
    public void SoundSetup()
    {
        PlayList.Items.Clear();
        for (int i = 0, last = AudioHost.SongPlayer.SongNames.Count - 1; i <= last; i++)
        {
            string songName = AudioHost.SongPlayer.SongNames[i];
            _ = PlayList.Items.Add(songName);
        }

        PlayList.Selected = AudioHost.SongPlayer.CurrentIndex;
        PlayList.Sized = false;
        if (PlayList.Selected == -1)
        {
            RemoveButton.Visible = false;
            PlayButton.Visible = false;
            CurrentSongLabel.Text = "";
        }
        else
        {
            RemoveButton.Visible = true;
            PlayButton.Visible = true;
            string songName = AudioHost.SongPlayer.SongNames[PlayList.Selected];
            CurrentSongLabel.Text = songName;
        }

        MainPanel.IsDrawn = false;
        PlayListPanel.IsDrawn = false;
        MusicEnabledCheckBox.Checked = Settings.MusicEnabled;
        EffectsEnabledCheckBox.Checked = Settings.SfxEnabled;
        DirectSoundEnabledCheckBox.Checked = Settings.UseDirectSound;
        SoundQualityNoneCheckBox.Checked = SoundQuality == NoSound;
        SoundQualityLowCheckBox.Checked = SoundQuality == LowSoundQuality;
        SoundQualityMediumCheckBox.Checked = SoundQuality == MediumSoundQuality;
        SoundQualityHighCheckBox.Checked = SoundQuality == HighSoundQuality;
    }

    // AoWSoundDlg.pas:165
    public void PlayBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        PlayList.IsDrawn = false;
        _ = AudioHost.SongPlayer.Play(PlayList.Selected);
    }

    // AoWSoundDlg.pas:172
    public void SongChange()
    {
        string songName = AudioHost.SongPlayer.SongNames[AudioHost.SongPlayer.CurrentIndex];
        CurrentSongLabel.Text = songName;
        MainPanel.IsDrawn = false;
        PlayList.IsDrawn = false;
    }

    // AoWSoundDlg.pas:179
    public void FindFiles()
    {
        SongList.Items.Clear();
        _songFiles.Clear();
        if (!Files.SetCurrentDirectory($"{UI.Engine.StartupDirectory}\\Songs"))
        {
            return;
        }
        string directory = Files.CurrentDirectory;
        if (Copy(directory, index: directory.Length, count: 1) == "\\")
        {
            directory = Copy(directory, index: 1, count: directory.Length - 1);
        }

        List<(string FileName, string Title)> songs = [];
        foreach (RtlFileEntry entry in Files.FindEntries($"{directory}\\*.*", attributes: DelphiFiles.FileAttributeDirectory))
        {
            if (entry.Name is not "." and not "..")
            {
                if (UpperCase(Copy(entry.Name, index: entry.Name.Length - 3, count: 4)) == ".S3M" || UpperCase(Copy(entry.Name, index: entry.Name.Length - 2, count: 3)) == ".IT")
                {
                    string fileName = $"Songs\\{entry.Name}";
                    string title = AudioPlayback.GetSongName(fileName);
                    songs.Add((fileName, title));
                }
            }
        }

        Comparer<string> textComparer = Comparer<string>.Create((first, second) =>
        {
            int textOrder = CompareText(first, b: second);
            return textOrder == 0 ? first.Length - second.Length : textOrder;
        });
        foreach ((string fileName, string title) in songs.OrderBy(song => song.Title, comparer: textComparer).ThenBy(song => song.FileName, comparer: textComparer))
        {
            _ = _songFiles.Add(fileName);
            _ = SongList.Items.Add(title);
        }
        SongList.Selected = -1;
        SongList.ListOffset = 0;
        SongScrollBar.Position = 0;
    }

    // AoWSoundDlg.pas:206
    public void SongLBChange()
    {
        if (SongList.Selected > -1)
        {
            AddButton.Visible = true;
        }
    }

    // AoWSoundDlg.pas:211
    public void AddBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        string songFile = _songFiles[SongList.Selected];
        _ = AudioHost.SongPlayer.Songs.Add(songFile);
        SoundSetup();
    }

    // AoWSoundDlg.pas:218
    public void SoundDialogCreate() => _songFiles = [];

    // AoWSoundDlg.pas:228
    public void PlayLBChange()
    {
        if (PlayList.Selected > -1)
        {
            RemoveButton.Visible = true;
            PlayButton.Visible = true;
        }
    }

    // AoWSoundDlg.pas:237
    public void SQCB1Change(CheckBox sender)
    {
        if (SoundQualityNoneCheckBox.Checked)
        {
            AudioPlayback.ReleaseSoundSystem();
            SoundQuality = NoSound;
            CurrentSongLabel.Text = "";
            PlayList.IsDrawn = false;
            MainPanel.IsDrawn = false;
        }

        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWSoundDlg.pas:251
    public void SQCB2Change(CheckBox sender)
    {
        if (SoundQualityLowCheckBox.Checked)
        {
            SoundQuality = LowSoundQuality;
            if (SoundSystemStatus().Contains(SoundSystemStatuses.Activated))
            {
                SoundSettings outputModeSettings = Settings;
                outputModeSettings.OutputMode = SoundOutputModes.Mono | SoundOutputModes.Bits8;
                Settings = outputModeSettings;
                SoundSettings sampleRateSettings = Settings;
                sampleRateSettings.SampleRate = SoundSettings.LowSampleRate;
                Settings = sampleRateSettings;
                _ = SetSoundSettings(Settings);
            }
            else
            {
                SoundSettings outputModeSettings = Settings;
                outputModeSettings.OutputMode = SoundOutputModes.Mono | SoundOutputModes.Bits8;
                Settings = outputModeSettings;
                SoundSettings sampleRateSettings = Settings;
                sampleRateSettings.SampleRate = SoundSettings.LowSampleRate;
                Settings = sampleRateSettings;
                StartSoundSystem();
            }
        }

        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWSoundDlg.pas:273
    public void SQCB3Change(CheckBox sender)
    {
        if (SoundQualityMediumCheckBox.Checked)
        {
            SoundQuality = MediumSoundQuality;
            if (SoundSystemStatus().Contains(SoundSystemStatuses.Activated))
            {
                SoundSettings outputModeSettings = Settings;
                outputModeSettings.OutputMode = SoundOutputModes.Stereo | SoundOutputModes.Bits16;
                Settings = outputModeSettings;
                SoundSettings sampleRateSettings = Settings;
                sampleRateSettings.SampleRate = SoundSettings.FullSampleRate;
                Settings = sampleRateSettings;
                _ = SetSoundSettings(Settings);
            }
            else
            {
                SoundSettings outputModeSettings = Settings;
                outputModeSettings.OutputMode = SoundOutputModes.Stereo | SoundOutputModes.Bits16;
                Settings = outputModeSettings;
                SoundSettings sampleRateSettings = Settings;
                sampleRateSettings.SampleRate = SoundSettings.FullSampleRate;
                Settings = sampleRateSettings;
                StartSoundSystem();
            }
        }

        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWSoundDlg.pas:295
    public void SQCB4Change(CheckBox sender)
    {
        if (SoundQualityHighCheckBox.Checked)
        {
            SoundQuality = HighSoundQuality;
            if (SoundSystemStatus().Contains(SoundSystemStatuses.Activated))
            {
                SoundSettings outputModeSettings = Settings;
                outputModeSettings.OutputMode = SoundOutputModes.Stereo | SoundOutputModes.Bits16 | SoundOutputModes.HighQuality;
                Settings = outputModeSettings;
                SoundSettings sampleRateSettings = Settings;
                sampleRateSettings.SampleRate = SoundSettings.FullSampleRate;
                Settings = sampleRateSettings;
                _ = SetSoundSettings(Settings);
            }
            else
            {
                SoundSettings outputModeSettings = Settings;
                outputModeSettings.OutputMode = SoundOutputModes.Stereo | SoundOutputModes.Bits16 | SoundOutputModes.HighQuality;
                Settings = outputModeSettings;
                SoundSettings sampleRateSettings = Settings;
                sampleRateSettings.SampleRate = SoundSettings.FullSampleRate;
                Settings = sampleRateSettings;
                StartSoundSystem();
            }
        }

        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWSoundDlg.pas:317
    public void PlayLBDrawItem(in Rect rowRectangle, int index, ref readonly LockedSurface lockedSurface)
    {
        if (AudioHost.SongPlayer.CurrentIndex == index)
        {
            ImageDraw.Required(UI.Graphics.SoundWindow, index: 2).ShowClipped(rowRectangle.Left, rowRectangle.Top, lockedSurface);
        }
    }

    // AoWSoundDlg.pas:322
    public void MusicEnabledChkChange(CheckBox sender)
    {
        SoundSettings settings = Settings;
        settings.MusicEnabled = MusicEnabledCheckBox.Checked;
        Settings = settings;
        _ = SetMusicEnabled(Settings.MusicEnabled);
        if (Settings.MusicEnabled && SoundQuality != 0)
        {
            _ = AudioHost.SongPlayer.Play(0);
        }

        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWSoundDlg.pas:331
    public void SFXEnabledChkChange(CheckBox sender)
    {
        SoundSettings settings = Settings;
        settings.SfxEnabled = EffectsEnabledCheckBox.Checked;
        Settings = settings;
        _ = SetSfxEnabled(Settings.SfxEnabled);
        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWSoundDlg.pas:339
    public void DirectSoundEnabledChkChange(CheckBox sender)
    {
        SoundSettings settings = Settings;
        settings.UseDirectSound = DirectSoundEnabledCheckBox.Checked;
        Settings = settings;
        if (SoundSystemStatus().Contains(SoundSystemStatuses.Activated))
        {
            _ = SetSoundSettings(Settings);
        }

        if (sender.Checked)
        {
            UI.General.PlayButtonSound(ButtonSound.Check);
        }
        else
        {
            UI.General.PlayButtonSound(ButtonSound.Uncheck);
        }
    }

    // AoWSoundDlg.pas:347
    public void SoundTabChange() => UI.General.PlayButtonSound(ButtonSound.Click);

    // AoWSoundDlg.pas:352
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    // SoundDialogCreate sets it.
    private DelphiStringList _songFiles = null!;

    // A new sound system starts at full volume and without a song. The original left both so
    // (deviations.md section 163).
    private void StartSoundSystem()
    {
        if (!AudioPlayback.InitializeSoundSystem("Galaxy", Settings))
        {
            return;
        }

        MusicVolumeChange();
        SFXVolumeChange();
        if (Settings.MusicEnabled)
        {
            _ = AudioHost.SongPlayer.Play(0);
        }
    }

    private static SoundSystemStatuses SoundSystemStatus()
    {
        return AudioHost.SoundSystem is not null
            ? AudioHost.SoundSystem.Status
            : SoundSystemStatuses.None;
    }

    private static bool SetMusicEnabled(bool isEnabled) => AudioHost.SoundSystem is not null && AudioHost.SoundSystem.SetMusicEnabled(isEnabled);

    private static bool SetSfxEnabled(bool isEnabled) => AudioHost.SoundSystem is not null && AudioHost.SoundSystem.SetSfxEnabled(isEnabled);

    private static bool SetSoundSettings(in SoundSettings settings) => AudioHost.SoundSystem is not null && AudioHost.SoundSystem.SetSoundSettings(in settings);
}
