// Translated from NetworkE.pas.

namespace Aow.Game.Net;

public enum ExecuteResult : byte
{
    Retry = 0,
    Done = 1,
    DoneHalt = 2
}

/// <summary>What the result of a token means for the queue.</summary>
internal static class ExecuteResultStates
{
    extension(ExecuteResult result)
    {
        /// <summary>
        /// The token has finished and leaves the queue. Halt only keeps the tokens behind it from running in the same
        /// pass. Retry runs the token again.
        /// </summary>
        public bool IsFinished => result is ExecuteResult.Done or ExecuteResult.DoneHalt;
    }
}
