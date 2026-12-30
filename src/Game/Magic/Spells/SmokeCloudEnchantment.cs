// Translated from SmokeCloud.pas.
using Aow.Engine.Nodes;
using Aow.Game.Session;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Magic.Spells;

// Cloud
public class SmokeCloudEnchantment : GlobalEnchantment
{
    // SmokeCloud.pas:129. The cloud is visible inside this radius.
    private const int CloudRadius = 3;

    // SmokeCloud.pas:99
    public new const int ClassId = 135_748;

    // The cloud sets itself in the enchantment that it creates.
    public SmokeCloud Cloud { get; init; } = null!;

    // SmokeCloud.pas:91
    public SmokeCloudEnchantment(CustomNode? owner) : base(owner)
    {
        EnchantmentMode = (GlobalEnchantmentModes)(ulong)((Options)(ulong)EnchantmentMode & ~(Options.Bit0 | Options.Bit1));
        DispelMana = 25;
    }

    // SmokeCloud.pas:102
    public override string GetName() => Engine.GamePack.SpellControl[SpellId.SmokeCloud].SpellName;

    // SmokeCloud.pas:156
    public override bool VisibleForPlayer(PlayerId? player)
    {
        bool result = PlayerIndex == player;
        int hexY = Cloud.HexY;
        int hexX = Cloud.HexX;
        HexNumberWalkData walk = new(hexX, hexY, radius: 0);
        while (!result && walk.Radius <= CloudRadius)
        {
            result = Engine.StrategicMap.VisibleForPlayer(walk.X, walk.Y, Cloud.HexLevel, player);
            walk.Advance();
        }

        return result;
    }

    // The unused fourth byte in the original register result has no defined value.
    public override MapCoordinate GetLocation() => new() { X = Cloud.HexX, Y = Cloud.HexY, MapLevel = Cloud.HexLevel };

    public override bool Deactivate(PlayerId? player)
    {
        if (!EnchantmentStatus.Contains(GlobalEnchantmentStatuses.Activated))
        {
            return false;
        }

        bool result = base.Deactivate(player);
        if (Cloud.Status.Contains(MapObjectStatuses.Activated))
        {
            Cloud.Dispose();
        }

        return result;
    }

    [Flags]
    public enum Options : byte
    {
        None = 0,
        Bit0 = 1 << 0,
        Bit1 = 1 << 1,
        Bit2 = 1 << 2,
        Bit3 = 1 << 3,
        Bit4 = 1 << 4,
        Bit5 = 1 << 5,
        Bit6 = 1 << 6,
        Bit7 = 1 << 7,
    }
}
