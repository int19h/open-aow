// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Combat;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Magic;

// (ID, status, mode, dispel mana, type, player, name, upkeep)
public class GlobalEnchantment(CustomNode? owner) : EngineObject(owner)
{
    public int EnchantmentId { get; set; }

    public bool IsDisposed { get; private set; }

    public GlobalEnchantmentStatuses EnchantmentStatus { get; private set; }
    public GlobalEnchantmentModes EnchantmentMode { get; protected init; } = GlobalEnchantmentModes.TrueGlobal | GlobalEnchantmentModes.Owned;

    public int DispelMana { get; set; }
    public GlobalEnchantmentType EnchantmentType { get; set; }
    public PlayerId? PlayerIndex { get; set; } = PlayerId.Independent;
    public string Name { get; set; } = "";
    public int EnchantmentManaUpkeep { get; set; }

    // Spells.PAS:2520
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        EnchantmentId = persister.Int32("EnchantmentId", value: EnchantmentId);
        EnchantmentType = persister.Enum("EnchantmentType", value: EnchantmentType);
        PlayerIndex = persister.OptionalPlayer(name: "PlayerIndex", value: PlayerIndex, width: IdWidth.UnsignedByte, fallback: 0);
        Name = persister.String("Name", value: Name);
        EnchantmentManaUpkeep = persister.Int32("EnchantmentManaUpkeep", value: EnchantmentManaUpkeep);
        DispelMana = persister.Int32("DispelMana", value: DispelMana);
    }

    // Spells.PAS:2482
    public override void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;
        base.Dispose();
    }

    // Spells.PAS:2503
    public virtual string GetName() => Name;

    // Spells.PAS:2505
    public virtual int GetUpkeep() => EnchantmentManaUpkeep;

    // Spells.PAS:2490
    public virtual MapCoordinate GetLocation() => MapCoordinate.None;

    // Spells.PAS:2488
    public virtual int GetAIUpkeepPriority() => 0;

    // Spells.PAS:2563
    public virtual Verdict CanDeactivate(PlayerId? player) => Verdict.Allow;

    // Spells.PAS:2565
    public virtual bool Deactivate(PlayerId? player)
    {
        EnchantmentStatus &= ~GlobalEnchantmentStatuses.Activated;
        if (EnchantmentMode.Contains(GlobalEnchantmentModes.Owned))
        {
            Owner = null;
        }
        else
        {
            _ = GetEngine().StrategicMap.GlobalMagicControl.Enchantments.RemoveChild(this);
        }

        GetEngine().StrategicMap.GlobalMagicControl.Update();
        if (EnchantmentManaUpkeep != 0)
        {
            GetEngine().StrategicMap.Players.GetPlayers(PlayerIndex).MagicControl.Update();
        }

        return true;
    }

    // Spells.PAS:2536
    public virtual Verdict CanActivate(PlayerId? player)
        => EnchantmentType != GlobalEnchantmentType.None && GetEngine().StrategicMap.GlobalMagicControl.ActiveEnchantments.Contains(EnchantmentType.ToFlag())
            ? new Verdict.Refused(AbilityRules.Format(AbilityRules.TranslateResourceString(GetEngine(), S: GameText.IsAlreadyActiveFormat), arguments: [Name]))
            : Verdict.Allow;

    // Spells.PAS:2550
    public virtual bool Activate(PlayerId? player)
    {
        PlayerIndex = player;
        EnchantmentStatus |= GlobalEnchantmentStatuses.Activated;
        _ = GetEngine().StrategicMap.GlobalMagicControl.ValidateEnchantmentId(this);
        if (EnchantmentMode.Contains(GlobalEnchantmentModes.Owned))
        {
            Owner = GetEngine().StrategicMap.GlobalMagicControl.Enchantments;
        }
        else
        {
            _ = GetEngine().StrategicMap.GlobalMagicControl.Enchantments.AddChild(this);
        }

        GetEngine().StrategicMap.GlobalMagicControl.Update();
        if (EnchantmentManaUpkeep != 0)
        {
            GetEngine().StrategicMap.Players.GetPlayers(PlayerIndex).MagicControl.Update();
        }

        return true;
    }

    // Spells.PAS:2575
    public virtual Verdict CanCast(PlayerId? player) => CanActivate(player);

    // Spells.PAS:2577
    public virtual bool Cast(PlayerId? player)
    {
        bool result;
        if (CanCast(player).IsAllowed)
        {
            result = Activate(player);
            if (result)
            {
                GlobalEnchantmentEventLog log = RefCountedInitialization.Run(
                    () => new GlobalEnchantmentEventLog(null, holder: CreationHolder()),
                    initialize: built =>
                    {
                        built.EnchantmentPlayer = player;
                        built.Player = player;
                        built.Text = AbilityRules.Format(AbilityRules.TranslateResourceString(GetEngine(), S: GameText.CastFormat), arguments: [Name]);
                    });
                RefCountedInitialization.HandOffAndRelease(log, handOff: () => EventLog.DistributeEventLog(log, execute: false));
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // Spells.PAS:2597
    public virtual Verdict CanDispel(PlayerId? player) => CanDeactivate(PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(player)));

    // Spells.PAS:2599
    public virtual bool Dispel(PlayerId? player)
    {
        bool result;
        if (CanDispel(PlayerId.FromOriginal((sbyte)PlayerIdExtensions.ToOriginal(player))).IsAllowed)
        {
            MapCoordinate location = GetLocation();
            for (int playerNumber = 1, last = GetEngine().StrategicMap.Players.GetCount() - 1; playerNumber <= last; playerNumber++)
            {
                if (VisibleForPlayer(PlayerId.FromOriginal((sbyte)playerNumber)))
                {
                    // The initializer below sets it.
                    EventLogbook logbook = null!;
                    GlobalEnchantmentEventLog log = RefCountedInitialization.Run(
                        () => new GlobalEnchantmentEventLog(null, holder: CreationHolder()),
                        initialize: built =>
                        {
                            built.Player = PlayerId.FromOriginal((sbyte)PlayerIdExtensions.ToOriginal(player));
                            built.EnchantmentPlayer = PlayerIndex;
                            built.SetLocation(location);
                            string name = GetName();
                            built.Text = AbilityRules.Format(AbilityRules.TranslateResourceString(GetEngine(), S: s_dispelledFormat), arguments: [name]);
                            logbook = GetEngine().StrategicMap.Players.GetPlayers(playerNumber).EventLogbook;
                        });
                    RefCountedInitialization.HandOffAndRelease(log, handOff: () => logbook.AddEvent(log));
                }
            }

            result = Deactivate(player);
            // Non-owned enchantments are disposed by their host inside Deactivate.
            if (EnchantmentMode.Contains(GlobalEnchantmentModes.Owned) && Owner is null)
            {
                Dispose();
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // Spells.PAS:2626
    public virtual Verdict CanRemove(PlayerId? player)
        => player == PlayerIndex ? CanDeactivate(PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(PlayerIndex))) : new Verdict.Refused();

    // Spells.PAS:2631
    public virtual bool Remove(PlayerId? player)
    {
        bool result;
        if (CanRemove(PlayerId.FromOriginal((sbyte)PlayerIdExtensions.ToOriginal(player))).IsAllowed)
        {
            MapCoordinate location = GetLocation();
            for (int playerNumber = 1, last = GetEngine().StrategicMap.Players.GetCount() - 1; playerNumber <= last; playerNumber++)
            {
                if (VisibleForPlayer(PlayerId.FromOriginal((sbyte)playerNumber)))
                {
                    // The initializer below sets it.
                    EventLogbook logbook = null!;
                    GlobalEnchantmentEventLog log = RefCountedInitialization.Run(
                        () => new GlobalEnchantmentEventLog(null, holder: CreationHolder()),
                        initialize: built =>
                        {
                            built.Player = PlayerIndex;
                            built.EnchantmentPlayer = PlayerIndex;
                            built.SetLocation(location);
                            string name = GetName();
                            built.Text = AbilityRules.Format(AbilityRules.TranslateResourceString(GetEngine(), S: GameText.RemovedFormat), arguments: [name]);
                            logbook = GetEngine().StrategicMap.Players.GetPlayers(playerNumber).EventLogbook;
                        });
                    RefCountedInitialization.HandOffAndRelease(log, handOff: () => logbook.AddEvent(log));
                }
            }

            result = Deactivate(PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(PlayerIndex)));
            // Non-owned enchantments are disposed by their host inside Deactivate.
            if (EnchantmentMode.Contains(GlobalEnchantmentModes.Owned) && Owner is null)
            {
                Dispose();
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // Spells.PAS:2507
    public virtual bool VisibleForPlayer(PlayerId? player)
    {
        if (!EnchantmentMode.Contains(GlobalEnchantmentModes.TrueGlobal) && player != PlayerIndex)
        {
            MapCoordinate location = GetLocation();
            return location.IsPlaced && GetEngine().StrategicMap.VisibleForPlayer(location.X, location.Y, location.MapLevel, player);
        }
        else
        {
            return true;
        }
    }

    // Spells.PAS:2492
    public virtual void CenterToLocation()
    {
        MapCoordinate location = GetLocation();
        if (location.IsPlaced)
        {
            GetEngine().StrategicMap.CenterViewTo(location.X, location.Y, location.MapLevel);
            GetEngine().StrategicMap.PlayCenterAnimation(location.X, location.Y, L: location.MapLevel);
        }
    }

    private static readonly string s_dispelledFormat = "%s dispelled";
}
