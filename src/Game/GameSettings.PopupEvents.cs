
namespace Aow.Game;

public sealed partial class GameSettings
{
    public WindowPopupEvents ReadClassicWindowPopupEvents()
    {
        byte image = 0xff;
        Bytes("General", name: "Classic Window Popup Events", buffer: Rtl.Bytes.Of(ref image), byteCount: 1, mode: ReadWriteMode.Read);
        return (WindowPopupEvents)image;
    }

    public void WriteClassicWindowPopupEvents(WindowPopupEvents popupEvents)
    {
        byte image = (byte)popupEvents;
        Bytes("General", name: "Classic Window Popup Events", buffer: Rtl.Bytes.Of(ref image), byteCount: 1, mode: ReadWriteMode.Write);
    }

    public WindowPopupEvents ReadSimultaneousWindowPopupEvents()
    {
        byte image = 0xef;
        Bytes("General", name: "Simultaneous Window Popup Events", buffer: Rtl.Bytes.Of(ref image), byteCount: 1, mode: ReadWriteMode.Read);
        return (WindowPopupEvents)image;
    }

    public void WriteSimultaneousWindowPopupEvents(WindowPopupEvents popupEvents)
    {
        byte image = (byte)popupEvents;
        Bytes("General", name: "Simultaneous Window Popup Events", buffer: Rtl.Bytes.Of(ref image), byteCount: 1, mode: ReadWriteMode.Write);
    }
}
