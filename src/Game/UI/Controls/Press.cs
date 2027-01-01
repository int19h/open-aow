using Aow.Rtl;

namespace Aow.Game.UI.Controls;

internal static class Press
{
    extension(ShiftStates shift)
    {
        public bool AllowsCommand => !shift.Contains(ShiftStates.Finger) || shift.Contains(ShiftStates.Tap);
    }
}
