using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Engine.Storage;
using Aow.Formats.Mapping;
using Aow.Game.World.Structures;
using Aow.Rtl;

namespace Aow.Game.World.Map;

/// <summary>
/// Moves every place that a map stores to the new numbers of the levels, after a level is gone
/// (deviations.md section 356). The visit reaches the objects that a save reaches. A place on the level
/// that is gone becomes no place, and the log names it.
/// </summary>
internal sealed class LevelMove(GameEngine engine, LevelNumbers numbers) : TranslateVisit(engine)
{
    internal override bool TranslatesText => false;

    internal override (int X, int Y, int Level) Place(EngineObject holder, string member, (int X, int Y, int Level) place)
    {
        if (place.X == -1 || place.Level < 0)
        {
            return place;
        }

        if (numbers.PositionOf(place.Level) is { } position)
        {
            return place with { Level = position };
        }

        HostLog.Warning(RtlHost.Logger, text: string.Create(CultureInfo.InvariantCulture,
            handler: $"{holder.GetType().Name}.{member} is [{place.X}, {place.Y}, {place.Level}], and the map has no such level any more. It is no place now."));
        // A teleport without a destination has the corner, as a new one in the editor of the original does.
        return holder is Teleport ? default : (-1, -1, -1);
    }
}
