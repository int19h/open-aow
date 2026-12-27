namespace Aow.Game.Draw.Images;

internal static class LibraryCatalog
{
    internal static LibraryImageClass? FindLibraryImageClass(int classId)
        => ImageLibraries.LibraryImageClasses.FirstOrDefault(imageClass => imageClass.ClassId == classId);
}
