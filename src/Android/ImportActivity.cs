using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Aow.Platform;
using Aow.Platform.Import;
using Aow.Platform.Logging;
using Aow.Rtl;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32.SafeHandles;
using Color = Android.Graphics.Color;

namespace Aow.Mobile;

/// <summary>
/// The first activity. It goes on to the game when the game files are there. Otherwise it asks for
/// the player's copy of the game and unpacks it.
/// </summary>
[Activity(
    Label = "OpenAoW",
    MainLauncher = true,
    Exported = true,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    Theme = "@android:style/Theme.Material.NoActionBar",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize
        | ConfigChanges.ScreenLayout | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.UiMode)]
public sealed class ImportActivity : Activity
{
    private const int ChooseRequest = 1;
    private const int ProgressSteps = 1_000;

    // Two imports never write the same folder. A closed screen cancels its import, and the next one waits for the end.
    private static readonly Lock s_import = new();

    private readonly CancellationTokenSource _closed = new();
    private string _folder = "";
    private MobileStart _mode = MobileStart.Import;
    private ILoggerFactory? _logs;
    private TextView? _message;
    private ProgressBar? _progress;
    private Button? _choose;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        GameFolders.ChooseWhatThePlayerSees(this);
        ImportScreenText.UseDeviceLanguage(Java.Util.Locale.Default.ToLanguageTag());
        if (!OpenLog())
        {
            return;
        }

        _folder = GameFolders.Game(GameFolders.Root(this));
        if (savedInstanceState is not null)
        {
            _mode = savedInstanceState.GetString("import-mode") switch
            {
                nameof(MobileStart.ImportAfterDamage) => MobileStart.ImportAfterDamage,
                nameof(MobileStart.ImportIncomplete) => MobileStart.ImportIncomplete,
                _ => MobileStart.Import,
            };
            SetContentView(CreateView());
            return;
        }

        MobileStart next;
        lock (s_import)
        {
            next = GameDataImporter.Next(_folder, playerFolder: Path.Combine(GameFolders.Root(this), path2: "user"));
        }

        if (next == MobileStart.Play)
        {
            StartGame();
            return;
        }

