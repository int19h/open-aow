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

public sealed class IvBinaryDictionary : IvDictionary { }
