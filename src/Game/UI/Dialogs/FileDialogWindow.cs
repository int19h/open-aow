// Translated from AoWFileDialog.pas.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Tree;

using Aow.Game.Audio;

using Aow.Game.Draw;
using Aow.Game.Draw.Images;

using Aow.Game.Events;
using Aow.Game.Host;

using Aow.Game.Magic.Abilities;

using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;

using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiDateTime;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.UI.Dialogs;

// directory, last filename, save event, done callback, dialog mode
public sealed partial class FileDialogWindow(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Button OpenButton { get; private set; } = null!;
    public Button DeleteButton { get; private set; } = null!;
    public Label TitleLabel { get; private set; } = null!;
    public ListBox<FileTime> FileList { get; set; } = null!;
    public Edit FileNameEdit { get; set; } = null!;
    public ComboBox DriveComboBox { get; private set; } = null!;
    public Label SavedPlayersLabel { get; set; } = null!;
    public Label SavedSizeLabel { get; set; } = null!;
    public Label SavedTownsLabel { get; set; } = null!;
    public Label SavedTurnsLabel { get; set; } = null!;
    public Label ScenarioPlayersLabel { get; set; } = null!;
    public Label ScenarioSizeLabel { get; set; } = null!;
    public Label ScenarioTownsLabel { get; set; } = null!;
    public Panel NewPanel { get; private set; } = null!;
    public ListBox<FileTime> SaveList { get; set; } = null!;
    public Edit SaveFileNameEdit { get; set; } = null!;
    public Panel SavePanel { get; private set; } = null!;
    public ListBox<FileTime> DateList { get; set; } = null!;
    public Edit PathEdit { get; set; } = null!;
    public Panel SaveListFrame { get; private set; } = null!;
    public VerticalScrollBar SaveScrollBar { get; private set; } = null!;

    public string Directory { get; set; } = "";
    public string LastFileName { get; set; } = "";

    // ReadName joins original and own extensions before the file service resolves the stored
    // spelling. A refused name compares as a different file and the load goes on.
    private static bool SameFile(string first, string second)
    {
        try
        {
            return PhysicalFileSystem.SamePath(RtlHost.Files, first: FileBoundary.ReadName(first), second: FileBoundary.ReadName(second));
        }
        catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException or NotSupportedException or PathTooLongException or IOException)
        {
            _ = error;
            return false;
        }
    }

    private SaveGameEventLog? _saveEvent;
    private ExecuteDoneEvent? _done;
    private StrategicMap? _attemptMap;
    private WorldMapCampaign? _attemptCampaign;
    private GameMap? _attemptStartedMap;
    private List<DroppedObject>? _attemptDrops;
    private bool _attemptIsCampaign;
    private long _attemptLength;
    private string? _attemptName;
    private long _attemptStampTicks;
    private bool _attemptStamped;
    private int _campaignOverlay;
    private bool _campaignOverlayRaised;
    private List<Label>? _saveErrorRows;
    private List<Label>? _scenarioErrorRows;

    // is the data pointer of FDone
    public FileDialogMode Mode { get; set; }

    // The preview letters S, M, L and the extra-large letter. AoWFileDialog.pas:406.
    // 127 and 128 both show the extra-large letter.
    private const int SmallMapWidth = 48;
    private const int MediumMapWidth = 64;
    private const int LargeMapWidth = 96;
    private const int ExtraLargeMapWidth = 128;
    private const int OtherExtraLargeMapWidth = 127;

    // AoWFileDialog.pas:175
    // Load, save, or select a map.
    public void FinishDialog()
    {
        ExecuteDoneEvent? done = _done;
        SaveGameEventLog? eventLog = _saveEvent;
        _done = null;
        _saveEvent = null;
        // The Show method sets the callback and the log together.
        done?.Invoke(eventLog!);
    }

    // AoWFileDialog.pas:132
    public void ExitForLoad(ExitGameMode mode, bool isSuccess)
    {
        if (isSuccess)
        {
            GameHost.DeferredSetupAction = DeferredSetupAction.OpenSelectedGame;
        }
        else
        {
            ReleaseAttempt();
        }
    }

    // AoWFileDialog.pas:137
    // The attempt that can fail runs first and installs nothing. A refusal shows the error and
    // leaves the map and the campaign. A failed load clears ExitPending, so the player reads the
    // error. The deferred load reads the file again beside the installed game. A failure leaves
    // that game. A success closes it and starts the map that was read.
    public void LoadSelectedGame(string name)
    {
        if (DocumentKind.CampaignSave.HasExtension(ExtractFileExt(name)))
        {
            if (UI.Engine.Demo)
            {
                return;
            }

            if (!AttemptMatches(name, isCampaign: true) && !TryPrepareCampaign(name))
            {
                UI.Engine.StrategicMapOrNull?.RecallExit();
                return;
            }

            InstallPreparedCampaign(name);
            return;
        }

        if (!AttemptMatches(name, isCampaign: false) && !TryPrepareMap(name))
        {
            UI.Engine.StrategicMapOrNull?.RecallExit();
            return;
        }

        if (DocumentKind.Map.HasExtension(ExtractFileExt(name)))
        {
            InstallPreparedPage(name);
            return;
        }

        InstallPreparedMap(name);
    }

    private void PresentFileError(string text)
    {
        // A message dialog without its layout shows nothing, so the host message replaces it.
        if (UI.Find<MessageDialog>() is { } dialog && dialog.MessageMemo is not null && dialog.Window is not null && dialog.OKPanel is not null)
        {
            MessageDialog.ResetMessageDialog(dialog);
            foreach (string line in text.Split('\n', options: StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                foreach (string row in SplitLongWords(dialog.MessageMemo, line))
                {
                    _ = dialog.MessageMemo.Items.Add(row);
                }
            }

            dialog.OKPanel.Visible = true;
            dialog.Window.Visible = true;
        }
        else
        {
            LegacyApplication.ShowMessage(text);
        }
    }

    // The memo wraps at spaces only. A word that is wider than a row, such as the path of a deep folder, goes on in the
    // next row, after a separator where one fits.
    private static IEnumerable<string> SplitLongWords(Memo memo, string line)
    {
        if (memo.FontOrNull is not { } font)
        {
            return [line];
        }

        List<string> rows = [];
        string row = "";
        foreach (string word in line.Split(' '))
        {
            // The space stays at the end of the row, as where the memo wraps.
            row += row.Length == 0 ? "" : " ";
            string rest = word;
            while (rest.Length > 1 && font.GetTextWidth(rest) > memo.RowWidth)
            {
                int count = 1;
                while (font.GetTextWidth(rest[..(count + 1)]) <= memo.RowWidth)
                {
                    count++;
                }

                int separator = rest.AsSpan(start: 0, length: count).LastIndexOfAny('\\', '/');
                count = separator > 0 ? separator + 1 : count;
                rows.Add(row + rest[..count]);
                row = "";
                rest = rest[count..];
            }

            row += rest;
        }

        rows.Add(row);
        return rows;
    }

    // A pick that stored a failure is shown with the file. A drop is a notice. The refusal
    // text is only for a false result that stored a non-continued failure. A true pick keeps
    // a later CRC failure off this dialog. A false result that stored nothing is a joining
    // client, a demo restriction or an e-mail map.
    internal void PresentIfNewFailure(string name, FileLogRecord? recorded, bool picked)
    {
        if (recorded is null || recorded.Succeeded)
        {
            return;
        }

        if (recorded.Report.Validation == "continued")
        {
            PresentFileError(DropNotice(name, failure: recorded));
            return;
        }

        if (!picked)
        {
            PresentFileError(ShownRecordText(name, record: recorded));
        }
    }

    // A load outside this dialog shows the same file and reason. No record shows nothing.
    internal void PresentLoadFailure(string name, FileLogRecord? recorded)
    {
        if (recorded is null || recorded.Succeeded)
        {
            return;
        }

        PresentFileError(ShownRecordText(name, record: recorded));
    }

    // The same text for a caller that has no dialog in hand. The host message is the fallback
    // PresentFileError uses when the message dialog is absent.
    internal static void PresentRecordedFailure(string name, FileLogRecord? recorded)
    {
        if (recorded is null || recorded.Succeeded)
        {
            return;
        }

        LegacyApplication.ShowMessage(ShownRecordText(name, record: recorded));
    }

    internal string[] InlineRows(bool isScenario)
    {
        List<Label>? rows = isScenario ? _scenarioErrorRows : _saveErrorRows;
        return rows is null ? [] : [.. rows.Where(row => row.Visible && row.Text.Length > 0).Select(row => row.Text)];
    }

    internal string InlineText(bool isScenario) => string.Join(separator: " ", values: InlineRows(isScenario));

    // A save replaces a file of its name, and the player sees that file in the list. A file that the list cannot show is
    // never replaced: the text says why nothing was saved. Null is a name that the save can take.
    internal static string? UnseenFileText(string fileName)
    {
        IFileSystem files = RtlHost.Files;
        string folder = DirectoryOf(fileName);
        return files.PresenceOf(folder) == NamePresence.Unreadable
            ? $"{PortMessage.Translate(PortText.SaveFolderUnreadable)}\n{PlayerFiles.HostName(folder)}"
            : files.PresenceOf(fileName) == NamePresence.Unreadable
                ? $"{PortMessage.Translate(PortText.SaveNameUnreadable)}\n{BareFileName(fileName)}"
                : null;
    }

    private static string FileErrorText(string fileName, FileLogRecord? recorded)
        => recorded is not null
            ? ShownRecordText(fileName, record: recorded)
            : PlayerFileText(PortMessage.Translate(PortText.FileNotOpened), fileName: fileName);

    private static string DropNotice(string name, FileLogRecord failure)
        => PortMessage.FormatPlural(PortText.DroppedObjects, count: 1, arguments: [1]) + "\n" + ShownRecordText(name, record: failure);

    // The player reads the sentence, then the save name. The log keeps the path and the code.
    private static string ShownRecordText(string fileName, FileLogRecord record)
    {
        HostLog.Error(RtlHost.Logger, text: record.ToString());
        FormatDiagnostic? diagnostic = record.Report.Error;
        string named = record.Path;
        if (fileName.Length > 0)
        {
            named = fileName;
        }

        if (diagnostic?.File is { Length: > 0 } failed)
        {
            named = failed;
        }

        return PlayerFileText(Text.FileErrorText.Sentence(diagnostic, unknown: PortText.FileNotOpened), fileName: named);
    }

    private static string PlayerFileText(string sentence, string fileName)
    {
        string name = BareFileName(fileName);
        return name.Length == 0 ? sentence : sentence + "\n" + name;
    }

    // The folder keeps its separator. A host path uses \ or /, and the Delphi helpers keep the backslash of the original.
    private static string DirectoryOf(string fileName)
    {
        int slash = fileName.LastIndexOfAny(['\\', '/']);
        return slash < 0 ? "" : fileName[..(slash + 1)];
    }

    internal static string BareFileName(string path)
    {
        int slash = path.LastIndexOfAny(['\\', '/']);
        return slash < 0 ? path : path[(slash + 1)..];
    }

    // The stat cells sit in a 310 by 60 strip. A refusal hides those cells and draws the error
    // as full-width rows in the same strip. The sentence comes first, then the save name. A word
    // wider than the strip is fitted with an ellipsis. The last row ends with an ellipsis when
    // more words remain. A good preview puts the cells back. The modal on Open keeps the full text.
    private void ShowPreviewError(string fileName, FileLogRecord? recorded)
    {
        string message = Text.FileErrorText.Sentence(recorded?.Report.Error, unknown: PortText.FileNotOpened);
        if (recorded is not null && recorded.Report.Error is FormatDiagnostic diagnostic)
        {
            HostLog.Error(RtlHost.Logger, text: diagnostic.ToString());
            if (diagnostic.File is { Length: > 0 } failed)
            {
                fileName = failed;
            }
        }

        ShowInline(message, fileName: ExtractFileName(fileName), isScenario: Mode == FileDialogMode.SelectMap);
    }

    private void ShowDroppedPreview(string fileName, DroppedObject dropped)
    {
        string message = Text.FileErrorText.Reason(dropped);
        if (message.Length == 0)
        {
            message = PortMessage.FormatPlural(PortText.DroppedObjects, count: 1, arguments: [1]);
        }

        if (dropped.ClassName.Length > 0 && Pos(dropped.ClassName, haystack: message) == 0)
        {
            message = message.Length == 0 ? dropped.ClassName : $"{dropped.ClassName}: {message}";
        }

        HostLog.Error(RtlHost.Logger, text: dropped.Error is ConversionException conversion
            ? conversion.Diagnostic.ToString()
            : $"{dropped.ClassName} at {dropped.Path} in {fileName}: {dropped.Message}");

        ShowInline(message, fileName: ExtractFileName(fileName), isScenario: Mode == FileDialogMode.SelectMap);
    }

    private const int InlineStripWidth = 310;

    private const int InlineStripHeight = 60;

    // The filename edit shares the top of the strip. Rows start under it, in the band the stat
    // cells used, so the name the player is opening stays visible.
    private const int InlineEditBand = 16;

    private void ShowInline(string message, string fileName, bool isScenario)
    {
        ShowStatCells(isScenario, isVisible: false);
        // A dialog without its layout has no stat label, no strip and no font.
        Label? source = isScenario ? ScenarioPlayersLabel : SavedPlayersLabel;
        BaseWindow? strip = StripOf(source);
        int width = strip is { WinWidth: > 0 } ? strip.WinWidth : InlineStripWidth;
        int top = EditBand(isScenario, strip: strip);
        int height = strip is not null && strip.WinHeight > top ? strip.WinHeight - top : InlineStripHeight - top;
        int limit = Math.Max(1, width - 4);
        ImageLibraryFont? font = source?.FontOrNull;
        string[] lines = WrapInline(message, fileName: fileName, font: font, width: limit, height: height);
        List<Label> rows = EnsureRows(isScenario, count: lines.Length, source: source, strip: strip, width: width);
        int rowHeight = RowHeight(font);
        for (int i = 0; i < rows.Count; i++)
        {
            Label row = rows[i];
            bool used = i < lines.Length && lines[i].Length > 0;
            row.Text = used ? lines[i] : "";
            row.Visible = used;
            row.Font = font;
            if (source is not null)
            {
                row.TextColor = source.TextColor;
            }

            row.WinLeft = 2;
            row.WinTop = top + (i * rowHeight);
            row.WinWidth = limit;
        }
    }

    private void RestoreStatStrips()
    {
        ShowStatCells(isScenario: false, isVisible: true);
        ShowStatCells(isScenario: true, isVisible: true);
        HideRows(_saveErrorRows);
        HideRows(_scenarioErrorRows);
    }

    private static void HideRows(List<Label>? rows)
    {
        if (rows is null)
        {
            return;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].Visible = false;
            rows[i].Text = "";
        }
    }

    private void ShowStatCells(bool isScenario, bool isVisible)
    {
        if (isScenario)
        {
            SetStatVisible(ScenarioPlayersLabel, isVisible: isVisible);
            SetStatVisible(ScenarioSizeLabel, isVisible: isVisible);
            SetStatVisible(ScenarioTownsLabel, isVisible: isVisible);
            return;
        }

        SetStatVisible(SavedPlayersLabel, isVisible: isVisible);
        SetStatVisible(SavedSizeLabel, isVisible: isVisible);
        SetStatVisible(SavedTownsLabel, isVisible: isVisible);
        SetStatVisible(SavedTurnsLabel, isVisible: isVisible);
    }

    private static void SetStatVisible(Label? label, bool isVisible)
    {
        if (label is null)
        {
            return;
        }

        // Setting Visible again runs the panel setup. A good preview leaves an already
        // visible cell alone, so its frame stays where the layout put it.
        if (label.Visible != isVisible)
        {
            label.Visible = isVisible;
        }

        if (label.WindowOrNull is { } cell && cell.Visible != isVisible)
        {
            cell.Visible = isVisible;
        }
    }

    private static BaseWindow? StripOf(Label? stat)
        => stat?.WindowOrNull is Panel { WindowOrNull: { WinWidth: > 0 } strip } ? strip : null;

    private int EditBand(bool isScenario, BaseWindow? strip)
    {
        Edit? edit = isScenario ? FileNameEdit : SaveFileNameEdit;
        if (strip is null || edit?.Window != strip)
        {
            return 0;
        }

        int band = edit.WinHeight > 0 ? edit.WinTop + edit.WinHeight : InlineEditBand;
        return band is > 0 and < InlineStripHeight ? band : InlineEditBand;
    }

    private List<Label> EnsureRows(bool isScenario, int count, Label? source, BaseWindow? strip, int width)
    {
        List<Label>? rows = isScenario ? _scenarioErrorRows : _saveErrorRows;
        rows ??= [];
        if (isScenario)
        {
            _scenarioErrorRows = rows;
        }
        else
        {
            _saveErrorRows = rows;
        }

        while (rows.Count < count)
        {
            Label row = new(this)
            {
                Visible = false,
                WinWidth = width,
            };
            if (source?.FontOrNull is not null)
            {
                row.Font = source.Font;
            }

            if (strip is not null)
            {
                row.Window = strip;
            }

            rows.Add(row);
        }

        for (int i = 0; i < rows.Count; i++)
        {
            if (strip is not null && rows[i].Window != strip)
            {
                rows[i].Window = strip;
            }
        }

        return rows;
    }

    private static string[] WrapInline(string message, string fileName, ImageLibraryFont? font, int width, int height)
    {
        int rowHeight = RowHeight(font);
        int maxRows = Math.Max(1, height / rowHeight);
        List<string> lines = [];
        AppendWrapped(lines, text: message, font: font, width: width, maxRows: maxRows);
        if (fileName.Length > 0 && lines.Count < maxRows)
        {
            lines.Add(FitWidth(font, width: width, text: fileName, hasEllipsis: true));
        }

        return [.. lines];
    }

    private static void AppendWrapped(List<string> lines, string text, ImageLibraryFont? font, int width, int maxRows)
    {
        if (text.Length == 0 || lines.Count >= maxRows)
        {
            return;
        }

        string flat = text.Replace("\r", " ").Replace("\n", " ");
        string[] words = flat.Split(separator: ' ', options: StringSplitOptions.RemoveEmptyEntries);
        int index = 0;
        while (lines.Count < maxRows && index < words.Length)
        {
            bool isLast = lines.Count == maxRows - 1;
            (string taken, index) = TakeWords(font, width: width, words: words, index: index, hasEllipsis: isLast);
            if (taken.Length == 0)
            {
                break;
            }

            lines.Add(taken);
        }
    }

    /// <summary>The row height used when the font has none.</summary>
    private const int FallbackRowHeight = 12;

    private static int RowHeight(ImageLibraryFont? font)
    {
        if (font is null)
        {
            return FallbackRowHeight;
        }

        int height = font.Height > 0 ? font.Height : font.GetTextHeight("Ay");
        return height > 0 ? height : FallbackRowHeight;
    }

    // The text of one line, and the index of the first word that it leaves out.
    private static (string Line, int NextIndex) TakeWords(ImageLibraryFont? font, int width, string[] words, int index, bool hasEllipsis)
    {
        if (index >= words.Length)
        {
            return ("", index);
        }

        if (font is null || width <= 0)
        {
            return (string.Join(separator: " ", values: words[index..]), words.Length);
        }

        string built = "";
        while (index < words.Length)
        {
            string next = built.Length == 0 ? words[index] : $"{built} {words[index]}";
            if (font.GetTextWidth(next) <= width)
            {
                built = next;
                index++;
                continue;
            }

            if (built.Length == 0)
            {
                built = FitWidth(font, width: width, text: words[index], hasEllipsis: true);
                index++;
            }

            break;
        }

        if (hasEllipsis && index < words.Length)
        {
            built = FitWidth(font, width: width, text: built.Length == 0 ? "..." : $"{built} ...", hasEllipsis: true);
        }

        return (built, index);
    }

    private static string FitWidth(ImageLibraryFont? font, int width, string text, bool hasEllipsis)
    {
        if (font is null || width <= 0 || text.Length == 0 || font.GetTextWidth(text) <= width || !hasEllipsis)
        {
            return text;
        }

        const string mark = "...";
        if (font.GetTextWidth(mark) > width)
        {
            return "";
        }

        int low = 0;
        int high = text.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (font.GetTextWidth(text[..mid] + mark) <= width)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return text[..low] + mark;
    }

    // AoWFileDialog.pas:188
    public void CloseClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (_saveEvent is not null)
        {
            if (!_saveEvent.Mode.Contains(SaveGameEventLogModes.DisableCancel))
            {
                Window.Visible = false;
            }
        }
        else
        {
            Window.Visible = false;
        }
    }

    internal static string SaveBaseName(string name, DocumentKind? kind, bool isFromFile = false)
    {
        // deviations.md section 116.
        return GateSwitches.EmulateOriginalBugs && Pos(".", haystack: name) != 0
            ? Copy(name, index: 1, count: Pos(".", haystack: name) - 1)
            : isFromFile || kind?.HasExtension(ExtractFileExt(name)) == true ? RemoveFinalExtension(name) : name;
    }

    private static bool IsEmailExchangeFolder(string fileName)
    {
        try
        {
            return FileBoundary.IsEmailExchange(fileName);
        }
        catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException or NotSupportedException or PathTooLongException or IOException)
        {
            return false;
        }
    }

    private static bool IsSafeSaveName(string name)
    {
        string[] parts = name.Split(['\\', '/'], options: StringSplitOptions.None);
        return name.Any(char.IsLetterOrDigit)
            && parts.All(part => part.Length > 0 && Trim(part) != "..")
            && !parts[0].Contains(':');
    }

    internal static string RemoveFinalExtension(string name)
    {
        string extension = ExtractFileExt(name);
        return extension.Length == 0 ? name : name[..^extension.Length];
    }

    // The file filter of FindFiles (AoWFileDialog.pas:233). Each family lists its original and its
    // own extension (own-formats.md 2.9), so the shown name tells the two apart.
    public static bool ListsFile(FileDialogMode mode, bool isCampaign, string extension)
    {
        bool isCampaignSave = DocumentKind.CampaignSave.HasExtension(extension);
        bool isSave = DocumentKind.Save.HasExtension(extension);
        bool isListed = false;
        isListed = isListed || (mode == FileDialogMode.Save && isCampaign && isCampaignSave);
        isListed = isListed || (mode == FileDialogMode.Save && !isCampaign && isSave);
        isListed = isListed || (mode == FileDialogMode.Load && (isSave || isCampaignSave));
        // { Original accepts .asg in every mode, including map selection. }
        isListed = isListed || (mode == FileDialogMode.SelectMap && DocumentKind.Map.HasExtension(extension)) || isSave;
        return isListed;
    }

    // AoWFileDialog.pas:233
    public void FindFiles()
    {
        Directories.Clear();
        Files.Clear();
        ScenarioPlayersLabel.Text = "";
        ScenarioSizeLabel.Text = "";
        ScenarioTownsLabel.Text = "";
        SavedPlayersLabel.Text = "";
        SavedSizeLabel.Text = "";
        SavedTownsLabel.Text = "";
        SavedTurnsLabel.Text = "";
        RestoreStatStrips();
        string directory = RtlHost.Files.CurrentDirectory;
        if (Copy(directory, index: directory.Length, count: 1) == "\\")
        {
            directory = Copy(directory, index: 1, count: directory.Length - 1);
        }

        foreach (RtlFileEntry entry in RtlHost.Files.FindEntries($"{directory}\\**", attributes: DelphiFiles.FileAttributeDirectory))
        {
            if (entry.Name is not "." and not "..")
            {
                if ((entry.Attribute & DelphiFiles.FileAttributeDirectory) == DelphiFiles.FileAttributeDirectory)
                {
                    _ = Directories.Add(entry.Name);
                }
                else
                {
                    string extension = LowerCase(ExtractFileExt(entry.Name));
                    bool isListed = ListsFile(Mode, isCampaign: UI.Engine.Campaign is not null, extension);
                    if (isListed)
                    {
                        FileTime stamp = new()
                        {
                            Time = FileDateToDateTime(entry.FileDate)
                        };
                        _ = Files.AddObject(entry.Name, item: stamp);
                    }
                }
            }
        }

        FileList.Selected = -1;
        SaveList.Selected = -1;
        DateList.Selected = -1;
        FileList.ListOffset = 0;
        SaveList.ListOffset = 0;
        DateList.ListOffset = 0;
        Directories.Sort();
        Files.Sort();
        PathEdit.Text = ShownDrive is { } shown ? $"{shown.Root}{directory[RtlHost.Files.VirtualDrive.Length..]}\\" : $"{directory}\\";
        ShowListedFiles();
        RestoreSortOrder();
        ShowDeleteButton();
    }

    // AoWFileDialog.pas:296
    public void FileDialogWindowCreate()
    {
        Drives = [];
        Directories = [];
        Files = [];
        Directory = $"{UI.Engine.StartupDirectory}Save\\";
        LastFileName = "";
    }

    // AoWFileDialog.pas:305
    public void FileDialogWindowDestroy() => ReleaseAttempt();

    // AoWFileDialog.pas:316
    public void OpenbutClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (RowIsDirectory(FileList.Selected))
        {
            string directory = RtlHost.Files.CurrentDirectory;
            if (Copy(directory, index: directory.Length, count: 1) == "\\")
            {
                directory = Copy(directory, index: 1, count: directory.Length - 1);
            }

            string folderName = RowName(FileList.Selected);
            if (RtlHost.Files.SetCurrentDirectory($"{directory}\\{folderName}"))
            {
                FindFiles();
            }

            FileList.Selected = -1;
        }
        else
        {
            string path = RtlHost.Files.CurrentDirectory;
            if (path.Length > 0 && path[^1] != '\\')
            {
                path += "\\";
            }

            switch (Mode)
            {
                case FileDialogMode.Load:
                    if (IsEmpty(SaveFileNameEdit.Text))
                    {
                        break;
                    }

                    string chosenFileName = path + SaveFileNameEdit.Text;
                    bool isCampaignName = DocumentKind.CampaignSave.HasExtension(ExtractFileExt(SaveFileNameEdit.Text));
                    if (!RtlHost.Files.FileExists(SaveFileNameEdit.Text))
                    {
                        FileOutcome<GameFileTree> opened = FileBoundary.Open(chosenFileName, profile: isCampaignName ? GameProfile.Campaign : GameProfile.WorldMap);
                        PresentFileError(FileErrorText(chosenFileName, recorded: opened.Refusal));
                        break;
                    }

                    OpenGame(chosenFileName, isReloadSilent: true);
                    break;
                case FileDialogMode.Save:
                    if (!IsEmpty(SaveFileNameEdit.Text))
                    {
                        string typed = SaveFileNameEdit.Text;
                        // A waiting save event takes the chosen name, and its callback writes the file.
                        // The campaign save in this dialog runs only when no event is waiting (issue 714).
                        // An e-mail turn keeps the scenario extension. EmailIn and EmailOut keep that name.
                        // A name the host cannot expand is not an e-mail folder. The safety check refuses it.
                        bool isEmailExchange = IsEmailExchangeFolder(path + typed);
                        DocumentKind kind = !isEmailExchange && UI.Engine.Campaign is not null ? DocumentKind.CampaignSave : DocumentKind.Save;
                        string edited = SaveBaseName(typed, kind: kind);
                        if (IsEmpty(edited) || !IsSafeSaveName(edited))
                        {
                            PresentFileError(PortMessage.Translate(PortText.SaveNameRefused));
                            break;
                        }

                        try
                        {
                            string written = FileBoundary.WriteName(edited + kind.OriginalExtension, directory: path);
                            if (UnseenFileText(path + written) is { } unseen)
                            {
                                PresentFileError(unseen);
                                break;
                            }

                            if (_saveEvent is not null)
                            {
                                _saveEvent.FileName = written;
                                SaveFileNameEdit.Text = written;
                            }
                            else if (UI.Engine.Campaign is not null)
                            {
                                // The save takes the extension the host writes, beside an original of the same name
                                // (own-formats.md 4.2).
                                SaveFileNameEdit.Text = written;
                                SaveCampaign(SaveFileNameEdit.Text);
                            }
                            else
                            {
                                SaveFileNameEdit.Text = written;
                                SaveGame(SaveFileNameEdit.Text);
                            }

                            Window.Visible = false;
                            LastFileName = SaveFileNameEdit.Text;
                            Directory = path;
                        }
                        catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException or NotSupportedException or PathTooLongException)
                        {
                            GameProfile profile = UI.Engine.Campaign is not null ? GameProfile.Campaign : GameProfile.WorldMap;
                            FileLogRecord recorded = FileBoundary.RecordRefusedWrite(edited, profile: profile, error: error);
                            SaveFileNameEdit.Text = typed;
                            PresentFileError(FileErrorText(edited, recorded: recorded));
                        }
                        catch (GameFileErrorException error)
                        {
                            SaveFileNameEdit.Text = typed;
                            PresentFileError(FileErrorText(edited, recorded: error.Record));
                        }
                    }

                    break;
                case FileDialogMode.SelectMap:
                    if (!IsEmpty(FileNameEdit.Text) && !RtlHost.Files.FileExists(FileNameEdit.Text))
                    {
                        string fullName = path + FileNameEdit.Text;
                        FileOutcome<GameFileTree> opened = FileBoundary.Open(fullName, profile: GameProfile.WorldMap);
                        PresentFileError(FileErrorText(fullName, recorded: opened.Refusal));
                        break;
                    }

                    if (!IsEmpty(FileNameEdit.Text) && RtlHost.Files.FileExists(FileNameEdit.Text))
                    {
                        PickScenarioMap(UI.ScenarioSetup, name: FileNameEdit.Text);
                        LastFileName = FileNameEdit.Text;
                    }

                    break;
                default:
                    break;
            }
        }
    }

    // The open of a save, from this dialog and from the system, and of a map from the system. The game that runs asks about
    // itself first, and the answer opens the file.
    private void OpenGame(string fileName, bool isReloadSilent)
    {
        bool isCampaignName = DocumentKind.CampaignSave.HasExtension(ExtractFileExt(fileName));
        if (isCampaignName && UI.Engine.Demo)
        {
            ReleaseAttempt();
            return;
        }

        bool prepared = isCampaignName ? TryPrepareCampaign(fileName) : TryPrepareMap(fileName);
        if (!prepared)
        {
            return;
        }

        if (DocumentKind.Map.HasExtension(ExtractFileExt(fileName)) && !CanStart(_attemptMap!))
        {
            ReleaseAttempt();
            PresentOtherKind(fileName);
            return;
        }

        StrategicMap? strategicMap = UI.Engine.StrategicMapOrNull;
        if (strategicMap is not null)
        {
            if (strategicMap.CombatMap is not null)
            {
                UI.General.ReturnToTitle();
            }
            else
            {
                ExitGameMode mode = isReloadSilent && SameFile(UI.Engine.Campaign?.FileName ?? strategicMap.FileName, second: fileName)
                    ? ExitGameMode.Reload
                    : ExitGameMode.Load;
                strategicMap.ExitGame(mode, done: ExitForLoad);
            }
        }

        StrategicMap? engineStrategicMap = UI.Engine.StrategicMapOrNull;
        if (engineStrategicMap is null || engineStrategicMap.ExitPending)
        {
            Window.Visible = false;
            if (UI.Find<ScenarioSetup>() is { ScenarioSetupPanel.Visible: true } setup)
            {
                // The page gives its place to the file as the button for the way back does.
                setup.CloseSetup();
                UI.MultiWindow.Execute("");
            }

            LoadSelectedGame(fileName);
            if (UI.Find<TitleWindow>() is not { MainWindow.Visible: true } && UI.Find<MultiWindow>() is { MultiPanel: { } page })
            {
                page.Visible = false;
            }

            // This click already opened the file. Clearing the deferred open keeps the
            // next frame from loading it again.
            GameHost.DeferredSetupAction = DeferredSetupAction.None;
        }
    }

    /// <summary>
    /// The name that this dialog proposes belongs to the game that runs, so it changes when a game starts and when the player
    /// saves one. A file that the player picked and that did not open changes nothing (deviations.md section 384).
    /// </summary>
    internal void TakeNameOfGame() => LastFileName = UI.Engine.Campaign?.FileName ?? UI.Engine.StrategicMap.FileName;

    // The next list shows the folder of the save that opened. A folder outside of the game never becomes the one of the list.
    private void TakeFolderOfSave(string fileName)
    {
        if (!FileBoundary.IsExternal(fileName))
        {
            Directory = DirectoryOf(fileName);
        }
    }

    // The page that starts a scenario takes no other map.
    private bool CanStart(StrategicMap map)
        => map.ConnectionType != PlayerConnectionType.Email && (!UI.Engine.Demo || map.ShowAllPlayers);

    /// <summary>
    /// Opens a save or a map that the player picked outside of this dialog, in any folder (deviations.md sections 382 and 383).
    /// A map opens the page that starts a scenario.
    /// </summary>
    internal void OpenFromHost(string path)
    {
        string fileName;
        try
        {
            fileName = RtlHost.Files.ExpandPath(path);
        }
        catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException or NotSupportedException or PathTooLongException or IOException)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            PresentNotOpened(path);
            return;
        }

        DocumentKind? kind = DocumentKind.ForExtension(ExtractFileExt(fileName));
        if (kind != DocumentKind.Save && kind != DocumentKind.CampaignSave && kind != DocumentKind.Map)
        {
            PresentOtherKind(fileName);
            return;
        }

        // A file that the player opened again can be a mistake, so the same file asks too.
        OpenGame(fileName, isReloadSilent: false);
    }

    internal void PresentNotOpened(string path) => PresentFileError(PlayerFileText(PortMessage.Translate(PortText.FileNotOpened), fileName: path));

    private void PresentOtherKind(string path) => PresentFileError(PlayerFileText(PortMessage.Translate(Text.FileErrorText.OtherKind), fileName: path));

    /// <summary>The name without an extension that a dialog of the system offers for a save of this game.</summary>
    internal static string ProposedName(GameEngine engine, DocumentKind kind)
    {
        string name = SaveBaseName(BareFileName(engine.Campaign?.FileName ?? engine.StrategicMap.FileName), kind: kind, isFromFile: true);
        return IsEmpty(name) ? "Age of Wonders" : name;
    }

    // AoWFileDialog.pas:394
    public void UpDirBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (RtlHost.Files.SetCurrentDirectory(".."))
        {
            FindFiles();
        }
    }

    // AoWFileDialog.pas:400
    public void DriveCmbChange()
    {
        string driveText = DriveComboBox.Items[DriveComboBox.Selected];
        if (RtlHost.Files.SetCurrentDirectory(Copy(DriveComboBox.Items[DriveComboBox.Selected], index: driveText.Length - 3, count: 3)))
        {
            FindFiles();
        }
        else
        {
            FindDrives();
        }
    }

    // AoWFileDialog.pas:406
    public void FileLBChange(ListBox sender)
    {
        ListBox list = sender;
        FileList.Selected = list.Selected;
        SaveList.Selected = list.Selected;
        DateList.Selected = list.Selected;
        if ((uint)FileList.Selected < (uint)_rows.Count && !_rows[FileList.Selected].IsDirectory)
        {
            string fileName = RowName(FileList.Selected);
            SaveFileNameEdit.Text = fileName;
            if (!DocumentKind.CampaignSave.HasExtension(ExtractFileExt(SaveFileNameEdit.Text)))
            {
                List<DroppedObject> dropped = [];
                (StrategicMap? map, FileLogRecord? recorded) = UI.Engine.CreatePreviewHsm<StrategicMap>(SaveFileNameEdit.Text, profile: GameProfile.WorldMap, dropped: dropped);
                if (map is not null)
                {
                    int count = map.Players.Count;
                    SavedPlayersLabel.Text = (count - 1).ToString(CultureInfo.InvariantCulture);
                    switch (map.MapContainer.Width)
                    {
                        case SmallMapWidth:
                            string smallMapLetter = UI.Engine.TranslateResourceString("S");
                            SavedSizeLabel.Text = smallMapLetter;
                            break;
                        case MediumMapWidth:
                            string mediumMapLetter = UI.Engine.TranslateResourceString("M");
                            SavedSizeLabel.Text = mediumMapLetter;
                            break;
                        case LargeMapWidth:
                            string largeMapLetter = UI.Engine.TranslateResourceString("L");
                            SavedSizeLabel.Text = largeMapLetter;
                            break;
                        case OtherExtraLargeMapWidth:
                        case ExtraLargeMapWidth:
                            string extraLargeMapLetter = UI.Engine.TranslateResourceString(s_extraLargeMapLetter);
                            SavedSizeLabel.Text = extraLargeMapLetter;
                            break;
                        default:
                            SavedSizeLabel.Text = "?";
                            break;
                    }

                    SavedTownsLabel.Text = map.StructureControl.CityCount.ToString(CultureInfo.InvariantCulture);
                    SavedTurnsLabel.Text = map.Day.ToString(CultureInfo.InvariantCulture);
                    if (dropped.Count > 0)
                    {
                        ShowDroppedPreview(SaveFileNameEdit.Text, dropped: dropped[0]);
                    }
                    else
                    {
                        RestoreStatStrips();
                    }

                    map.Dispose();
                }
                else
                {
                    ShowPreviewError(SaveFileNameEdit.Text, recorded: recorded);
                }
            }
            else
            {
                FileOutcome<GameFileTree> opened = FileBoundary.Open(SaveFileNameEdit.Text, profile: GameProfile.Campaign);
                if (opened is not FileOutcome<GameFileTree>.Worked)
                {
                    ShowPreviewError(SaveFileNameEdit.Text, recorded: opened.Refusal);
                }
                else
                {
                    SavedPlayersLabel.Text = "";
                    SavedSizeLabel.Text = "";
                    SavedTownsLabel.Text = "";
                    SavedTurnsLabel.Text = "";
                    RestoreStatStrips();
                }
            }
        }
        else
        {
            SavedPlayersLabel.Text = "";
            SavedSizeLabel.Text = "";
            SavedTownsLabel.Text = "";
            SavedTurnsLabel.Text = "";
            RestoreStatStrips();
        }

        FileNameEdit.Text = SaveFileNameEdit.Text;
        ScenarioPlayersLabel.Text = SavedPlayersLabel.Text;
        ScenarioSizeLabel.Text = SavedSizeLabel.Text;
        ScenarioTownsLabel.Text = SavedTownsLabel.Text;
        ShowDeleteButton();
    }

    // AoWFileDialog.pas:586
    public void FileLBDrawItem(in Rect drawRectangle, int drawItem, ref readonly LockedSurface lockedSurface)
    {
        if (RowIsDirectory(drawItem))
        {
            ImageDraw.Required(UI.Graphics.ListIcons, index: 0).ShowClipped(drawRectangle.Left + 2, drawRectangle.Top + 1, lockedSurface);
        }
    }

    // AoWFileDialog.pas:462
    public void FileDialogShow()
    {
        bool opened = false;
        switch (Mode)
        {
            case FileDialogMode.Load:
                opened = OpenAskedFolder(Directory);
                // The list shows one folder. A file that was opened from elsewhere is not in it.
                string lastFolder = DirectoryOf(LastFileName);
                bool isListed = lastFolder.Length == 0 || CompareText(lastFolder.TrimEnd('\\', '/'), Directory.TrimEnd('\\', '/')) == 0;
                string fileName = opened && isListed ? BareFileName(LastFileName) : "";
                SaveFileNameEdit.Text = fileName;
                FileNameEdit.Text = SaveFileNameEdit.Text;
                string selectAFileToLoad = UI.Engine.TranslateResourceString(s_selectFileToLoadText);
                UI.FileDialogWindow.TitleLabel.Text = selectAFileToLoad;
                UI.FileDialogWindow.SaveFileNameEdit.Editable = false;
                string open = UI.Engine.TranslateResourceString(s_openText);
                UI.FileDialogWindow.OpenButton.Text = open;
                SavePanel.Visible = true;
                NewPanel.Visible = false;
                break;
            case FileDialogMode.Save:
                opened = OpenAskedFolder(Directory);
                string savedFileName = opened ? BareFileName(LastFileName) : "";
                DocumentKind kind = UI.Engine.Campaign is not null ? DocumentKind.CampaignSave : DocumentKind.Save;
                SaveFileNameEdit.Text = SaveBaseName(savedFileName, kind: kind, isFromFile: true);
                if (opened && !IsEmpty(SaveFileNameEdit.Text))
                {
                    // The default name shows the file the save writes (own-formats.md 4.2).
                    // A stored name the host refuses stays unexpanded.
                    string unexpanded = SaveFileNameEdit.Text + kind.OriginalExtension;
                    try
                    {
                        SaveFileNameEdit.Text = FileBoundary.WriteName(unexpanded);
                    }
                    catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException or NotSupportedException or PathTooLongException)
                    {
                        SaveFileNameEdit.Text = unexpanded;
                    }
                }

                FileNameEdit.Text = SaveFileNameEdit.Text;
                string saveGameAs = UI.Engine.TranslateResourceString(s_saveGameAsText);
                UI.FileDialogWindow.TitleLabel.Text = saveGameAs;
                UI.FileDialogWindow.SaveFileNameEdit.Editable = true;
                string save = UI.Engine.TranslateResourceString(GameText.SaveText);
                UI.FileDialogWindow.OpenButton.Text = save;
                SavePanel.Visible = true;
                NewPanel.Visible = false;
                break;
            case FileDialogMode.SelectMap:
                string lastExtension = ExtractFileExt(LastFileName);
                if ((lastExtension == DocumentKind.Map.OriginalExtension || lastExtension == DocumentKind.Map.OwnExtension) && !FileBoundary.IsExternal(LastFileName))
                {
                    string mapFileName = ExtractFileName(LastFileName);
                    FileNameEdit.Text = mapFileName;
                }
                else
                {
                    FileNameEdit.Text = "";
                }

                opened = RtlHost.Files.SetCurrentDirectory($"{UI.Engine.StartupDirectory}Scenario\\Custom\\");
                if (!opened)
                {
                    FileNameEdit.Text = "";
                }
                string selectAMap = UI.Engine.TranslateResourceString(s_selectMapText);
                UI.FileDialogWindow.TitleLabel.Text = selectAMap;
                string select = UI.Engine.TranslateResourceString(s_selectText);
                UI.FileDialogWindow.OpenButton.Text = select;
                SavePanel.Visible = false;
                NewPanel.Visible = true;
                break;
            default:
                break;
        }

        if (opened)
        {
            UI.FileDialogWindow.FindDrives();
        }
        else
        {
            ShowClosedFolder();
        }

        ShowDeleteButton();
    }

    // AoWFileDialog.pas:511
    public void SFileNameReturn() => OpenbutClick();

    // AoWFileDialog.pas:516
    public void SFileNameChange()
    {
        FileList.Selected = -1;
        FileLBChange(FileList);
    }

    // AoWFileDialog.pas:522
    public void SaveBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        RememberSortByDate(false);
        SortByName();
    }

    internal void SortByName() => SortRowsByName();

    // AoWFileDialog.pas:549
    public void DateBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        RememberSortByDate(true);
        SortByDate();
    }

    internal void SortByDate() => SortRowsByDate();

    // AoWFileDialog.pas:570
    public void SSBarChange() => SaveList.ListOffset = SaveScrollBar.Position;

    // AoWFileDialog.pas:575
    public void FileDialogHide()
    {
        CloseDeleteQuestionAsNo();
        FinishDialog();
    }

    // AoWFileDialog.pas:580
    public void FileDialogKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (DeleteQuestionIsOpen())
        {
            if (key is VirtualKey.Enter or VirtualKey.Escape)
            {
                AnswerDeleteQuestionNo();
            }

            return;
        }

        // The name field edits its own text. The list, and a dialog with no field, ask to delete.
        if (key == VirtualKey.Delete && DeleteButton is { CaptureInput: true } && !NameFieldEdits())
        {
            AskToDelete();
            return;
        }

        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    private static string VolumeLabel(string drive)
    {
        if (drive.Length != 3 || drive[1] != ':' || drive[2] != '\\' || drive[0] is 'A' or 'a' or 'B' or 'b')
        {
            return "";
        }

        try
        {
            DriveInfo info = new(drive);
            return info.DriveType == DriveType.Network ? "" : $"{info.VolumeLabel} ";
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            _ = error;
            return "";
        }
    }

    /// <summary>The drive name and the folder that the dialog shows for the virtual drive, or null for the ones of the file system. A frame fixture sets the drive of the original's capture here.</summary>
    internal (string Name, string Root)? ShownDrive { get; set; }

    public void FindDrives()
    {
        Drives.Clear();
        string drive = $"{RtlHost.Files.VirtualDrive}\\";
        string label = OperatingSystem.IsWindows() ? VolumeLabel(drive) : "";
        _ = Drives.Add(ShownDrive?.Name ?? $"{label}({drive})");
        DriveComboBox.Items.Clear();
        DriveComboBox.Items.AddStrings(Drives);
        DriveComboBox.Selected = 0;
        FindFiles();
    }

    private static readonly string s_extraLargeMapLetter = "XL";

    private static readonly string s_openText = "Open";

    private static readonly string s_saveGameAsText = "Save game as...";

    private static readonly string s_selectFileToLoadText = "Select a File to Load...";

    private static readonly string s_selectMapText = "Select a Map...";

    private static readonly string s_selectText = "Select";

    // FileDialogWindowCreate sets these three lists.
    internal DelphiStringList Drives { get; set; } = null!;

    internal DelphiStringList Directories { get; set; } = null!;

    internal DelphiStringList<FileTime> Files { get; set; } = null!;

    internal static int CompareFileDates(string firstName, string secondName, object? firstTime, object? secondTime)
    {
        return firstTime is null && secondTime is null
            ? CompareText(firstName, secondName)
            : firstTime is null
                ? -1
                : secondTime is null
                    ? 1
                    : (double)((FileTime)secondTime).Time > ((FileTime)firstTime).Time ? 1 : (double)((FileTime)secondTime).Time < ((FileTime)firstTime).Time ? -1 : 0;
    }

    private bool AttemptMatches(string name, bool isCampaign)
    {
        if (_attemptName is null || CompareText(_attemptName, name) != 0 || _attemptIsCampaign != isCampaign || !_attemptStamped)
        {
            return false;
        }

        DateTime? written;
        try
        {
            written = RtlHost.Files.LastWriteTime(name);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException)
        {
            return false;
        }

        if (written is null || written.Value.Ticks != _attemptStampTicks)
        {
            return false;
        }

        try
        {
            using Stream stream = RtlHost.Files.Open(name, mode: FileOpenMode.Read);
            return stream.Length == _attemptLength;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    private void RememberStamp(string name)
    {
        _attemptStamped = false;
        _attemptLength = 0;
        _attemptStampTicks = 0;
        DateTime? written;
        try
        {
            written = RtlHost.Files.LastWriteTime(name);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException)
        {
            return;
        }

        if (written is null)
        {
            return;
        }

        try
        {
            using Stream stream = RtlHost.Files.Open(name, mode: FileOpenMode.Read);
            _attemptLength = stream.Length;
            _attemptStampTicks = written.Value.Ticks;
            _attemptStamped = true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentOutOfRangeException)
        {
            _attemptStamped = false;
        }
    }

    private void ReleaseAttempt()
    {
        if (_attemptMap is not null && !ReferenceEquals(_attemptMap, UI.Engine.HexSpriteMap))
        {
            _attemptMap.Dispose();
        }

        if (_attemptStartedMap is not null && !ReferenceEquals(_attemptStartedMap, UI.Engine.HexSpriteMap))
        {
            _attemptStartedMap.Dispose();
        }

        if (_attemptCampaign is not null && !ReferenceEquals(_attemptCampaign, UI.Engine.Campaign))
        {
            _attemptCampaign.Dispose();
        }

        ClearAttempt();
    }

    private void ClearAttempt()
    {
        _attemptMap = null;
        _attemptCampaign = null;
        _attemptStartedMap = null;
        _attemptDrops = null;
        _attemptIsCampaign = false;
        _attemptLength = 0;
        _attemptName = null;
        _attemptStampTicks = 0;
        _attemptStamped = false;
    }

    // The engine can hold a second campaign and a second map. Neither constructor assigns the
    // installed property, so both reads finish before anything closes.
    private bool TryPrepareCampaign(string name)
    {
        ReleaseAttempt();
        FileOutcome<GameFileTree> opened = FileBoundary.Open(name, profile: GameProfile.Campaign);
        if (opened is not FileOutcome<GameFileTree>.Worked { Value: var tree })
        {
            PresentFileError(FileErrorText(name, recorded: opened.Refusal));
            return false;
        }

        List<DroppedObject> dropped = [];
        (WorldMapCampaign? Campaign, FileLogRecord? Record) read = UI.Engine.TryReadCampaign(name, tree, dropped: dropped);
        if (read.Campaign is not WorldMapCampaign campaign)
        {
            PresentFileError(FileErrorText(name, recorded: read.Record));
            return false;
        }

        GameMap? started = null;
        if (campaign.ScenarioStarted)
        {
            bool shown = ShowCampaignProgress(name);
            (GameMap? Map, FileLogRecord? Record) startedOpen = default;
            try
            {
                startedOpen = General.ReadWhileWindowsAreHeld(UI.General, read: () => shown
                    ? UI.Engine.ReadDetachedMap(campaign.Map, dropped: dropped, fileName: name, progress: CampaignMapProgress)
                    : UI.Engine.ReadDetachedMap(campaign.Map, dropped: dropped, fileName: name));
                started = startedOpen.Map;
            }
            finally
            {
                HideCampaignProgress(shown);
            }

            if (started is null)
            {
                General.ShowDeferredUserMessages(UI.General);
                campaign.Dispose();
                PresentFileError(FileErrorText(name, recorded: startedOpen.Record ?? read.Record));
                return false;
            }
        }

        _attemptCampaign = campaign;
        _attemptStartedMap = started;
        _attemptDrops = dropped;
        _attemptIsCampaign = true;
        _attemptName = name;
        RememberStamp(name);
        return true;
    }

    // The progress dialog draws over the running game when a display exists. The other windows
    // are hidden for that read and come back when it returns. The map stays installed until the
    // read has returned a map. The song keeps playing until that install.
    private bool ShowCampaignProgress(string name)
    {
        // A progress dialog without its layout shows nothing.
        ProgressDialog? progress = UI.Find<ProgressDialog>();
        if (progress?.Window is null || progress.StatusLabel is null || progress.TitleLabel is null || progress.ProgressBar is null)
        {
            return false;
        }

        string loading = UI.Engine.TranslateResourceString(LayerText.LoadingText);
        string fileName = ExtractFileName(name);
        progress.TitleLabel.Text = $"{loading}: {fileName}...";
        progress.StatusLabel.Text = "";
        progress.ProgressBar.Position = 0;
        progress.ProgressBar.Max = General.ProgressBarScale;
        progress.Window.Visible = true;
        if (!_campaignOverlayRaised && UI.Find<TitleScene>()?.Window is { Visible: false } && UI.Find<General>()?.Manager is not null)
        {
            _campaignOverlay = UI.General.Manager.PendingOverlayPriority;
            _campaignOverlayRaised = true;
            UI.General.Manager.OverlayPriority = WindowManager.LoadOverlayPriority;
        }

        return true;
    }

    private void HideCampaignProgress(bool shown)
    {
        if (!shown)
        {
            return;
        }

        if (_campaignOverlayRaised && UI.Find<General>()?.Manager is not null)
        {
            UI.General.Manager.OverlayPriority = _campaignOverlay;
            _campaignOverlayRaised = false;
        }

        UI.ProgressDialog.Window.Visible = false;
    }

    private void CampaignMapProgress(EngineObject sender, string message, int progression)
    {
        _ = sender;
        UI.General.MapProgress(message, progression);
    }

    private bool TryPrepareMap(string name)
    {
        ReleaseAttempt();
        List<DroppedObject> dropped = [];
        (StrategicMap? map, FileLogRecord? recorded) = UI.Engine.CreatePreviewHsm<StrategicMap>(name, profile: GameProfile.WorldMap, dropped: dropped);
        if (map is null)
        {
            PresentFileError(FileErrorText(name, recorded: recorded));
            return false;
        }

        _attemptMap = map;
        _attemptDrops = dropped;
        _attemptIsCampaign = false;
        _attemptName = name;
        RememberStamp(name);
        return true;
    }

    private void InstallPreparedMap(string name)
    {
        // LoadSelectedGame prepared the map or found it prepared.
        StrategicMap map = _attemptMap!;
        ClearAttempt();
        try
        {
            if (map.ConnectionType != PlayerConnectionType.Network)
            {
                (bool Loaded, FileLogRecord? Record) loaded = General.LoadGame(UI.General, name);
                if (loaded.Loaded)
                {
                    UI.Engine.CloseCampaign();
                    TakeFolderOfSave(name);
                    General.StartGame(UI.General);
                }
                else
                {
                    PresentFileError(FileErrorText(name, recorded: loaded.Record));
                }
            }
            else
            {
                UI.Engine.CloseCampaign();
                UI.Engine.CloseHsm(null);
                UI.TitleScene.HideScene();
                UI.General.HideWindows();
                UI.TaskBar.TaskWindow.Visible = false;
                string relativePath = RtlHost.Files.ExtractRelativePath(UI.Engine.StartupDirectory, destination: name);
                TakeFolderOfSave(name);
                UI.MultiWindow.Execute(relativePath);
            }
        }
        finally
        {
            if (!ReferenceEquals(map, UI.Engine.HexSpriteMap))
            {
                map.Dispose();
            }
        }
    }

    // The page reads the map again, because it takes the players from it.
    private void InstallPreparedPage(string name)
    {
        ReleaseAttempt();
        if (UI.Engine.StrategicMapOrNull is not null || UI.Engine.Campaign is not null)
        {
            UI.General.ReturnToTitle();
        }

        UI.TitleScene.HideScene();
        UI.MultiWindow.OpenMap(RtlHost.Files.ExtractRelativePath(UI.Engine.StartupDirectory, destination: name));
    }

    private void InstallPreparedCampaign(string name)
    {
        // LoadSelectedGame prepared the campaign or found it prepared.
        WorldMapCampaign campaign = _attemptCampaign!;
        GameMap? started = _attemptStartedMap;
        List<DroppedObject> drops = _attemptDrops ?? [];
        StrategicMap? previous = UI.Engine.StrategicMapOrNull;
        ClearAttempt();
        if (UI.Engine.StrategicMapOrNull is not null)
        {
            UI.Engine.CloseHsm(null);
        }

        UI.Engine.InstallReadCampaign(name, campaign: campaign);
        TakeNameOfGame();
        TakeFolderOfSave(name);
        if (campaign.ScenarioStarted && started is not null)
        {
            _ = AudioHost.SongPlayer.Stop(false);
            AudioHost.SongPlayer.Songs.Clear();
            _ = (AudioHost.SoundSystem?.FadeMusicVolume(0, speed: 1));
            UI.Engine.InstallReadMap(started);
        }
        else if (!campaign.ScenarioStarted)
        {
            started?.Dispose();
            UI.TitleScene.HideScene();
            WorldMap.ShowCampaignMap(UI.WorldMap);
        }

        General.ShowDeferredUserMessages(UI.General);
        if (drops.Count > 0)
        {
            DroppedObjectReport report = new(name);
            report.Dropped.AddRange(drops);

            _ = report.Report(UI);
        }

        StrategicMap? strategicMap = UI.Engine.StrategicMapOrNull;
        if (strategicMap is not null && !ReferenceEquals(strategicMap, objB: previous))
        {
            General.StartGame(UI.General);
        }
    }

    private void SaveGame(string name) => UI.Engine.StrategicMap.SaveGame(name);

    private void SaveCampaign(string name)
        // { Original campaign-save command uses the map save routine. }
        => UI.Engine.StrategicMap.SaveGame(name);

    private static void PickScenarioMap(ScenarioSetup dialog, string name)
    {
        string currentDirectory = RtlHost.Files.CurrentDirectory;
        string relative = RtlHost.Files.ExtractRelativePath(dialog.UI.Engine.StartupDirectory, destination: $"{currentDirectory}\\{name}");
        FileLogRecord? recorded = null;
        bool picked = false;
        try
        {
            picked = dialog.SetupControl.PickMap(relative, stored: seen => recorded = seen);
        }
        finally
        {
            dialog.UI.FileDialogWindow.PresentIfNewFailure(relative, recorded: recorded, picked: picked);
        }
        dialog.UI.FileDialogWindow.Window.Visible = false;
    }

    internal static void OpenSelectedGame(FileDialogWindow dialog)
    {
        // A waiting save edits LastFileName. The load that was prepared stays the one that opens
        // (deviations.md section 300). With no prepared load, the last name is the request, as a
        // command-line open is.
        string name = dialog._attemptName ?? dialog.LastFileName;
        dialog.LoadSelectedGame(name);
    }

    internal static void ShowSaveGameEvent(FileDialogWindow dialog, SaveGameEventLog eventLog, ExecuteDoneEvent? done)
    {
        EventWindows.CloseForNextLog(dialog.Window, holdsLog: () => dialog._saveEvent is not null, finish: dialog.FinishDialog);
        dialog._done = done;
        dialog._saveEvent = eventLog;
        dialog.Mode = FileDialogMode.Save;
        dialog.Window.Visible = true;
        if (!IsEmpty(eventLog.Directory) && !OpenAskedFolder(eventLog.Directory))
        {
            dialog.SaveFileNameEdit.Text = "";
            dialog.TitleLabel.Text = eventLog.Title;
            dialog.ShowClosedFolder();
            return;
        }

        dialog.SaveFileNameEdit.Text = eventLog.DefaultName;
        dialog.TitleLabel.Text = eventLog.Title;
        dialog.FindFiles();
    }

    // Save, EmailIn and EmailOut are created the first time a dialog asks for them. The name is
    // offered only after that folder has opened.
    internal static bool OpenAskedFolder(string directory)
    {
        if (IsPlayerFolder(directory) && !RtlHost.Files.DirectoryExists(directory))
        {
            _ = RtlHost.Files.CreateDirectory(directory);
        }

        return RtlHost.Files.SetCurrentDirectory(directory);
    }

    // A folder that did not open keeps no names from the directory that was current.
    internal void ShowClosedFolder()
    {
        Directories.Clear();
        Files.Clear();
        ScenarioPlayersLabel.Text = "";
        ScenarioSizeLabel.Text = "";
        ScenarioTownsLabel.Text = "";
        SavedPlayersLabel.Text = "";
        SavedSizeLabel.Text = "";
        SavedTownsLabel.Text = "";
        SavedTurnsLabel.Text = "";
        RestoreStatStrips();
        FileList.Selected = -1;
        SaveList.Selected = -1;
        DateList.Selected = -1;
        FileList.ListOffset = 0;
        SaveList.ListOffset = 0;
        DateList.ListOffset = 0;
        PathEdit.Text = "";
        SaveFileNameEdit.Text = "";
        FileNameEdit.Text = "";
        ShowListedFiles();
        ShowDeleteButton();
    }

    private static bool IsPlayerFolder(string directory)
    {
        string name = ExtractFileName(directory.TrimEnd('\\'));
        return CompareText(name, "Save") == 0 || CompareText(name, "EmailIn") == 0 || CompareText(name, "EmailOut") == 0;
    }
}
