using Aow.Game.UI.Commands;
using Aow.Rtl;
using UniformTypeIdentifiers;

namespace Aow.Ios;

/// <summary>The dialogs of the Files app for the saves (docs/specs/platform.md section 3.1).</summary>
internal sealed class DocumentDialogs(UIViewController controller) : ISaveFileDialogs
{
    // The picker holds its delegate weakly.
    private PickerAnswer? _open;

    public void ChooseFile(IReadOnlyList<string> extensions, Action<SaveFileAnswer> answer)
    {
        UTType[] types = [.. extensions.Select(extension => UTType.CreateFromExtension(extension.TrimStart('.'))).OfType<UTType>()];
        Show(new UIDocumentPickerViewController(types, asCopy: false), picked: url => Read(url, answer), cancelled: answer);
    }

    public void PutFile(string path, Action<SaveFileAnswer> answer)
        => Show(
            new UIDocumentPickerViewController([NSUrl.CreateFileUrl(path)], asCopy: true),
            picked: url => answer(new SaveFileAnswer.Chosen(url.Path ?? path)),
            cancelled: answer);

    // UIKit only logs it when it cannot show the picker, for example over another one. The game gets an answer in each case.
    private void Show(UIDocumentPickerViewController picker, Action<NSUrl> picked, Action<SaveFileAnswer> cancelled)
    {
        _open = new PickerAnswer(picked, cancelled: () => cancelled(new SaveFileAnswer.Cancelled()));
        picker.Delegate = _open;
        controller.PresentViewController(picker, animated: true, completionHandler: null);
        if (picker.PresentingViewController is null)
        {
            _open = null;
            HostLog.Warning(RtlHost.Logger, text: "iPadOS: the picker did not open.");
            cancelled(new SaveFileAnswer.Failed(""));
            return;
        }

        _ = picker.PresentationController?.Delegate = new SwipeAnswer(_open);
    }

    // The application is allowed to read a file of another folder only inside its security scope, and the file of a cloud
    // service is on the iPad only after the coordinator waited for it. So another thread reads it, and the game gets a copy
    // that stays readable. A file of the game's own folder needs no copy.
    private static void Read(NSUrl url, Action<SaveFileAnswer> answer)
        => _ = Task.Run(() => answer(ReadScoped(url)));

    internal static SaveFileAnswer ReadScoped(NSUrl url)
    {
        string path = url.Path ?? "";
        bool isScoped = url.StartAccessingSecurityScopedResource();
        try
        {
            if (!RtlHost.Files.IsExternalPath(path))
            {
                return new SaveFileAnswer.Chosen(path);
            }

            string? copy = null;
            Exception? failure = null;
            using NSFileCoordinator coordinator = new();
            coordinator.CoordinateRead(url, options: 0, error: out NSError? error, worker: readable =>
            {
                try
                {
                    string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Opened")).FullName;
                    string target = Path.Combine(folder, Path.GetFileName(path));
                    File.Copy(readable.Path!, destFileName: target, overwrite: true);
                    copy = target;
                }
                catch (Exception thrown)
                {
                    failure = thrown;
                }
            });
            if (copy is not null)
            {
                return new SaveFileAnswer.Chosen(copy);
            }

            HostLog.Warning(RtlHost.Logger, text: $"iPadOS: the picked file did not read: {failure?.Message ?? error?.LocalizedDescription}");
            return new SaveFileAnswer.Failed(path);
        }
        catch (Exception error)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: "DocumentDialogs.ReadScoped");
            return new SaveFileAnswer.Failed(path);
        }
        finally
        {
            if (isScoped)
            {
                url.StopAccessingSecurityScopedResource();
            }
        }
    }

    private sealed class PickerAnswer(Action<NSUrl> picked, Action cancelled) : UIDocumentPickerDelegate
    {
        private bool _isGiven;

        public override void DidPickDocument(UIDocumentPickerViewController controller, NSUrl[] urls)
        {
            if (urls.Length == 0)
            {
                Cancel();
            }
            else if (!_isGiven)
            {
                _isGiven = true;
                picked(urls[0]);
            }
        }

        public override void WasCancelled(UIDocumentPickerViewController controller) => Cancel();

        /// <summary>A picker that the player swipes away can tell it twice, and the game gets one answer.</summary>
        public void Cancel()
        {
            if (!_isGiven)
            {
                _isGiven = true;
                cancelled();
            }
        }
    }

    private sealed class SwipeAnswer(PickerAnswer answer) : UIAdaptivePresentationControllerDelegate
    {
        public override void DidDismiss(UIPresentationController presentationController) => answer.Cancel();
    }
}
