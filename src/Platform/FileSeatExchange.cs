using Aow.Game.Seats;

namespace Aow.Platform;

/// <summary>
/// The exchange with the program that plays a seat through two files of one folder. The game writes its status to
/// <see cref="RequestName"/>, and the program answers with <see cref="ReplyName"/>. Each side writes another file and
/// renames it, so nobody reads half of a file. A file that the other side holds open waits for the next call.
/// </summary>
public sealed class FileSeatExchange(string directory) : ISeatExchange
{
    public const string RequestName = "request.json";
    public const string ReplyName = "reply.json";
    public const string ReadReplyName = "reply-read.json";
    private const string WrittenSuffix = ".tmp";

    /// <summary>The last status waits for a reader at most this many times this pause.</summary>
    private const int LastSendCount = 40;

    private static readonly TimeSpan s_lastSendPause = TimeSpan.FromMilliseconds(25);

    private string? _unsent;
    private bool _hasUnreadReply;
    private int _playCount;

    /// <summary>The program behind the files tells nobody that it stopped. The limit of the play covers that.</summary>
    public string? SilenceReason => null;

    public int StartPlay(int previousNumber) => _playCount = Math.Max(_playCount, previousNumber) + 1;

    public void Publish(SeatStatus status) => _unsent = status.ToJson();

    public void Send()
    {
        if (_unsent is null)
        {
            return;
        }

        try
        {
            _ = Directory.CreateDirectory(directory);
            string request = Path.Combine(directory, RequestName), written = request + WrittenSuffix;
            File.WriteAllText(written, contents: _unsent);
            File.Move(written, destFileName: request, overwrite: true);
            _unsent = null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The other side reads the file now. The next call sends it.
        }
    }

    public void SendLast()
    {
        for (int i = 0; i < LastSendCount && _unsent is not null; i++)
        {
            Send();
            if (_unsent is not null)
            {
                Thread.Sleep(s_lastSendPause);
            }
        }
    }

    public bool DropReply()
    {
        _hasUnreadReply = false;
        string reply = Path.Combine(directory, ReplyName);
        try
        {
            if (File.Exists(reply))
            {
                File.Delete(reply);
            }

            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public string? TakeReply()
    {
        string reply = Path.Combine(directory, ReplyName), readReply = Path.Combine(directory, ReadReplyName);
        if (!_hasUnreadReply && !File.Exists(reply))
        {
            return null;
        }

        try
        {
            if (!_hasUnreadReply)
            {
                File.Move(reply, destFileName: readReply, overwrite: true);
                _hasUnreadReply = true;
            }

            string text = File.ReadAllText(readReply);
            _hasUnreadReply = false;
            return text;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
