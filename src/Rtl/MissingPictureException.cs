namespace Aow.Rtl;

/// <summary>A draw asked for a picture the library does not have.</summary>
public sealed class MissingPictureException(string message, string libraryFile) : InvalidOperationException(message)
{
    /// <summary>The library file. Empty when the draw had no file name.</summary>
    public string LibraryFile { get; } = libraryFile;
}
