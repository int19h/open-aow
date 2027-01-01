namespace Aow.Rtl.Host;

/// <summary>The name for the copy of a file of the player that the game read and refused.</summary>
public static class RefusedFile
{
    private const string Suffix = ".rejected";

    /// <summary>
    /// The first of name.rejected, name.rejected-2 and so on that is free or has the same bytes already. A name that
    /// cannot be read counts as another copy. Returns whether the bytes are there.
    /// </summary>
    public static (string Name, bool HasCopy) CopyName(string fileName, byte[] bytes, Func<string, NamePresence> presenceOf, Func<string, byte[]> readAll)
    {
        for (int copy = 1; ; copy++)
        {
            string name = copy == 1 ? fileName + Suffix : FormattableString.Invariant($"{fileName}{Suffix}-{copy}");
            if (presenceOf(name) == NamePresence.Free)
            {
                return (name, HasCopy: false);
            }

            try
            {
                if (readAll(name).AsSpan().SequenceEqual(bytes))
                {
                    return (name, HasCopy: true);
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The next name.
            }
        }
    }
}
