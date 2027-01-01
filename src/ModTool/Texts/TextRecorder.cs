using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>Notes each text that the game looks up, once for each place and map, until it is disposed.</summary>
internal sealed class TextRecorder : IDisposable
{
    private readonly List<AskedText> _texts = [];
    private readonly HashSet<AskedText> _known = [];

    public TextRecorder() => LocalizationRuntime.Recorder = Add;

    public IReadOnlyCollection<AskedText> Texts => _texts;

    /// <summary>The file name of the map that the game reads, or null.</summary>
    public string? Map { get; set; }

    public void Dispose() => LocalizationRuntime.Recorder = null;

    private void Add(string text, TextPlace place)
    {
        AskedText asked = new(text, place, Map: Map);
        if (_known.Add(asked))
        {
            _texts.Add(asked);
        }
    }
}
