// Translated from EventLog.pas.
namespace Aow.Game.Events;

/// <summary>A set of <see cref="ExecuteTrigger"/> values: bit n is the member of ordinal n, as in the stored Delphi set.</summary>
[Flags, FlagsOf(typeof(ExecuteTrigger))]
public enum ExecuteTriggers : byte
{
    None = 0,
    Event = 1 << 0,
    User = 1 << 1,
    NewTurn = 1 << 2,
}

/// <summary>The conversions between a single <see cref="ExecuteTrigger"/> and its flag in <see cref="ExecuteTriggers"/>.</summary>
public static class ExecuteTriggerConversions
{
    extension(ExecuteTrigger trigger)
    {
        /// <summary>The flag of the trigger. A value outside the members' ordinals has no flag, as it is in no Delphi set.</summary>
        public ExecuteTriggers ToFlag() => trigger is >= ExecuteTrigger.Event and <= ExecuteTrigger.NewTurn ? (ExecuteTriggers)(1U << (int)trigger) : ExecuteTriggers.None;
    }
}
