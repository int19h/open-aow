namespace Aow.Rtl.Localize;

public class IvTranslator(Component? owner = null) : IvCustomTranslator(owner)
{
}

public partial class IvDictionary : Component
{
    private string Domain { get; set; } = "";

    public string FileName
    {
        get;
        set
        {
            field = value;
            Domain = Path.GetFileNameWithoutExtension(DelphiPaths.ExtractFileName(value));
        }
    } = "";

    public int Language { get; private set; }

    public void SetLanguage(int language) => SelectLanguage(language);
    public void SetDictionaryName(string name) => NameDictionary(name);
}

public sealed class IvBinaryDictionary : IvDictionary
{
    /// <summary>
    /// Gives an open dictionary. One that is not open translates from the files of a language only and gives no error, so code
    /// that reads a file takes it from here. A missing file gives an empty dictionary, and a damaged one throws.
    /// </summary>
    public static IvBinaryDictionary OpenFile(string fileName, int language)
    {
        IvBinaryDictionary dictionary = new() { FileName = fileName };
        dictionary.SetLanguage(language);
        dictionary.Open();
        return dictionary;
    }
}
