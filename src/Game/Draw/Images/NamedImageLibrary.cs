using Aow.Engine.Nodes;

using static Aow.Rtl.DelphiStrings;

namespace Aow.Game.Draw.Images;

/// <summary>
/// The image library that a resource of the game set names. The first reader opens it, and it stays open until the
/// engine ends, so a picture of it is good for as long as anybody can draw it.
/// </summary>
internal sealed class NamedImageLibrary
{
    private CustomImageLibrary? _library;
    private bool _isOpened;

    public string FileName
    {
        get;
        set
        {
            if (value != field)
            {
                field = value;
                _library = null;
                _isOpened = false;
            }
        }
    } = "";

    /// <summary>
    /// The library, from the manager of the engine that <paramref name="resource"/> belongs to. Null when the
    /// resource names none or the file is missing. A missing game file is logged once, also when many resources name it.
    /// </summary>
    public CustomImageLibrary? Open(EngineObject resource)
    {
        if (!_isOpened)
        {
            _library = IsEmpty(FileName)
                ? null
                : resource.GetEngine().GamePack.ImageLibraryManager.LinkToImageLibrary(ImageLibraryManagerCategories.Disk, fileName: FileName);
            _isOpened = true;
        }

        return _library;
    }
}
