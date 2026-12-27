
using Aow.Game.Combat;

using Aow.Game.World.Movement;

namespace Aow.Game.World.Map;

public sealed partial class StrategicMap
{
    // Commits each completed field into info through the pure value Fold. The legacy try/finally
    // also wrote a mid-field partial sum on a throw, and no caller catches around this method.
    public BattleFieldInfo RetrieveBattleFieldInfo(int x, int y, int mapLevel, int radius, BattleFieldInfo info)
    {
        MapLevel level = MapContainer.GetMapLevel(mapLevel);
        HexNumberWalkData walk = new(x, y, radius: 0);
        while (walk.Radius <= radius)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                BattleFieldStrength fieldStrength = level.GetField(walk.X, walk.Y).GetBattleFieldStrength(in info);
                info.FriendlyStrength = Math.Max(info.FriendlyStrength, info.FriendlyStrength + fieldStrength.FriendlyStrength);
                info.Strength = Math.Max(info.Strength, info.Strength + fieldStrength.Strength);
            }

            walk.Advance();
        }
        return info;
    }
}
