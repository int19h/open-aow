// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.Units;

// The original's THeroItems derives from TItemList. The items a hero wears own the equipped
// items as node children and read them through Items. FOwner is the hero.
public sealed partial class HeroItems : ObservableNode, IChildList<Item>, IItemHolder, IChildSlotLimit
{
    public int MaximumSlot => 5;

    /// <summary>The items this hero wears, in their stored order.</summary>
    public ItemCollection Items => new(this);

    Item IOwner<Item>.this[int index] => Items[index];

    // Worn items take items only.
    protected sealed override bool AcceptsChild(EngineObject child) => child is Item;

    int IChildSink<Item>.AddChild(Item child) => AddChild(child);

    // Hero.PAS:388
    public HeroItems(CustomNode? owner) : base(null) => SetOwnerWithoutNotify(owner);

    // Hero.PAS:394
    public override void Dispose()
    {
        SetOwnerWithoutNotify(null);
        base.Dispose();
    }

    // Hero.PAS:400
    public override ControlStyles GetControlStyle() => base.GetControlStyle() | ControlStyles.ArrayMode;

    // Army.PAS:4537, the item list's release of each loaded child.
    public override void MainPersist(IPersister persister)
    {
        base.MainPersist(persister);
        if (persister.Loading)
        {
            for (int i = 0, last = Count - 1; i <= last; i++)
            {
                if (GetChild(i) is Item loaded)
                {
                    loaded.DisposeIfUnheld();
                }
            }
        }
    }

    // Army.PAS:4546
    public override void Clear()
    {
        for (int i = Count - 1; i >= 0; i--)
        {
            if (GetChild(i) is not null)
            {
                EngineObject child = Items[i];
                if (child is not null)
                {
                    if (child.Owner != this)
                    {
                        if (child is Item loose)
                        {
                            loose.DisposeIfUnheld();
                        }

                        DeleteChildAt(i);
                    }
                    else
                    {
                        child.SetOwner(null);
                    }
                }
            }
        }

        base.Clear();
    }

    // Army.PAS:4531
    public override void DestroyAllChildren()
    {
        Clear();
        base.DestroyAllChildren();
    }

    // Hero.PAS:410
    public int Attack
    {
        get
        {
            int result = 0;
            foreach (Item item in Items)
            {
                if (item is not null)
                {
                    result = (result + item.Attack).TruncateToSByte();
                }
            }

            return result;
        }
    }

    // Hero.PAS:421
    public int Defense
    {
        get
        {
            int result = 0;
            foreach (Item item in Items)
            {
                if (item is not null)
                {
                    result = (result + item.Defense).TruncateToSByte();
                }
            }

            return result;
        }
    }

    // Hero.PAS:432
    public int Damage
    {
        get
        {
            int result = 0;
            foreach (Item item in Items)
            {
                if (item is not null)
                {
                    result = (result + item.Damage).TruncateToSByte();
                }
            }

            return result;
        }
    }

    // Hero.PAS:443
    public int Resistance
    {
        get
        {
            int result = 0;
            foreach (Item item in Items)
            {
                if (item is not null)
                {
                    result = (result + item.Resistance).TruncateToSByte();
                }
            }

            return result;
        }
    }

    // Hero.PAS:454
    public MoveTypes MoveTypes => Items.Aggregate(MoveTypes.None, func: static (moveTypes, item) => item is not null ? moveTypes | item.AbilityMoveTypesAll : moveTypes);

    // Hero.PAS:465
    public DamageTypes ImmunityTypes => Items.Aggregate(DamageTypes.None, func: static (immunityTypes, item) => item is not null ? immunityTypes | item.AbilityImmunityTypesAll : immunityTypes);

    // Hero.PAS:476
    public DamageTypes ProtectionTypes => Items.Aggregate(DamageTypes.None, func: static (protectionTypes, item) => item is not null ? protectionTypes | item.AbilityProtectionTypesAll : protectionTypes);

    /// <summary>The abilities of all worn items, in the order of the catalog. An item can change hands at any time, so nothing keeps this set.</summary>
    public AbilitySet Abilities
        => Items.Where(static item => item is not null).Aggregate(AbilitySet.Empty, func: static (abilities, item) => abilities.Union(item.OwnAbilities));

    // Hero.PAS:498
    public AbilityOwner? GetSuperlativeEnabledAbilityOwner(AbilityId abilityId)
    {
        AbilityOwner? result = null;
        for (int i = 0, last = Items.Count - 1; i <= last; i++)
        {
            Item? item = Items[i];
            if (item is not null && item.GetOwnAbilityEnabled(abilityId))
            {
                if (result is null || item.GetOwnAbilityLevel(abilityId) > result.GetOwnAbilityLevel(abilityId))
                {
                    result = item;
                }
            }
        }

        return result;
    }

    // Hero.PAS:511
    public AbilityOwner? GetSuperlativeAbilityOwner(AbilityId abilityId)
    {
        AbilityOwner? result = null;
        for (int i = 0, last = Items.Count - 1; i <= last; i++)
        {
            Item? item = Items[i];
            if (item is not null && item.HasOwnAbility(abilityId))
            {
                if (result is null || item.GetOwnAbilityLevel(abilityId) > result.GetOwnAbilityLevel(abilityId))
                {
                    result = item;
                }
            }
        }

        return result;
    }

    // Hero.PAS:524
    public bool GetAbilityEnabled(AbilityId abilityId)
    {
        bool result = Items.Any(item => item is not null && item.GetOwnAbilityEnabled(abilityId));
        return result;
    }

    // Hero.PAS:537
    public bool HasAbility(AbilityId abilityId)
    {
        bool result = Items.Any(item => item is not null && item.HasOwnAbility(abilityId));
        return result;
    }

    // Hero.PAS:550
    public Item? GetPositionItem(HeroItemPosition position)
    {
        int index = ((int)position) & 0b0111_1111;
        return index < Items.Count ? Items[index] : null;
    }

    // Hero.PAS:558
    public ItemType GetPositionItemType(HeroItemPosition position) => PositionItemTypes[(int)position];

    // Hero.PAS:564
    public HeroItemPosition GetItemTypePosition(ItemType itemType) => ItemTypePositions[(int)itemType];

    // Hero.PAS:571
    public bool CanPlaceItem(Item? item, HeroItemPosition position) => item is not null && (int)position < (int)HeroItemPosition.InventorySlot1 && GetPositionItem(position) is null && GetPositionItemType(position) == item.ItemType;

    // Hero.PAS:577
    public bool PlaceItem(Item? item, HeroItemPosition position)
    {
        if (CanPlaceItem(item, position))
        {
            // CanPlaceItem refuses null.
            item!.SetArrayOwner(this, index: (int)position);
            return true;
        }
        else
        {
            return false;
        }
    }

    private static ReadOnlySpan<ItemType> PositionItemTypes => [
        ItemType.Attack,
        ItemType.Head,
        ItemType.Defense,
        ItemType.Ring,
        ItemType.Torso,
        ItemType.Ring
    ];

    private static ReadOnlySpan<HeroItemPosition> ItemTypePositions => [
        HeroItemPosition.HeadSlot,
        HeroItemPosition.TorsoSlot,
        HeroItemPosition.AttackSlot,
        HeroItemPosition.DefenseSlot,
        HeroItemPosition.LeftRingSlot,
        HeroItemPosition.None,
        HeroItemPosition.None
    ];

    Item IReadOnlyList<Item>.this[int index] => Items[index];
}
