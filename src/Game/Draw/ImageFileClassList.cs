// Translated from GFXE.pas.
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Draw;

public sealed class ImageFileClassList
{
    private readonly List<ImageFileClass> _items = [];

    public void Add(ImageFileClass imageClass) => _items.Add(imageClass);

    public ImageFileClass? FindClass(string extension)
    {
        if (!IsEmpty(extension) && extension[0] == 46)
        {
            extension = Copy(extension, index: 2, count: extension.Length - 1);
        }

        return _items.FirstOrDefault(imageClass => CompareText(imageClass.Extension, b: extension) == 0);
    }
}
