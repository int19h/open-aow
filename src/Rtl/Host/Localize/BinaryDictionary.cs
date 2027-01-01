namespace Aow.Rtl.Localize;

public partial class IvDictionary
{
    public void Open() => OpenDictionary();
    public void Close() => Reader.Close();

    public string Translate(string source)
        => LocalizationRuntime.Catalog(Reader.Language).Translate(source, place: new(Domain), dictionary: Reader);
}
