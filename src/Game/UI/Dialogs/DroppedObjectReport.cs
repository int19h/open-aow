using System.Collections.Immutable;
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Text;
using Aow.Rtl;
using Aow.Rtl.Localize;
using Microsoft.Extensions.Logging;

namespace Aow.Game.UI.Dialogs;

/// <summary>
/// The objects one player-facing load could not read (issue 384, a port addition). The load
/// passes <see cref="Dropped"/> to the engine's load routines, which add each object the tree
/// loader goes on without and continue as the original does. <see cref="Report"/> then writes the
/// list to openaow.log and shows it once in the message dialog. A load that dropped nothing shows
/// and logs nothing. <see cref="Load"/> runs a load and its report as one step.
/// </summary>
/// <remarks>
/// The texts are the port's own (deviations.md section 361). The log keeps the English lines.
/// </remarks>
public sealed class DroppedObjectReport(string fileName)
{
    // The dialog names this many objects and counts the rest.
    private const int ListedCount = 8;

    // A longer line of one object is cut to this many characters in the dialog. The log keeps all of it.
    private const int LineLength = 120;

    private bool _isLogged;

    public string FileName { get; } = fileName;

    /// <summary>The list the load routines fill.</summary>
    public List<DroppedObject> Dropped { get; } = [];

    /// <summary>Whether the player has been shown the list.</summary>
    public bool IsReported { get; private set; }

    /// <summary>
    /// Runs one player-facing load with a new report and reports once after it. Every engine
    /// load inside <paramref name="load"/> fills the same list, so a campaign and its map give
    /// one message.
    /// </summary>
    public static DroppedObjectReport Load(UIContext ui, string fileName, Action<List<DroppedObject>> load)
    {
        DroppedObjectReport report = new(fileName);
        load(report.Dropped);
        _ = report.Report(ui);
        return report;
    }

    /// <summary>
    /// Logs every dropped object once and shows the list in the message dialog once. A load that
    /// dropped nothing does nothing. A context without the message dialog logs that the player
    /// was not shown the list, and a later call can still show it. Returns whether this call
    /// showed the list.
    /// </summary>
    public bool Report(UIContext ui)
    {
        if (IsReported || Dropped.Count == 0)
        {
            return false;
        }

        ILogger logger = RtlHost.LoggerFor("OpenAoW.Load");
        if (!_isLogged)
        {
            _isLogged = true;
            HostLog.DroppedObjects(logger, fileName: FileName, count: Dropped.Count);
            foreach (DroppedObject dropped in Dropped)
            {
                HostLog.DroppedObject(logger, error: dropped.Error, fileName: FileName, className: dropped.ClassName, path: dropped.Path, text: dropped.Message);
            }
        }

        if (ui.MessageDialog is not MessageDialog dialog)
        {
            HostLog.Warning(logger, text: $"Load of {FileName}: the message dialog is not loaded, so the player was not shown the {Dropped.Count} objects that could not be read");
            return false;
        }

        Show(dialog, lines: Lines());
        IsReported = true;
        return true;
    }

    /// <summary>The lines of the message: the count, up to eight objects, the rest counted, and where the full list is.</summary>
    internal ImmutableArray<string> Lines()
    {
        ImmutableArray<string>.Builder lines = ImmutableArray.CreateBuilder<string>();
        lines.Add(Dropped.Count == 1
            ? PortMessage.Translate(PortText.DroppedObject)
            : PortMessage.Format(PortText.DroppedObjects, arguments: [Dropped.Count]));
        foreach (DroppedObject dropped in Dropped.Take(ListedCount))
        {
            // A conversion already logged its path and its code. The line names the object path, so the
            // sentence leaves that path out and keeps the refused value.
            string detail = dropped.Error is ConversionException conversion
                ? (conversion.Diagnostic with { Path = null }).PlayerSentence()
                : dropped.Message;
            lines.Add(Cp1252.Normalize(Short(PortMessage.Format(PortText.DroppedObjectLine, arguments: [dropped.ClassName, dropped.Path, FirstLine(detail)]))));
        }

        if (Dropped.Count > ListedCount)
        {
            lines.Add(PortMessage.Format(PortText.MoreDroppedObjects, arguments: [Dropped.Count - ListedCount]));
        }

        lines.Add(PortMessage.Translate(PortText.FullDroppedList));
        return lines.ToImmutable();
    }

    // The OK message the way ShowDemoMessage shows one: no event, so OK only hides the dialog.
    private static void Show(MessageDialog dialog, ImmutableArray<string> lines)
    {
        MessageDialog.ResetMessageDialog(dialog);
        foreach (string line in lines)
        {
            _ = dialog.MessageMemo.Items.Add(line);
        }

        dialog.OKPanel.Visible = true;
        dialog.Window.Visible = true;
    }

    private static string FirstLine(string message)
    {
        int end = message.IndexOfAny(['\r', '\n']);
        return end < 0 ? message : message[..end];
    }

    private static string Short(string line) => line.Length <= LineLength ? line : $"{line[..LineLength]}...";
}
