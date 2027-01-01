// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Engine.Storage;
using Aow.Formats.Tree;
using Aow.Game.Catalog;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;

namespace Aow.Game.Units;

// Race. HeroType. Name. Alignment. Hidden. base statistics. Abilities. FaceIndex
public class HeroResource : TroopResource, IStableOrdered<CatalogKey>, ICatalogText
{
    public new const int ClassId = 131_633;

    // Hero.PAS:2308
    public HeroResource(CustomNode? owner) : base(owner)
    {
        Abilities = new HeroResourceAbilityOwner(null) { Holder = CreationHolder() };
        Attack = 3;
        Defense = 3;
        Damage = 3;
        Hits = 5;
        Moves = 28;
        Resistance = 2;
    }

    public string Name { get; set; } = "";

    string? ICatalogText.TextEntry => Owner is HeroResourceList catalog && CatalogMaps.Heroes.NameOf(catalog.FindChildIndex(this)) is { } name ? $"heroes.{name}" : null;

    public CatalogKey StableKey => Owner is HeroResourceList catalog
        ? catalog.KeyOf(this)
        : throw new InvalidOperationException("A hero resource must have its place in the hero catalog before its key is read.");

    // Null in a hero that belongs to no race. A new object starts with race 0, as in the original.
    public int? Race { get; private set; } = 0;
    public HeroType HeroType { get; set; }
    public Alignment Alignment { get; private set; }
    public bool Hidden { get; private set; }
    public int Attack { get; private set; }
    public int Defense { get; private set; }
    public int Damage { get; private set; }
    public int Hits { get; private set; }
    public int Moves { get; private set; }
    public int Resistance { get; private set; }

    public AbilityOwner Abilities { get; }

    public int FaceIndex { get; private set; }

    // Hero.PAS:2341
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Name = persister.String("Name", value: Name);
        Race = RaceNumber.FromOriginal(persister.UnsignedByte(name: "Race", value: RaceNumber.ToOriginal(Race)));
        HeroType = persister.Enum("HeroType", value: HeroType);
        Alignment = persister.Enum("Alignment", value: Alignment);
        if (Alignment > Alignment.Unaligned)
        {
            Alignment = Alignment.Neutral;
        }

        Hidden = persister.Boolean("Hidden", value: Hidden);
        Attack = persister.UnsignedByte(name: "Attack", value: Attack);
        Defense = persister.UnsignedByte(name: "Defense", value: Defense);
        Damage = persister.UnsignedByte(name: "Damage", value: Damage);
        Hits = persister.UnsignedByte(name: "Hits", value: Hits);
        Moves = persister.UnsignedByte(name: "Moves", value: Moves);
        Resistance = persister.UnsignedByte(name: "Resistance", value: Resistance);
        persister.Object("Abilities", persistable: Abilities);
        FaceIndex = persister.Int32("FaceIndex", value: FaceIndex);
    }

    // Hero.PAS:2326
    public override int ResourceUserClassId() => Hero.ClassId;

    // Hero.PAS:2332
    public int UsedSkillPoints()
    {
        int result = (Attack * Hero.BasicStatPointCost) + (Defense * Hero.BasicStatPointCost) + (Damage * Hero.DamagePointCost) + (Resistance * Hero.BasicStatPointCost) + (Hits * Hero.BasicStatPointCost) + (Moves * Hero.MoveStatPointCost);
        foreach (Ability ability in Abilities.OwnAbilities)
        {
            result += ability.GetSkillPoints(Abilities);
        }

        return result;
    }
}