        _mode = next;
        SetContentView(CreateView());
    }

    protected override void OnSaveInstanceState(Bundle outState)
    {
        base.OnSaveInstanceState(outState);
        outState.PutBoolean("import-open", value: true);
        outState.PutString("import-mode", value: _mode.ToString());
    }

    protected override void OnDestroy()
    {
        _closed.Cancel();
        DisposeLog();
        base.OnDestroy();
    }

    // False when the player folder cannot be made. The screen then shows the same words as GameStart and the start stops.
    private bool OpenLog()
    {
        if (_logs is not null)
        {
            return true;
        }

        string root = GameFolders.Root(this);
        string user = Path.Combine(root, path2: "user");
        try
        {
            _ = Directory.CreateDirectory(user);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ShowFolderError(root, error);
            return false;
        }

        _logs = HostLogging.Create(user);
        RtlHost.LoggerFactory = _logs;
        return true;
    }

    private void ShowFolderError(string root, Exception error)
    {
        TextView text = new(this)
        {
            Text = HostSentences.FoldersNotCreated(root, error),
            TextSize = 16,
        };
        text.SetTextColor(Color.White);
        text.SetSingleLine(false);
        Button close = new(this) { Text = "OK" };
        close.SetAllCaps(false);
        close.Click += (_, _) => Finish();
        int gap = Pixels(12);
        LinearLayout column = new(this) { Orientation = Orientation.Vertical };
        column.SetPadding(gap * 2, top: gap, right: gap * 2, bottom: gap);
        LinearLayout.LayoutParams textLayout = new(ViewGroup.LayoutParams.MatchParent, height: ViewGroup.LayoutParams.WrapContent) { TopMargin = gap };
        LinearLayout.LayoutParams closeLayout = new(ViewGroup.LayoutParams.MatchParent, height: ViewGroup.LayoutParams.WrapContent) { TopMargin = gap };
        column.AddView(text, @params: textLayout);
        column.AddView(close, @params: closeLayout);
        ScrollView scroll = new(this);
        scroll.SetBackgroundColor(Color.Black);
        int width = Math.Min(Pixels(600), Resources?.DisplayMetrics?.WidthPixels ?? int.MaxValue);
        scroll.AddView(column, @params: new FrameLayout.LayoutParams(width, height: ViewGroup.LayoutParams.WrapContent, gravity: GravityFlags.CenterHorizontal));
        SetContentView(scroll);
    }

    private void DisposeLog()
    {
        if (_logs is null)
        {
            return;
        }

        if (ReferenceEquals(RtlHost.LoggerFactory, _logs))
        {
            RtlHost.LoggerFactory = NullLoggerFactory.Instance;
        }

        _logs.Dispose();
        _logs = null;
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode == ChooseRequest && resultCode == Result.Ok && data?.Data is { } file)
        {
            Unpack(file);
        }
    }

    private View CreateView()
    {
        TextView title = new(this) { Text = ImportScreenText.TitleFor(_mode), TextSize = 26 };
        title.SetTextColor(Color.White);
        TextView text = new(this) { Text = ImportScreenText.ExplanationFor(_mode, refusal: GameDataImporter.LastRefusal), TextSize = 16 };
        text.SetSingleLine(false);
        _message = new TextView(this) { TextSize = 16, Visibility = ViewStates.Gone };
        _message.SetTextColor(Color.Orange);
        _progress = new ProgressBar(this, attrs: null, defStyleAttr: Android.Resource.Attribute.ProgressBarStyleHorizontal) { Max = ProgressSteps, Visibility = ViewStates.Gone };
        _choose = new Button(this) { Text = ImportScreenText.Choose };
        _choose.SetAllCaps(false);
        _choose.Click += (_, _) => Choose();

        int gap = Pixels(12);
        LinearLayout column = new(this) { Orientation = Orientation.Vertical };
        column.SetPadding(gap * 2, top: gap, right: gap * 2, bottom: gap);
        foreach (View view in (View[])[title, text, _message, _progress, _choose])
        {
            LinearLayout.LayoutParams layout = new(ViewGroup.LayoutParams.MatchParent, height: ViewGroup.LayoutParams.WrapContent) { TopMargin = gap };
            column.AddView(view, @params: layout);
        }

        // Large text sizes need more height than a phone has on its side.
        ScrollView scroll = new(this);
        scroll.SetFitsSystemWindows(true);
        scroll.SetBackgroundColor(Color.Black);
        int width = Math.Min(Pixels(600), Resources?.DisplayMetrics?.WidthPixels ?? int.MaxValue);
        scroll.AddView(column, @params: new FrameLayout.LayoutParams(width, height: ViewGroup.LayoutParams.WrapContent, gravity: GravityFlags.CenterHorizontal));
        return scroll;
    }

    private int Pixels(int points) => (int)(points * (Resources?.DisplayMetrics?.Density ?? 1));

    private void Choose()
    {
        // The provider of a download often does not know the type of an .exe file, so every file can be chosen.
        Intent intent = new(Intent.ActionOpenDocument);
        _ = intent.AddCategory(Intent.CategoryOpenable);
        _ = intent.SetType("*/*");
        StartActivityForResult(intent, requestCode: ChooseRequest);
    }

    private void Unpack(Android.Net.Uri file)
    {
        _choose!.Enabled = false;
        _message!.Visibility = ViewStates.Gone;
        _progress!.Progress = 0;
        _progress.Visibility = ViewStates.Visible;
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        CancellationToken closed = _closed.Token;
        _ = Task.Run(() =>
        {
            Exception? failure = null;
            try
            {
                lock (s_import)
                {
                    using FileStream source = Open(file, closed);
                    GameDataImporter.Import(source, _folder, progress: new Done(this), cancellation: closed);
                }
            }
            catch (Exception error)
            {
                failure = error;
            }

            if (!closed.IsCancellationRequested)
            {
                RunOnUiThread(() => Finish(failure));
            }
        });
    }

    // A file on the phone can be read at any place. One from a cloud service comes as a pipe, so it is copied first.
    private FileStream Open(Android.Net.Uri file, CancellationToken closed)
    {
        ParcelFileDescriptor descriptor = ContentResolver?.OpenFileDescriptor(file, mode: "r")
            ?? throw GameImportException.NotOpened("Android");
        FileStream source;
        using (descriptor)
        {
            source = new FileStream(new SafeFileHandle(descriptor.DetachFd(), ownsHandle: true), access: FileAccess.Read);
        }

        if (source.CanSeek)
        {
            return source;
        }

        using (source)
        {
            string copyPath = Path.Combine(CacheDir!.AbsolutePath, "chosen-file");
            FileStream copy = new(copyPath, mode: FileMode.Create, access: FileAccess.ReadWrite, share: FileShare.None, bufferSize: 1 << 16, options: FileOptions.DeleteOnClose);
            try
            {
                source.CopyToAsync(copy, cancellationToken: closed).GetAwaiter().GetResult();
                return copy;
            }
            catch
            {
                copy.Dispose();
                throw;
            }
        }
    }

    private void Finish(Exception? failure)
    {
        Window?.ClearFlags(WindowManagerFlags.KeepScreenOn);
        if (failure is null)
        {
            StartGame();
            return;
        }

        _ = Android.Util.Log.Error("OpenAoW", msg: failure.ToString());
        _message!.Text = ImportScreenText.Failure(failure);
        _message.Visibility = ViewStates.Visible;
        _progress!.Visibility = ViewStates.Gone;
        _choose!.Enabled = true;
    }

    private void StartGame()
    {
        DisposeLog();
        StartActivity(new Intent(this, type: typeof(MainActivity)));
        Finish();
    }

    private sealed class Done(ImportActivity activity) : IProgress<GameImportProgress>
    {
        private int _step = -1;

        public void Report(GameImportProgress value)
        {
            int step = value.TotalBytes == 0 ? 0 : (int)(value.WrittenBytes * ProgressSteps / value.TotalBytes);
            if (step != _step)
            {
                _step = step;
                activity.RunOnUiThread(() => activity._progress!.Progress = step);
            }
        }
    }
}
