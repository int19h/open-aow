// Translated from AoWVScroll.pas.
namespace Aow.Game.UI.Controls;

// FHeldPart. The part the mouse button went down on. None is the button up.
// 1 is the decrement button, 2 the track before the tab, 3 the track after the tab,
// 4 the increment button and 5 the tab.
public enum ScrollPart : byte
{
    None = 0,
    DecrementButton = 1,
    TrackBeforeTab = 2,
    TrackAfterTab = 3,
    IncrementButton = 4,
    Tab = 5,
}
