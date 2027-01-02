using System.Diagnostics.CodeAnalysis;
using Aow.Game.Events;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Graphics;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiStrings;

namespace Aow.Game.UI.Dialogs;

// The button that deletes the selected save. PlayerSaves is the one rule for a file that goes.
public sealed partial class FileDialogWindow
{
    /// <summary>
    /// The text of a button that does not take a press. The game draws every button with its text
    /// color and has no face for one that is off. Dark brown reads on the gold face and is weaker than black.
    /// </summary>
    private static readonly Color s_dimmedButtonText = new(72, 48, 24);

    /// <summary>The question this dialog asked. It is null once that question is answered or dropped.</summary>
    private MessageEventLog? _deleteQuestion;

    // The overlay that stood before the question. It comes back when the pending value is still this cover.
    private int _questionOverlay;
    private bool _questionOverlayRaised;

    public void DeleteButClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        AskToDelete();
    }

    /// <summary>The button takes a press only for a save the player owns in the load window or the save window.</summary>
    internal void ShowDeleteButton()
    {
        if (DeleteButton is null)
        {
            return;
        }

        bool on = Mode is FileDialogMode.Load or FileDialogMode.Save && PlayerSaves.CanDelete(RtlHost.Files, path: SelectedSavePath());
        DeleteButton.CaptureInput = on;
        DeleteButton.TextColor = on ? Color.Black : s_dimmedButtonText;
        DeleteButton.Text = PortMessage.Translate(PortText.DeleteSave);
        DeleteButton.Visible = true;
    }

    /// <summary>Asks once, with the name of the save. No is the answer until the player presses Yes.</summary>
    internal void AskToDelete()
    {
        if (DeleteButton is not { CaptureInput: true } || DeleteQuestionBlocks())
        {
            return;
        }

        if (UI.Find<MessageDialog>() is not { } message || message.Window is null || message.TitleLabel is null || message.MessageMemo is null || message.YesNoPanel is null)
        {
            return;
        }

        string path = SelectedSavePath();
        string name = RowName(FileList.Selected);
        if (!PlayerSaves.CanDelete(RtlHost.Files, path))
        {
            ShowDeleteButton();
            return;
        }

        MessageEventLog log = new(null, holder: UI.Engine)
        {
            Title = PortMessage.Translate(PortText.DeleteSaveTitle),
            Buttons = MessageEventLogButtons.YesNo,
            Layout = MessageEventLogLayout.Normal,
        };
        log.Message.Text = PortMessage.Format(PortText.DeleteSaveQuestion, arguments: [name]);
        _deleteQuestion = log;
        message.Window.KeyPressed -= DeleteQuestionKey;
        message.Window.KeyPressed += DeleteQuestionKey;
        message.Window.Hidden -= DeleteQuestionHidden;
        message.Window.Hidden += DeleteQuestionHidden;
        RaiseDeleteOverlay(message.Window);
        MessageDialog.ShowMessageEvent(message, eventLog: log, done: answered =>
        {
            DetachDeleteQuestion();
            if (answered is MessageEventLog { PressedButton: PressedEventLogButton.Yes })
            {
                CommitDelete(path);
            }
        });
    }

    /// <summary>The world dropped the question without an answer. The delete state ends with it.</summary>
    internal override void ForgetWorld() => DetachDeleteQuestion();

    /// <summary>Drops the question and the key handler, so a later question on this window keeps its own keys.</summary>
    private void DetachDeleteQuestion()
    {
        _deleteQuestion = null;
        if (UI.Find<MessageDialog>() is { Window: { } window })
        {
            window.KeyPressed -= DeleteQuestionKey;
            window.Hidden -= DeleteQuestionHidden;
        }

        LowerDeleteOverlay();
    }

    /// <summary>A press does nothing while the question is pending or shown. A dropped question ends the state.</summary>
    private bool DeleteQuestionBlocks()
    {
        if (_deleteQuestion is null)
        {
            return false;
        }

        if (UI.Find<MessageDialog>() is { } message && message.Holds(_deleteQuestion))
        {
            return true;
        }

        DetachDeleteQuestion();
        return false;
    }

    /// <summary>Enter and Escape both give No, the default of this question.</summary>
    [SuppressMessage("Style", "IDE0060:Remove unused parameter", Justification = "KeyPressed passes the sender, and this handler reads only the key.")]
    internal void DeleteQuestionKey(object? sender, KeyEventArgs args)
    {
        if (args.Key is VirtualKey.Enter or VirtualKey.Escape)
        {
            AnswerDeleteQuestionNo();
        }
    }

    private void AnswerDeleteQuestionNo()
    {
        if (!DeleteQuestionIsOpen() || UI.Find<MessageDialog>() is not { } message || message.Window is not { Visible: true })
        {
            return;
        }

        message.NoBtnClick();
    }

    /// <summary>The file window closed from outside. The question, shown or still waiting, is No.</summary>
    private void CloseDeleteQuestionAsNo()
    {
        if (_deleteQuestion is null || UI.Find<MessageDialog>() is not { } message)
        {
            DetachDeleteQuestion();
            return;
        }

        MessageEventLog question = _deleteQuestion;
        if (ReferenceEquals(message.ShownEvent, question))
        {
            if (message.Window is { Visible: true })
            {
                message.NoBtnClick();
                return;
            }

            DetachDeleteQuestion();
            return;
        }

        if (message.Holds(question))
        {
            message.DeclineHeld(question);
            return;
        }

        DetachDeleteQuestion();
    }

    private void DeleteQuestionHidden(object? sender, EventArgs args)
    {
        _ = sender;
        _ = args;
        if (_deleteQuestion is null || UI.Find<MessageDialog>() is not { } message || message.Holds(_deleteQuestion))
        {
            return;
        }

        DetachDeleteQuestion();
    }

    // The question covers this window the way the other questions cover what is under them.
    // The overlay rises to the question, so a click does not reach the file window.
    // When the pending value is still that cover, the question puts the earlier value back.
    // When it is something else, somebody else has the overlay and the question changes neither value.
    private void RaiseDeleteOverlay(Window question)
    {
        if (_questionOverlayRaised || UI.General?.Manager is not { } manager)
        {
            return;
        }

        int cover = question.Priority;
        if (manager.PendingOverlayPriority >= cover)
        {
            return;
        }

        _questionOverlay = manager.PendingOverlayPriority;
        _questionOverlayRaised = true;
        manager.RestoreOverlay(cover, pending: cover);
    }

    private void LowerDeleteOverlay()
    {
        if (!_questionOverlayRaised)
        {
            return;
        }

        _questionOverlayRaised = false;
        if (UI.General?.Manager is not { } manager || UI.Find<MessageDialog>()?.Window is not { } question)
        {
            return;
        }

        if (manager.PendingOverlayPriority != question.Priority)
        {
            return;
        }

        manager.RestoreOverlay(_questionOverlay, pending: _questionOverlay);
    }

    private bool DeleteQuestionIsOpen()
    {
        return _deleteQuestion is not null
            && UI.Find<MessageDialog>() is { Window.Visible: true, YesNoPanel.Visible: true } message
            && ReferenceEquals(message.ShownEvent, _deleteQuestion);
    }

    private void CommitDelete(string path)
    {
        try
        {
            PlayerSaves.Delete(RtlHost.Files, path);
        }
        catch (FileNotFoundException)
        {
            RereadAfterDelete(BareFileName(path));
            return;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            PresentFileError(PlayerFiles.Reason(error));
            RereadAfterDelete(BareFileName(path));
            return;
        }

        RereadAfterDelete(BareFileName(path));
    }

    // The row of an installed file of the same name stays, and the button turns off for it. Any other
    // delete selects the next save, or the one before it when the deleted row was the last. The list
    // stays at its place.
    private void RereadAfterDelete(string deletedName)
    {
        int offset = FileList.ListOffset;
        string next = NextFileName(deletedName);
        FindFiles();
        string keep = FileList.Items.IndexOf(deletedName) >= 0 ? deletedName : next;
        RestoreSelectedName(keep);
        int count = FileList.Items.Count;
        int keptOffset = count == 0 ? 0 : Math.Min(offset, val2: count - 1);
        FileList.ListOffset = keptOffset;
        SaveList.ListOffset = keptOffset;
        DateList.ListOffset = keptOffset;
        SaveScrollBar?.Position = keptOffset;

        FileLBChange(FileList);
        if (keep.Length == 0)
        {
            ClearNameLeftByTheRow(deletedName);
        }
    }

    // The load window is empty after the last row. In the save window a typed name stays, and the name of the row goes.
    private void ClearNameLeftByTheRow(string deletedName)
    {
        if (SaveFileNameEdit is null || FileNameEdit is null)
        {
            return;
        }

        bool fromTheRow = SaveFileNameEdit.Text == deletedName;
        if (Mode == FileDialogMode.Load || (Mode == FileDialogMode.Save && fromTheRow))
        {
            SaveFileNameEdit.Text = "";
            FileNameEdit.Text = "";
        }
    }

    private string NextFileName(string name)
    {
        int index = -1;
        for (int i = 0; i < _rows.Count; i++)
        {
            if (!_rows[i].IsDirectory && _rows[i].Name == name)
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            return "";
        }

        for (int i = index + 1; i < _rows.Count; i++)
        {
            if (!_rows[i].IsDirectory)
            {
                return _rows[i].Name;
            }
        }

        for (int i = index - 1; i >= 0; i--)
        {
            if (!_rows[i].IsDirectory)
            {
                return _rows[i].Name;
            }
        }

        return "";
    }

    private bool NameFieldEdits()
        => SaveFileNameEdit is { Editable: true, Redraw: true, Visible: true };

    private string SelectedSavePath()
    {
        if (FileList is null || IsEmpty(RowName(FileList.Selected)) || RowIsDirectory(FileList.Selected))
        {
            return "";
        }

        string path = RtlHost.Files.CurrentDirectory;
        if (path.Length > 0 && path[^1] != '\\')
        {
            path += "\\";
        }

        return path + RowName(FileList.Selected);
    }
}
