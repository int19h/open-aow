namespace Aow.Rtl.Localize;

public partial class IvDictionary
{
    private const string RulesDomain = "Release";

    public void Open() => OpenDictionary();
    public void Close() => Reader.Close();

    public string Translate(string source)
        => LocalizationRuntime.Catalog(Reader.Language).Translate(source, place: new(Domain), dictionary: Reader);

    /// <summary>Translates a text of the rules. Only the domain of the rules names its entries.</summary>
    public string TranslateEntry(string source, string entry, string member)
        => Domain == RulesDomain
            ? LocalizationRuntime.Catalog(Reader.Language).Translate(source, place: new(Domain, Component: member, Entry: entry), dictionary: Reader)
            : Translate(source);
}
