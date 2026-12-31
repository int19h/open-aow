namespace Aow.Game.UI.Dialogs;

/// <summary>
/// What the file dialog is choosing. The comment on FinishDialog names the three values.
/// </summary>
public enum FileDialogMode : byte
{
    Load = 0,
    Save = 1,
    SelectMap = 2,
}
