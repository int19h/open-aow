// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Audio;

// inherited Songs, SongNames
public sealed class StartupSongList : SongList
{
    // AoWHSMap.PAS:1215
    public StartupSongList(CustomNode? owner) : base(owner) => Songs.OnChange = OriginalSongsChanged;

    // Stands behind the name of a song whose file did not open. Its text is no mark, because a song can have it as its title.
    private static readonly object s_missing = new();

    /// <summary>The songs whose file opened, in the order of <see cref="SongList.Songs"/>.</summary>
    public IReadOnlyList<string> PlayableSongs
        => [.. Enumerable.Range(0, count: Songs.Count).Where(index => SongNames.Objects[index] != s_missing).Select(index => Songs[index])];

    // AoWHSMap.PAS:1221
    public void OriginalSongsChanged(object sender)
    {
        SongNames.Clear();
        for (int i = Songs.Count - 1; i >= 0; i--)
        {
            string name;
            object? mark = null;
            try
            {
                name = AudioPlayback.GetSongName(Songs[i]);
            }
            catch
            {
                NoteDroppedSong(Songs[i]);
                name = AbilityRules.TranslateResourceString(Engine, text: GameText.FileNotFoundText);
                mark = s_missing;
            }

            SongNames.InsertObject(0, value: name, item: mark);
        }
    }
}
