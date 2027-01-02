
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.Host;

public interface IDisplayEvents
{
    void MouseDown(MouseButton button, ShiftStates shift, int x, int y) { }

    void MouseUp(MouseButton button, ShiftStates shift, int x, int y) { }

    void MouseMove(ShiftStates shift, int x, int y) { }

    // Positive steps are a roll away from the user. A port addition the original does not have.
    void MouseWheel(int steps, ShiftStates shift, int x, int y) { }

    // The fingers or the wheel moved the map by this many pixels of the image. A port addition the original does not have.
    void Pan(int x, int y) { }

    // What a finger or a wheel moves when it starts to move at this point. A port addition the original does not have.
    FingerDrag DragAt(int x, int y) => default;

    // Watches the place where a gesture of the wheel starts. A port addition the original does not have.
    Func<GesturePlace> WatchPlace(int x, int y) => static () => GesturePlace.Same;

    // A swipe to the side turned the page of the book at this point. A port addition the original does not have.
    void TurnPage(bool isForward, int x, int y) { }

    void DoubleClick() { }

    void KeyDown(VirtualKey key, ShiftStates shift) { }

    void KeyUp(VirtualKey key, ShiftStates shift) { }

    void KeyPress(byte character) { }

    void Resize(int width, int height) { }

    /// <summary>The desktop changed, or the window moved onto another display. Full screen sizes
    /// and the video dialog's full screen list are read from the desktop again.</summary>
    void DesktopChanged() { }

    void FocusChanged(bool active) { }

    /// <summary>The player dropped a file on the window, or opened it with the game in the file manager of the system.</summary>
    void OpenFile(string path) { }

    bool CloseRequested() => true;
}
