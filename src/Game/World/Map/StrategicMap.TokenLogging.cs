using System.Globalization;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Rtl;

namespace Aow.Game.World.Map;

public sealed partial class StrategicMap
{
    // AoWHSMap.PAS:2100. The dialog answers are the VCL results mrYes, mrNo and mrAll.
    private const int DialogYes = 6;
    private const int DialogNo = 7;
    private const int DialogAll = 8;

    private Stream? _tokenLog;

    // Delphi I- suppresses file errors on these diagnostic writes.
    private void WriteTokenLog(string text, bool flush = false)
    {
        try
        {
            if (_tokenLog is null)
            {
                return;
            }

            _tokenLog.Write(Cp1252.Encode($"{text}\r\n"));
            if (flush)
            {
                _tokenLog.Flush();
            }
        }
        catch (IOException error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }
    }

    public void StartTokenEventLogging()
    {
        if (TokenEventLogging || Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            return;
        }

        try
        {
            try
            {
                _tokenLog = RtlHost.Files.Open($"{Engine.StartupDirectory}Debug\\SYNC_LOG{PixelFormats.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture)}.TXT", mode: FileOpenMode.Create);
            }
            catch (IOException error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            }
            catch (UnauthorizedAccessException error)
            {
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            }
            WriteTokenLog($"Map Session: {MapName}");
            // An empty list has no local player to log. Under the switch the log names player 0
            // (deviations.md section 31).
            PlayerId? localHuman = Engine.StrategicMap.Players.FirstLocalHuman();
            if (localHuman is not null)
            {
                int playerNumber = PlayerIdExtensions.ToOriginal(localHuman);
                WriteTokenLog($"Local Player: {playerNumber.ToString(CultureInfo.InvariantCulture)}");
                WriteTokenLog($"Local Race: {AbilityRules.TranslateResourceString(Engine, text: GameTables.RaceNamesPluralTexts[Engine.StrategicMap.Players[localHuman].RequiredRace])}");
            }
            TokenEventLogging = true;
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }
    }

    public void StopTokenEventLogging()
    {
        if (!TokenEventLogging)
        {
            return;
        }

        try
        {
            _tokenLog?.Dispose();
        }
        catch (IOException error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
        }
        _tokenLog = null;
        TokenEventLogging = false;
    }

    public void OnExecuteTokenEvent(TokenEvent token)
    {
        // A save that leaves the game changes nothing, and the player does not have the file yet.
        if (token.EngineClass.ClassId != PassTokenTokenEvent.ClassId && token is not SaveGameTokenEvent { IsOutgoing: true })
        {
            SetModified();
        }

        if (TokenEventLogging && TokenManager.TokenExecutor.ExecuteCount == 0)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            WriteTokenLog($"{token.GetType().Name} (P:{TokenManager.TokenExecutor.ActiveTokenControlIndex.ToString(CultureInfo.InvariantCulture)}/T:{token.TokenCounter.ToString(CultureInfo.InvariantCulture)}/S:{DefendersSeed.ToString(CultureInfo.InvariantCulture)}/D:{strategicMap.Day.ToString(CultureInfo.InvariantCulture)}/AIPC:{strategicMap.AIExecutor.ProcessCycles.ToString(CultureInfo.InvariantCulture)}", flush: true);
        }
    }

    public void OnTokenManagerMessage(object sender, string message)
    {
        if (TokenEventLogging)
        {
            WriteTokenLog(message);
        }

        Engine.OutputDebugString(message);
    }

    // Asks the player to ignore the failure. Null says that the player chose to ignore all of them before, and
    // the caller then takes its own default.
    public bool? OnStreamError(string message)
    {
        if (IgnoreStreamErrors)
        {
            return null;
        }

        int answer = (RtlHost.Dialogs ?? throw new InvalidOperationException(message)).Show(new($"{message} Ignore failure?", Caption: "Error", Flags: 0, DefaultResult: DialogNo));
        IgnoreStreamErrors = answer == DialogAll;
        return answer is DialogYes or DialogAll;
    }
}
