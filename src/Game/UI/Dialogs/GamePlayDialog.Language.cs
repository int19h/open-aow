using Aow.Game.Text;
using Aow.Rtl.Localize;

namespace Aow.Game.UI.Dialogs;

// The language of the game (docs/specs/texts.md). The original has no such row. The layout has it below the row of the
// movement speed (docs/specs/deviations.md section 364).
public sealed partial class GamePlayDialog
{
    private IReadOnlyList<LanguageChoice> _languages = [];

    private void ShowLanguages()
    {
        string savedTag = UI.Engine.Registry.ReadLanguageTag();
        IReadOnlyList<LanguageChoice> installed = LanguageList.Read();
        // A language whose files are gone stays in the settings until the player picks another one.
        _languages = installed.Any(language => LocalizationLanguage.TagComparer.Equals(language.Tag, savedTag)) ? installed : [.. installed, new(savedTag, Name: LanguageNames.Of(savedTag))];
        LanguageComboBox.Items.Clear();
        int selected = 0;
        for (int i = 0; i < _languages.Count; i++)
        {
            _ = LanguageComboBox.Items.Add(_languages[i].Name);
            if (LocalizationLanguage.TagComparer.Equals(_languages[i].Tag, savedTag))
            {
                selected = i;
            }
        }

        LanguageComboBox.Selected = selected;
    }

    private void SaveLanguage()
    {
        if (LanguageComboBox is not { Selected: >= 0 and var selected } || selected >= _languages.Count)
        {
            return;
        }

        string chosen = _languages[selected].Tag;
        string? saved = UI.Engine.Registry.ReadSavedLanguageTag();
        if (saved is not null && LocalizationLanguage.TagComparer.Equals(chosen, saved))
        {
            return;
        }

        UI.Engine.Registry.WriteLanguageTag(chosen);
        // The player can go back to the language that runs, and then nothing waits for the next start.
        if (!LocalizationLanguage.TagComparer.Equals(chosen, LocalizationRuntime.RunningTag))
        {
            // The same OK can have shown that the password did not change. Both lines stay.
            string[] shown = UI.MessageDialog.Window.Visible ? [.. UI.MessageDialog.MessageMemo.Items] : [""];
            MessageDialog.ShowNotice(UI.MessageDialog, lines: [.. shown, PortMessage.Translate(PortText.LanguageNextStart)]);
        }
    }
}
