using System.Collections.Immutable;
using Aow.Rtl;

namespace Aow.Platform.Import;

/// <summary>The dialogs of the system for a file and for a folder. A test answers in their place.</summary>
internal interface IFileDialogs
{
    /// <summary>The path that the player chose, or null after Cancel. The task fails when the system has no dialog.</summary>
    Task<string?> ChooseAsync(bool folder);
}

/// <summary>A button of the screen.</summary>
internal enum ImportAction
{
    TryAgain,
    ChooseFolder,
    ChooseFile,
    Cancel,
}

/// <summary>
/// What the screen of the desktop shows and what its buttons do, without a window. The window thread calls it. The checks and
/// the import run on another thread, and <see cref="Update"/> takes their results.
/// </summary>
internal sealed class DesktopImportModel(DesktopGameFiles files, DesktopStart.Ask ask, IFileDialogs dialogs) : IDisposable
{
    private readonly CancellationTokenSource _closed = new();
    private CancellationTokenSource? _import;
    private Task<string?>? _dialog;
    private Task<DesktopStart>? _work;
    private bool _choosesFolder;
    private double _done;
    private int _focus;

    public string Title { get; } = ImportScreenText.TitleFor(ask.Mode);

    public string Explanation { get; } = ImportScreenText.DesktopExplanation(ask.Mode);

    /// <summary>Why the last choice, or the place of an earlier start, does not serve.</summary>
    public string? Message { get; private set; } = ask.Message;

    /// <summary>The part of the files that is unpacked, from 0 to 1, or null when nothing is unpacked.</summary>
    public double? Progress => _import is null ? null : Volatile.Read(ref _done);

    /// <summary>Where the game starts. The screen ends when it is set.</summary>
    public DesktopStart.Play? Chosen { get; private set; }

    public ImmutableArray<ImportAction> Actions
        => _import is not null ? [ImportAction.Cancel]
            : ask.CanTryAgain ? [ImportAction.TryAgain, ImportAction.ChooseFolder, ImportAction.ChooseFile]
            : [ImportAction.ChooseFolder, ImportAction.ChooseFile];

    /// <summary>False while a dialog of the system is open and while a folder is checked.</summary>
    public bool IsEnabled => _dialog is null && (_import is null ? _work is null : !_import.IsCancellationRequested);

    /// <summary>The button that the Enter key presses.</summary>
    public ImportAction Focused => Actions[Math.Min(_focus, Actions.Length - 1)];

    public void MoveFocus(int step)
    {
        int count = Actions.Length;
        _focus = (Math.Min(_focus, count - 1) + step + count) % count;
    }

    public void Press(ImportAction action)
    {
        if (!IsEnabled || !Actions.Contains(action))
        {
            return;
        }

        if (action == ImportAction.Cancel)
        {
            _import?.Cancel();
            return;
        }

        _focus = Actions.IndexOf(action);
        if (action == ImportAction.TryAgain)
        {
            _work = Task.Run(files.Next);
            return;
        }

        _choosesFolder = action == ImportAction.ChooseFolder;
        _dialog = dialogs.ChooseAsync(_choosesFolder);
    }

    /// <summary>Takes what the dialog and the other thread finished.</summary>
    public void Update()
    {
        if (_dialog is { IsCompleted: true } dialog)
        {
            _dialog = null;
            TakeDialog(dialog);
        }

        if (_work is { IsCompleted: true } work)
        {
            _work = null;
            _import?.Dispose();
            _import = null;
            TakeWork(work);
        }
    }

    /// <summary>Stops an import and waits for its end, so that no half of it stays.</summary>
    public void Dispose()
    {
        _closed.Cancel();
        if (_work is { } work)
        {
            _ = Task.WaitAny(work);
            Note(work.Exception?.InnerException);
        }

        _import?.Dispose();
        _closed.Dispose();
    }

    private void TakeDialog(Task<string?> dialog)
    {
        if (dialog.Exception?.InnerException is { } error)
        {
            Note(error);
            Message = ImportScreenText.NoDialog;
            return;
        }

        if (dialog.Result is not { Length: > 0 } path)
        {
            return;
        }

        Message = null;
        if (_choosesFolder)
        {
            _work = Task.Run(() => (DesktopStart)files.UseFolder(path));
            return;
        }

        Volatile.Write(ref _done, value: 0);
        _import = CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);
        CancellationToken cancellation = _import.Token;
        _work = Task.Run(() => (DesktopStart)files.Import(path, progress: new Done(this), cancellation: cancellation), cancellationToken: cancellation);
    }

    private void TakeWork(Task<DesktopStart> work)
    {
        if (work.Exception?.InnerException is { } error)
        {
            Note(error);
            Message = ImportScreenText.Failure(error);
        }
        else if (work is { IsCanceled: false, Result: var next })
        {
            Chosen = next as DesktopStart.Play;
            Message = (next as DesktopStart.Ask)?.Message;
        }
    }

    private static void Note(Exception? error)
    {
        if (error is not null)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: nameof(DesktopImportModel));
        }
    }

    private sealed class Done(DesktopImportModel model) : IProgress<GameImportProgress>
    {
        public void Report(GameImportProgress value)
            => Volatile.Write(ref model._done, value: value.TotalBytes == 0 ? 0 : (double)value.WrittenBytes / value.TotalBytes);
    }
}
