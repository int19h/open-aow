namespace Aow.Platform;

/// <summary>Writes a file that another program can read at the same moment. The reader finds the old content or the whole new one.</summary>
internal static class SeatFiles
{
    private const string WrittenSuffix = ".tmp";

    /// <summary>A last write waits for a reader at most this many times this pause.</summary>
    private const int LastAttemptCount = 40;

    private static readonly TimeSpan s_lastAttemptPause = TimeSpan.FromMilliseconds(25);

    /// <summary>Puts the content in the place of the file. It fails while a reader holds the old one.</summary>
    public static void Replace(string path, string content)
    {
        string written = path + WrittenSuffix;
        File.WriteAllText(written, contents: content);
        File.Move(written, destFileName: path, overwrite: true);
    }

    /// <summary>Tries a write that has no later chance again and again for a second.</summary>
    /// <param name="attempt">Returns whether the file is written.</param>
    public static bool Persist(Func<bool> attempt)
    {
        for (int i = 0; i < LastAttemptCount; i++)
        {
            if (attempt())
            {
                return true;
            }

            Thread.Sleep(s_lastAttemptPause);
        }

        return false;
    }
}
