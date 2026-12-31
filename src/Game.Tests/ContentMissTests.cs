using System.Collections.Concurrent;
using Aow.Game.Audio;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Graphics;
using Aow.Rtl.Localize;
using Microsoft.Extensions.Logging;

namespace Aow.Game.Tests;

// Issue 619. A missing glyph, text, sound effect or song names itself once.
// The test reads the log the host writes. The product has no sink.
// The fixture directory is current, so a bare font name stays a bare name.
[Collection("Engine")]
[EngineState]
public sealed class ContentMissTests
{
    [Fact]
    public void TenMissingCharactersNameEachCharacterOnce()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        ImageLibraryFont font = Font("glyph-miss-ten.ilb", count: 32);
        _ = font.GetTextWidth("ABCDEFGHIJ");
        _ = font.GetTextWidth("ABCDEFGHIJ");
        string[] lines = Warnings(logs);
        Assert.Equal(10, lines.Length);
        string glyphs = "ABCDEFGHIJ";
        for (int code = 65; code <= 74; code++)
        {
            char glyph = glyphs[code - 65];
            string line = string.Create(System.Globalization.CultureInfo.InvariantCulture, handler: $"glyph-miss-ten.ilb has no glyph for U+{code:X4} '{glyph}' (code {code}) in \"ABCDEFGHIJ\".");
            Assert.Contains(line, collection: lines);
        }
    }

    [Fact]
    public void OneMissingCharacterRepeatedInALineNamesOnce()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        ImageLibraryFont font = Font("glyph-miss-repeat-line.ilb", count: 32);
        _ = font.GetTextWidth("AAAAAAAAAA");
        string line = Assert.Single(Warnings(logs));
        Assert.Equal("glyph-miss-repeat-line.ilb has no glyph for U+0041 'A' (code 65) in \"AAAAAAAAAA\".", line);
    }

    [Fact]
    public void PresentGlyphAllocatesNothing()
    {
        ImageLibraryFont font = Font("glyph-miss-present.ilb", count: 80);
        font.SetImage(65, image: new LibraryImage(font));
        for (int i = 0; i < 10_000; i++)
        {
            _ = font.GetTextWidth("A");
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1_000_000; i++)
        {
            _ = font.GetTextWidth("A");
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void RepeatMissAllocatesNothing()
    {
        ImageLibraryFont font = Font("glyph-miss-alloc.ilb", count: 32);
        _ = font.GetTextWidth("A");
        for (int i = 0; i < 10_000; i++)
        {
            _ = font.GetTextWidth("AAAAAAAAAA");
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1_000_000; i++)
        {
            _ = font.GetTextWidth("AAAAAAAAAA");
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void FontIsCollectableAfterAMiss()
    {
        WeakReference reference = MissAndDrop();
        GC.Collect(GC.MaxGeneration, mode: GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, mode: GCCollectionMode.Forced, blocking: true, compacting: true);
        Assert.False(reference.IsAlive);
    }

    [Fact]
    public void MissingTextIdNamesTheListAndLeavesTheDestinationEmpty()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        TextControl control = new(null);
        try
        {
            DelphiStringList destination = [];
            control.RetrieveText(id: 61901, text: destination);
            control.RetrieveText(id: 61901, text: destination);
            Assert.Equal(0, destination.Count);
            string line = Assert.Single(Warnings(logs));
            Assert.Equal("TextControl has no text 61901.", line);
        }
        finally
        {
            control.Dispose();
        }
    }

    [Fact]
    public void TextIndexPastTheEndStaysQuiet()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        TextControl control = new(null);
        try
        {
            _ = Assert.Throws<ArgumentOutOfRangeException>(() => _ = control[4]);
            Assert.Empty(Warnings(logs));
        }
        finally
        {
            control.Dispose();
        }
    }

    [Fact]
    public void UnlabeledStringListKeepsTheOldMessage()
    {
        DelphiStringList lines = [];
        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => _ = lines[0]);
        Assert.Equal("List index out of bounds (0)", error.Message);
    }

    [Fact]
    public void MissingSoundNamesTheLibraryOnce()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        SfxLibrary library = new(null);
        try
        {
            Assert.Null(library.Play(7));
            Assert.Null(library.Play(7));
            string line = Assert.Single(Warnings(logs));
            Assert.Equal("SfxLibrary has no sound effect 7.", line);
        }
        finally
        {
            library.Dispose();
        }
    }

    [Fact]
    public void FindOfAMissingSoundStaysQuiet()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        SfxLibrary library = new(null);
        try
        {
            Assert.Null(library.Find(3));
            Assert.Null(library.Find(4));
            Assert.Empty(Warnings(logs));
        }
        finally
        {
            library.Dispose();
        }
    }

    [Fact]
    public void EmptySongListNamesMusicOnce()
    {
        SoundSystem? previous = AudioHost.SoundSystem;
        try
        {
            AudioHost.SoundSystem = new NullSoundSystem();
            using CollectingLoggerFactory logs = new();
            using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
            SongPlayer player = new();
            Assert.False(player.Play(0));
            Assert.False(player.Play(1));
            Assert.False(player.Play(0, fadeOut: 1, fadeIn: 1));
            string line = Assert.Single(Warnings(logs));
            Assert.Equal("The song list has no music.", line);
        }
        finally
        {
            AudioHost.SoundSystem = previous;
        }
    }

    [Fact]
    public void SilentSoundSystemIsNotAMiss()
    {
        SoundSystem? previous = AudioHost.SoundSystem;
        try
        {
            AudioHost.SoundSystem = null;
            using CollectingLoggerFactory logs = new();
            using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
            SongPlayer player = new();
            Assert.False(player.Play(0));
            Assert.False(player.Play(0, fadeOut: 1, fadeIn: 1));
            Assert.Empty(Warnings(logs));
        }
        finally
        {
            AudioHost.SoundSystem = previous;
        }
    }

    [Fact]
    public void BadSongIndexStaysQuiet()
    {
        SoundSystem? previous = AudioHost.SoundSystem;
        try
        {
            AudioHost.SoundSystem = new NullSoundSystem();
            using CollectingLoggerFactory logs = new();
            using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
            SongPlayer player = new();
            NotifyEvent<DelphiStringList>? change = player.Songs.OnChange;
            player.Songs.OnChange = null;
            _ = player.Songs.Add("Songs\\g619-listed.txt");
            player.Songs.OnChange = change;
            Assert.True(player.Play(0));
            Assert.False(player.Play(4));
            Assert.False(player.Play(4));
            Assert.Empty(Warnings(logs));
        }
        finally
        {
            AudioHost.SoundSystem = previous;
        }
    }

    [Fact]
    public void APartialDropNamesEachMissingFile()
    {
        string root = EngineFixture.Root;
        string kept = Path.Combine(root, "g619-keep.txt");
        string previousBase = AudioHost.BaseSoundEnginePath;
        File.WriteAllBytes(kept, bytes: []);
        try
        {
            AudioHost.BaseSoundEnginePath = root + Path.DirectorySeparatorChar;
            using CollectingLoggerFactory logs = new();
            using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
            SongList list = new(null);
            try
            {
                list.Songs.BeginUpdate();
                _ = list.Songs.Add("g619-keep.txt");
                _ = list.Songs.Add("g619-missing.it");
                list.Songs.EndUpdate();
                Assert.Equal(1, list.Songs.Count);
                Assert.Equal("g619-keep", list.SongNames[0]);
                list.Songs.BeginUpdate();
                list.Songs.Clear();
                _ = list.Songs.Add("g619-keep.txt");
                _ = list.Songs.Add("g619-missing.it");
                list.Songs.EndUpdate();
                string line = Assert.Single(Warnings(logs));
                Assert.Equal("Song list has no song g619-missing.it.", line);
                Assert.Equal(1, list.SongNames.Count);
            }
            finally
            {
                list.Dispose();
            }
        }
        finally
        {
            AudioHost.BaseSoundEnginePath = previousBase;
            if (File.Exists(kept))
            {
                File.Delete(kept);
            }
        }
    }

    [Fact]
    public void ABatchThatRemovesThePlayingSongKeepsOneName()
    {
        string root = EngineFixture.Root;
        string kept = Path.Combine(root, "g619-keep.txt");
        string other = Path.Combine(root, "g619-other.txt");
        string previousBase = AudioHost.BaseSoundEnginePath;
        SoundSystem? previous = AudioHost.SoundSystem;
        File.WriteAllBytes(kept, bytes: []);
        File.WriteAllBytes(other, bytes: []);
        try
        {
            AudioHost.BaseSoundEnginePath = root + Path.DirectorySeparatorChar;
            AudioHost.SoundSystem = new NullSoundSystem();
            SongPlayer player = new();
            player.SetSongChangeHandler(static songPlayer => _ = songPlayer.SongNames[songPlayer.CurrentIndex]);
            _ = player.Songs.Add("g619-other.txt");
            Assert.True(player.Play(0));
            player.Songs.BeginUpdate();
            player.Songs.Clear();
            _ = player.Songs.Add("g619-keep.txt");
            _ = player.Songs.Add("g619-missing.it");
            player.Songs.EndUpdate();
            Assert.Equal(1, player.Songs.Count);
            Assert.Equal(1, player.SongNames.Count);
            Assert.Equal("g619-keep", player.SongNames[player.CurrentIndex]);
        }
        finally
        {
            AudioHost.SoundSystem = previous;
            AudioHost.BaseSoundEnginePath = previousBase;
            if (File.Exists(kept))
            {
                File.Delete(kept);
            }

            if (File.Exists(other))
            {
                File.Delete(other);
            }
        }
    }

    [Fact]
    public void TwoMissingSongsWhileOnePlaysStopTheSongOnce()
    {
        SoundSystem? previous = AudioHost.SoundSystem;
        StopCountSystem system = new("g619-playing.txt");
        try
        {
            AudioHost.SoundSystem = system;
            using CollectingLoggerFactory logs = new();
            using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
            SongPlayer player = new();
            NotifyEvent<DelphiStringList>? change = player.Songs.OnChange;
            player.Songs.OnChange = null;
            _ = player.Songs.Add("g619-playing.txt");
            player.Songs.OnChange = change;
            Assert.True(player.Play(0));
            player.Songs.BeginUpdate();
            player.Songs.Clear();
            _ = player.Songs.Add("Songs\\g619-fold4-a.it");
            _ = player.Songs.Add("Songs\\g619-fold4-b.it");
            player.Songs.EndUpdate();
            Assert.Equal(0, player.Songs.Count);
            Assert.Equal(1, system.StopCount);
            string[] lines = Warnings(logs);
            Assert.Equal(2, lines.Length);
            Assert.Equal("Song list has no song Songs\\g619-fold4-b.it.", lines[0]);
            Assert.Equal("Song list has no song Songs\\g619-fold4-a.it.", lines[1]);
        }
        finally
        {
            AudioHost.SoundSystem = previous;
        }
    }

    [Fact]
    public void TwoMissingSongsInOneUpdateNameEachFile()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        SongList list = new(null);
        try
        {
            list.Songs.BeginUpdate();
            _ = list.Songs.Add("Songs\\g619-no-such-a.it");
            _ = list.Songs.Add("Songs\\g619-no-such-b.it");
            list.Songs.EndUpdate();
            Assert.Equal(0, list.Songs.Count);
            Assert.Equal(0, list.SongNames.Count);
            string[] lines = Warnings(logs);
            Assert.Equal(2, lines.Length);
            Assert.Equal("Song list has no song Songs\\g619-no-such-b.it.", lines[0]);
            Assert.Equal("Song list has no song Songs\\g619-no-such-a.it.", lines[1]);
            list.Songs.BeginUpdate();
            _ = list.Songs.Add("Songs\\g619-no-such-a.it");
            _ = list.Songs.Add("Songs\\g619-no-such-b.it");
            list.Songs.EndUpdate();
            Assert.Equal(2, Warnings(logs).Length);
        }
        finally
        {
            list.Dispose();
        }
    }

    [Fact]
    public void UnreadableSoundFileNamesTheFileOnce()
    {
        SoundSystem? previousSystem = AudioHost.SoundSystem;
        try
        {
            AudioHost.SoundSystem = new UnreadableSampleSystem();
            using CollectingLoggerFactory logs = new();
            using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
            Assert.Null(AudioPlayback.PlaySample("Sounds\\g619-missing.wav"));
            Assert.Null(AudioPlayback.PlaySample("Sounds\\g619-missing.wav"));
            Assert.Null(AudioPlayback.PlaySample("Sounds\\g619-missing-b.wav", volume: 1, looped: false, delay: 0, panning: SamplePanning.Center, callback: null));
            Assert.Null(AudioPlayback.PlaySample("Sounds\\g619-missing-b.wav", volume: 1, looped: false, delay: 0, panning: SamplePanning.Center, callback: null));
            string[] lines = Warnings(logs);
            Assert.Equal(2, lines.Length);
            Assert.Contains("Sound file Sounds\\g619-missing.wav did not play.", collection: lines);
            Assert.Contains("Sound file Sounds\\g619-missing-b.wav did not play.", collection: lines);
        }
        finally
        {
            AudioHost.SoundSystem = previousSystem;
        }
    }

    [Fact]
    public void SampleKeepsAnAccentReplacesAControlAndCutsAtForty()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        ImageLibraryFont font = Font("glyph-miss-sample.ilb", count: 32);
        _ = font.GetTextWidth("Aé\nB");
        string[] lines = Warnings(logs);
        Assert.Contains("glyph-miss-sample.ilb has no glyph for U+0041 'A' (code 65) in \"Aé?B\".", collection: lines);
        Assert.Contains("glyph-miss-sample.ilb has no glyph for U+00E9 (code 233) in \"Aé?B\".", collection: lines);
        Assert.Contains("glyph-miss-sample.ilb has no glyph for U+000A (code 10) in \"Aé?B\".", collection: lines);
        Assert.Contains("glyph-miss-sample.ilb has no glyph for U+0042 'B' (code 66) in \"Aé?B\".", collection: lines);
        Assert.Equal(4, lines.Length);

        using CollectingLoggerFactory exactLogs = new();
        using IDisposable exactScope = RtlHost.IsolateLoggerFactory(exactLogs);
        ImageLibraryFont exactFont = Font("glyph-miss-exact.ilb", count: 32);
        string forty = new('A', count: 40);
        _ = exactFont.GetTextWidth(forty);
        string exact = Assert.Single(Warnings(exactLogs));
        Assert.Equal($"glyph-miss-exact.ilb has no glyph for U+0041 'A' (code 65) in \"{forty}\".", exact);

        using CollectingLoggerFactory cutLogs = new();
        using IDisposable cutScope = RtlHost.IsolateLoggerFactory(cutLogs);
        ImageLibraryFont cut = Font("glyph-miss-cut.ilb", count: 32);
        string longText = new('A', count: 41);
        _ = cut.GetTextWidth(longText);
        string cutLine = Assert.Single(Warnings(cutLogs));
        string prefix = new('A', count: 37);
        string sample = prefix + "...";
        Assert.Equal($"glyph-miss-cut.ilb has no glyph for U+0041 'A' (code 65) in \"{sample}\".", cutLine);
    }

    [Fact]
    public void ASampleDoesNotSplitASurrogatePair()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        ImageLibraryFont font = Font("glyph-miss-surrogate.ilb", count: 32);
        string text = new string('A', count: 36) + "\uD800\uDC00ZZZZ";
        _ = font.GetTextWidth(text);
        string sample = new string('A', count: 36) + "...";
        string[] lines = Warnings(logs);
        Assert.NotEmpty(lines);
        Assert.All(lines, line => Assert.Contains($"in \"{sample}\".", line, comparisonType: StringComparison.Ordinal));
        Assert.DoesNotContain("\uD800", string.Join(separator: "\n", value: lines), comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void OtherDrawPathsNameAMissAndASpaceStaysQuiet()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        ImageLibraryFont font = Font("glyph-miss-paths.ilb", count: 32);
        _ = font.GetTextHeight("E ");
        font.ShowText(0, 0, text: "D ", lockedSurface: default);
        font.SetText(0, 0, text: "F ", lockedSurface: default, mode: SetTextModes.None, showInfo: default);
        _ = font.GetTextWidth(" ");
        string[] lines = Warnings(logs);
        Assert.Contains("glyph-miss-paths.ilb has no glyph for U+0045 'E' (code 69) in \"E \".", collection: lines);
        Assert.Contains("glyph-miss-paths.ilb has no glyph for U+0044 'D' (code 68) in \"D \".", collection: lines);
        Assert.Contains("glyph-miss-paths.ilb has no glyph for U+0046 'F' (code 70) in \"F \".", collection: lines);
        Assert.Equal(3, lines.Length);
    }

    [Fact]
    public void MiddleDotHasNoQuotedCharacter()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        ImageLibraryFont font = Font("glyph-miss-dot.ilb", count: 32);
        _ = font.GetTextWidth("·");
        string line = Assert.Single(Warnings(logs));
        Assert.Equal("glyph-miss-dot.ilb has no glyph for U+00B7 (code 183) in \"·\".", line);
    }

    [Fact]
    public void AMissingTypographicByteMatchesItsPlainForm()
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        ImageLibraryFont font = PlainFont("glyph-plain-form.ilb");
        (string Fancy, string Plain)[] pairs =
        [
            ("Oracle\u2019s Eye", "Oracle's Eye"),
            ("\u2018", "'"),
            ("\u2019", "'"),
            ("\u201C", "\""),
            ("\u201D", "\""),
            ("\u2013", "-"),
            ("\u2014", "-"),
            ("\u2026", "..."),
            ("Spiel speichern unter\u2026", "Spiel speichern unter..."),
        ];
        foreach ((string fancy, string plain) in pairs)
        {
            string stored = fancy;
            AssertSameDraw(font, fancy, plain);
            Assert.Same(stored, fancy);
        }

        font.CharacterDistance = -2;
        AssertSameDraw(font, fancy: "Oracle\u2019s Eye", plain: "Oracle's Eye");
        AssertSameDraw(font, fancy: "\u2026", plain: "...");
        AssertSameDraw(font, fancy: "Spiel speichern unter\u2026", plain: "Spiel speichern unter...");
        Assert.Empty(Warnings(logs));
    }

    [Fact]
    public void AMissingTypographicByteKeepsTheGapWhileOriginalBugsAreEmulated()
    {
        using EmulatedOriginalBugs emulation = new(isOn: true);
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        ImageLibraryFont font = PlainFont("glyph-emulated-gap.ilb");
        (string Fancy, string Plain, int Code)[] singles =
        [
            ("\u2018", "'", 145),
            ("\u2019", "'", 146),
            ("\u201C", "\"", 147),
            ("\u201D", "\"", 148),
            ("\u2013", "-", 150),
            ("\u2014", "-", 151),
            ("\u2026", "...", 133),
        ];
        foreach ((string fancy, string plain, int code) in singles)
        {
            Assert.Equal(5 + font.CharacterDistance, font.GetTextWidth(fancy));
            Assert.NotEqual(font.GetTextWidth(plain), font.GetTextWidth(fancy));
            byte[] pixels = Pixels(64, 16, lockedSurface => font.ShowText(4, 4, text: fancy, lockedSurface));
            Assert.All(pixels, value => Assert.Equal(0, value));
            string line = Assert.Single(Warnings(logs), candidate => candidate.Contains(value: $"code {code}", comparisonType: StringComparison.Ordinal));
            Assert.Contains($"code {code}", line, comparisonType: StringComparison.Ordinal);
        }

        const string eye = "Oracle\u2019s Eye";
        Assert.Equal(font.GetTextWidth("Oracle") + 5 + font.CharacterDistance + font.GetTextWidth("s Eye"), font.GetTextWidth(eye));
        Assert.NotEqual(font.GetTextWidth("Oracle's Eye"), font.GetTextWidth(eye));
        const string title = "Spiel speichern unter\u2026";
        const string periods = "Spiel speichern unter...";
        Assert.Equal(font.GetTextWidth("Spiel speichern unter") + 5 + font.CharacterDistance, font.GetTextWidth(title));
        Assert.NotEqual(font.GetTextWidth(periods), font.GetTextWidth(title));
        byte[] titlePixels = Pixels(320, 24, lockedSurface => font.ShowText(4, 4, text: title, lockedSurface));
        byte[] periodPixels = Pixels(320, 24, lockedSurface => font.ShowText(4, 4, text: periods, lockedSurface));
        Assert.NotEqual(periodPixels, titlePixels);
        Assert.Equal(7, Warnings(logs).Length);
    }

    [Fact]
    public void APlainFormAllocatesNothing()
    {
        ImageLibraryFont font = PlainFont("glyph-plain-alloc.ilb");
        const string text = "Oracle\u2019s Eye\u2026";
        for (int i = 0; i < 10_000; i++)
        {
            _ = font.GetTextWidth(text);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1_000_000; i++)
        {
            _ = font.GetTextWidth(text);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Dib16Surface surface = new(320, 24, pixelFormatId: PixelFormat.Rgb555);
        LockedSurface lockedSurface = surface.Lock().SurfaceOrDefault;
        try
        {
            for (int i = 0; i < 10_000; i++)
            {
                font.ShowText(4, 4, text, lockedSurface);
            }

            before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1_000_000; i++)
            {
                font.ShowText(4, 4, text, lockedSurface);
            }

            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        finally
        {
            _ = surface.Unlock();
        }
    }

    [Fact]
    public void AHeldGlyph146IsItsOwnAndAStrangerKeepsTheGap()
    {
        using CollectingLoggerFactory ownLogs = new();
        using IDisposable ownScope = RtlHost.IsolateLoggerFactory(ownLogs);
        ImageLibraryFont own = PlainFont("glyph-own-146.ilb");
        own.SetImage(146, image: new InkGlyph(own, ink: 900) { Width = 11, Height = 9 });
        Assert.Equal(11 + own.CharacterDistance, own.GetTextWidth("\u2019"));
        Assert.NotEqual(own.GetTextWidth("'"), own.GetTextWidth("\u2019"));
        byte[] ownPixels = Pixels(64, 16, lockedSurface => own.ShowText(4, 4, text: "\u2019", lockedSurface));
        byte[] apostrophePixels = Pixels(64, 16, lockedSurface => own.ShowText(4, 4, text: "'", lockedSurface));
        Assert.NotEqual(apostrophePixels, ownPixels);
        Assert.Empty(Warnings(ownLogs));

        using CollectingLoggerFactory gapLogs = new();
        using IDisposable gapScope = RtlHost.IsolateLoggerFactory(gapLogs);
        ImageLibraryFont gap = PlainFont("glyph-stranger.ilb");
        gap.SetImage(index: 'Z', image: null);
        Assert.Equal(5 + gap.CharacterDistance, gap.GetTextWidth("Z"));
        byte[] blank = Pixels(64, 16, lockedSurface => gap.ShowText(4, 4, text: "Z", lockedSurface));
        Assert.All(blank, value => Assert.Equal(0, value));
        _ = gap.GetTextWidth("Z");
        string gapLine = Assert.Single(Warnings(gapLogs));
        Assert.Contains("U+005A 'Z' (code 90)", gapLine, comparisonType: StringComparison.Ordinal);

        using CollectingLoggerFactory ellipsisLogs = new();
        using IDisposable ellipsisScope = RtlHost.IsolateLoggerFactory(ellipsisLogs);
        ImageLibraryFont ellipsis = PlainFont("glyph-ellipsis-gap.ilb");
        ellipsis.SetImage(46, image: null);
        Assert.Equal(5 + ellipsis.CharacterDistance, ellipsis.GetTextWidth("\u2026"));
        Assert.NotEqual(3 * (5 + ellipsis.CharacterDistance), ellipsis.GetTextWidth("\u2026"));
        byte[] ellipsisPixels = Pixels(64, 16, lockedSurface => ellipsis.ShowText(4, 4, text: "\u2026", lockedSurface));
        Assert.All(ellipsisPixels, value => Assert.Equal(0, value));
        _ = ellipsis.GetTextWidth("\u2026");
        string ellipsisLine = Assert.Single(Warnings(ellipsisLogs));
        Assert.Contains("U+2026 (code 133)", ellipsisLine, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("code 46", ellipsisLine, comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void TheTitlePagesDrawTheirPicturesWithoutAGlyphWarning()
    {
        using CollectingLoggerFactory logs = new();
        using IDisposable scope = RtlHost.IsolateLoggerFactory(logs);
        GameEngine engine = EngineFixture.Engine;
        string developed = engine.TranslateResourceString("Co-developed by:");
        ImageLibraryFont font = PlainFont("glyph-title.ilb");
        font.CharacterDistance = 0;
        StampText(font, text: developed);
        StampText(font, text: "Copyright (C) 1999,2000 Triumph Studios");
        ImageLibrary images = new(null);
        InkGlyph left = new(images, ink: 0x7C00) { Width = 4, Height = 4 };
        InkGlyph right = new(images, ink: 0x03E0) { Width = 4, Height = 4 };
        InkGlyph credits = new(images, ink: 0x001F) { Width = 4, Height = 4 };
        InkGlyph creditsRight = new(images, ink: 0x7FFF) { Width = 4, Height = 4 };
        images.SetImage(4, image: left);
        images.SetImage(5, image: right);
        images.SetImage(6, image: credits);
        images.SetImage(2, image: creditsRight);
        UIContext ui = new(engine);
        TitleScene title = ui.Add(new TitleScene(ui));
        MemberNames.Field(typeof(TitleScene), name: nameof(TitleScene.TitleSceneImages))!.SetValue(title, value: images);
        MemberNames.Field(typeof(TitleScene), name: "_creditsFont")!.SetValue(title, value: font);
        MemberNames.Field(typeof(TitleScene), name: "_showIntro")!.SetValue(title, value: true);
        Dib16Surface surface = new(400, 240, pixelFormatId: PixelFormat.Rgb555);
        _ = surface.Clear(Color.Black);
        LockedSurface lockedSurface = surface.Lock().SurfaceOrDefault;
        try
        {
            for (int call = 0; call < 390; call++)
            {
                title.DrawIntro(ref lockedSurface);
            }

            int x = lockedSurface.Width / 2;
            int y = lockedSurface.Height / 2;
            Assert.Equal(0x7C00, PixelAt(lockedSurface, x: x - 75 - (left.Width / 2), y: y - (left.Height / 2)));
            Assert.Equal(0x03E0, PixelAt(lockedSurface, x: x + 75 - (right.Width / 2), y: y - (right.Height / 2)));
            Assert.Equal(0x001F, PixelAt(lockedSurface, x: x - 75 - (credits.Width / 2), y: y - (credits.Height / 2) + 20));
            Assert.Equal(0x7FFF, PixelAt(lockedSurface, x: x + 75 + 15 - (creditsRight.Width / 2), y: y - (creditsRight.Height / 2) + 20));
        }
        finally
        {
            _ = surface.Unlock();
        }

        Assert.Equal(84, left.Shows);
        Assert.Equal(84, right.Shows);
        Assert.Equal(84, credits.Shows);
        Assert.Equal(84, creditsRight.Shows);
        Assert.Equal(390, MemberNames.Field(typeof(TitleScene), name: "_introFrame")!.GetValue(title));
        Assert.False((bool)MemberNames.Field(typeof(TitleScene), name: "_showIntro")!.GetValue(title)!);
        Assert.Empty(Warnings(logs));
    }

    [Fact]
    public void AnEmptyResourceStringStaysEmptyWithAndWithoutADictionary()
    {
        GameEngine engine = EngineFixture.Engine;
        IvBinaryDictionary previous = engine.Dictionary;
        IvBinaryDictionary bare = new();
        try
        {
            Assert.Equal("", engine.TranslateResourceString(""));
            engine.Dictionary = bare;
            bare.SetLanguage(2);
            Assert.Equal("", engine.TranslateResourceString(""));
            bare.SetLanguage(0);
            Assert.Equal("", engine.TranslateResourceString(""));
            engine.Dictionary = null;
            Assert.Equal("", engine.TranslateResourceString(""));
        }
        finally
        {
            engine.Dictionary = previous;
            bare.Dispose();
        }
    }

    private static void AssertSameDraw(ImageLibraryFont font, string fancy, string plain)
    {
        Assert.Equal(font.TextWidth(plain), font.TextWidth(fancy));
        Assert.Equal(font.GetTextWidth(plain), font.GetTextWidth(fancy));
        Assert.Equal(font.GetTextHeight(plain), font.GetTextHeight(fancy));
        byte[] fancyPixels = Pixels(320, 24, lockedSurface => font.ShowText(4, 4, text: fancy, lockedSurface));
        byte[] plainPixels = Pixels(320, 24, lockedSurface => font.ShowText(4, 4, text: plain, lockedSurface));
        Assert.Equal(plainPixels, fancyPixels);
        byte[] setPixels = Pixels(320, 24, lockedSurface => font.SetText(4, 4, text: fancy, lockedSurface));
        Assert.Equal(plainPixels, setPixels);
        ShowInfo info = default;
        byte[] infoPixels = Pixels(320, 24, lockedSurface => font.SetText(4, 4, text: fancy, lockedSurface, mode: SetTextModes.None, showInfo: info));
        Assert.Equal(plainPixels, infoPixels);
        byte[] centered = Pixels(320, 24, lockedSurface => font.SetTextCentered(160, 4, text: fancy, lockedSurface));
        byte[] centeredPlain = Pixels(320, 24, lockedSurface => font.SetTextCentered(160, 4, text: plain, lockedSurface));
        Assert.Equal(centeredPlain, centered);
    }

    private static ImageLibraryFont PlainFont(string fileName)
    {
        ImageLibraryFont font = Font(fileName, count: 160);
        for (int code = 32; code <= 126; code++)
        {
            font.SetImage(code, image: new InkGlyph(font, ink: (ushort)code) { Width = 3 + (code % 5), Height = 4 + (code % 3) });
        }

        return font;
    }

    private static void StampText(ImageLibraryFont font, string text)
    {
        foreach (char character in text)
        {
            int code = Cp1252.Byte(character);
            if (font.GetSafe(code) is null)
            {
                font.SetImage(code, image: new InkGlyph(font, ink: (ushort)(code + 1)) { Width = 3, Height = 5 });
            }
        }
    }

    private static byte[] Pixels(int width, int height, Action<LockedSurface> draw)
    {
        Dib16Surface surface = new(width, height, pixelFormatId: PixelFormat.Rgb555);
        _ = surface.Clear(Color.Black);
        LockedSurface lockedSurface = surface.Lock().SurfaceOrDefault;
        try
        {
            draw(lockedSurface);
            return lockedSurface.Data.AsSpan(lockedSurface.DataIndex, length: Math.Abs(lockedSurface.Pitch) * height).ToArray();
        }
        finally
        {
            _ = surface.Unlock();
        }
    }

    private static int PixelAt(in LockedSurface surface, int x, int y)
    {
        int index = surface.DataIndex + (y * surface.Pitch) + (x * 2);
        return surface.Data![index] | (surface.Data[index + 1] << 8);
    }

    private sealed class InkGlyph(CustomImageLibrary? owner, ushort ink) : LibraryImage(owner)
    {
        public int Shows { get; private set; }

        public override void Show(int x, int y, in LockedSurface lockedSurface)
        {
            Shows += 1;
            Paint(x, y, lockedSurface);
        }

        public override void Show(int x, int y, in LockedSurface lockedSurface, in ShowInfo showInfo)
        {
            _ = showInfo;
            Shows += 1;
            Paint(x, y, lockedSurface);
        }

        private void Paint(int x, int y, in LockedSurface lockedSurface)
        {
            if (lockedSurface.Data is null || y < 0 || y >= lockedSurface.Height)
            {
                return;
            }

            for (int column = 0; column < Width; column++)
            {
                int pixelX = x + column;
                if ((uint)pixelX >= (uint)lockedSurface.Width)
                {
                    continue;
                }

                int index = lockedSurface.DataIndex + (y * lockedSurface.Pitch) + (pixelX * 2);
                lockedSurface.Data[index] = (byte)ink;
                lockedSurface.Data[index + 1] = (byte)(ink >> 8);
            }
        }
    }

    private static ImageLibraryFont Font(string fileName, int count)
    {
        return new(null)
        {
            FileName = fileName,
            Count = count,
        };
    }

    private static WeakReference MissAndDrop()
    {
        ImageLibraryFont font = Font("glyph-miss-collect.ilb", count: 1);
        _ = font.GetTextWidth("A");
        return new WeakReference(font);
    }

    private sealed class UnreadableSampleSystem : SoundSystem
    {
        protected internal override SampleDataClass SampleDataClass()
            => new(name: "unreadable", create: MissingFile, createEx: MissingMemory);

        public override bool SfxEnabled => true;

        private static SampleData MissingFile(string name) => throw new FileNotFoundException(name);

        private static SampleData MissingMemory(in WaveFormat format, object data, int size)
        {
            _ = format;
            _ = data;
            _ = size;
            throw new InvalidOperationException();
        }
    }

    private sealed class StopCountSystem : SoundSystem
    {
        private readonly string _playing;

        internal StopCountSystem(string playing) => _playing = playing;

        internal int StopCount { get; private set; }

        public override bool PlaySong(string fileName, int fadeOut, int fadeIn, bool loop)
        {
            _ = fadeOut;
            _ = fadeIn;
            _ = loop;
            return fileName == _playing;
        }

        public override bool StopSong()
        {
            StopCount += 1;
            return true;
        }
    }

    private static string[] Warnings(CollectingLoggerFactory logs)
        => [.. logs.Entries.Where(static entry => entry.EventId.Id == 35_509 && IsMiss(entry.Text)).Select(static entry => entry.Text)];

    private static bool IsMiss(string text)
        => text.Contains(value: "has no ", comparisonType: StringComparison.Ordinal)
            || text.Contains(value: "did not play.", comparisonType: StringComparison.Ordinal);

    private readonly record struct LogEntry(EventId EventId, LogLevel Level, string Text);

    private sealed class CollectingLoggerFactory : ILoggerFactory
    {
        private readonly ConcurrentQueue<LogEntry> _entries = new();

        public LogEntry[] Entries => [.. _entries];

        public ILogger CreateLogger(string categoryName) => new Collector(_entries);

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public void Dispose()
        {
        }

        private sealed class Collector(ConcurrentQueue<LogEntry> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => entries.Enqueue(new LogEntry(eventId, Level: logLevel, Text: formatter(state, exception)));
        }
    }
}
