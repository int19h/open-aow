namespace Aow.Rtl;

/// <summary>A draw asked for a picture the library does not have.</summary>
public sealed class MissingPictureException(string message, bool noted) : InvalidOperationException(message)
{
    /// <summary>True when the library had already failed to read.</summary>
    public bool Noted { get; } = noted;
}
