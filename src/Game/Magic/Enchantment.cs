// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Formats.Tree;

using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Magic;

// (ID, source, upkeep, signed dispel resistance)
public class Enchantment(CustomNode? owner) : EngineObject(owner)
{
    public int EnchantmentId { get; set; }

    /// <summary>The <see cref="Source"/> of an enchantment that no player holds.</summary>
    public const int NoSource = -1;

    /// <summary>The <see cref="Source"/> of an enchantment that comes from a mastery (Life, Fire or Earth).</summary>
    public const int MasterySource = -2;

    // The number of the player that holds the enchantment, or one of the two numbers above.
    public int Source { get; set; } = NoSource;
    public int Upkeep { get; set; } = 1;
    public int DispelResistance { get; set; } = 10;

    // Spells.PAS:1726
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        DispelResistance = persister.UnsignedByte(name: "DispelResistance", value: DispelResistance);
        Source = persister.UnsignedByte(name: "Source", value: Source);
        Upkeep = persister.Int32("Upkeep", value: Upkeep);
        EnchantmentId = persister.Int32("EnchantmentId", value: EnchantmentId);
    }

    // Spells.PAS:1700
    public virtual string GetName() => AbilityRules.TranslateResourceString(GetEngine(), text: GameText.UndefinedText);

    // Spells.PAS:1702
    public virtual string GetBinding() => AbilityRules.TranslateResourceString(GetEngine(), text: GameText.NoneText);

    // Spells.PAS:1734
    public virtual void SetUpkeep(int value)
    {
        if (value != Upkeep)
        {
            Upkeep = value;
            if (Source > NoSource)
            {
                GetEngine().StrategicMap.Players.GetPlayers(Source).MagicControl.Update();
            }
        }
    }

    // Spells.PAS:1742
    public virtual void SetSource(PlayerId? player) => ChangeSource(PlayerIdExtensions.ToOriginal(player));

    /// <summary>Gives the enchantment to a mastery, so no player pays for it.</summary>
    internal void SetMasterySource() => ChangeSource(MasterySource);

    private void ChangeSource(int source)
    {
        if (source != Source)
        {
            if (Source > NoSource)
            {
                _ = GetEngine().StrategicMap.Players.GetPlayers(Source).MagicControl.UnregisterEnchantment(this);
            }

            Source = source;
            if (Source > NoSource)
            {
                _ = GetEngine().StrategicMap.Players.GetPlayers(Source).MagicControl.RegisterEnchantment(this);
            }
        }
    }

    // Spells.PAS:1759
    public virtual int AIUpkeepPriority => 0;

    // Spells.PAS:1704
    public virtual MapCoordinate GetLocation() => MapCoordinate.None;

    // Spells.PAS:1706
    public virtual bool CenterToLocation()
    {
        MapCoordinate location = GetLocation();
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        if (location.IsPlaced)
        {
            StrategicMap strategicMap = GetEngine().StrategicMap;
            if (strategicMap.Visible(x, y, mapLevel, radius: 0))
            {
                strategicMap.CenterViewTo(x, y, mapLevel);
                GetEngine().StrategicMap.PlayCenterAnimation(x, y, mapLevel);
            }
            else
            {
                string binding = GetBinding();
                string format = AbilityRules.Format(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.IsOutOfSightFormat), arguments: [binding]);
                GetEngine().StrategicMap.ShowMessage(format);
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:1751
    public virtual bool Dispel() => false;

    // Spells.PAS:1724
    public virtual void Select() => CenterToLocation();

    // Spells.PAS:1753
    public int DispelChance(int mana)
    {
        int result = mana - (DispelResistance * 10) + 50;
        if (result < 10)
        {
            result = 10;
        }

        return result > 90 ? 90 : result;
    }
}
