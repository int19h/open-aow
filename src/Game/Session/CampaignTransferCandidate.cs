using Aow.Game.Magic.Abilities;

namespace Aow.Game.Session;

/// <summary>
/// One hero, item, or unit that a campaign can carry to the next map. The case is the kind.
/// The price is the transfer points of the object. The state is selected when that object
/// is already in the transfer.
/// </summary>
internal abstract record CampaignTransferCandidate
{
    private CampaignTransferCandidate(int price, int index, CampaignTransferState state)
    {
        Price = price;
        Index = index;
        State = state;
    }

    // GetHashCode throws so a hash of this record cannot take an identity hash of its Type
    // through EqualityContract on the game thread (issue 417). Equals stays.
    public override int GetHashCode()
        => throw new NotSupportedException("CampaignTransferCandidate does not support identity hashing on the game thread (issue 417).");

    public int Price { get; }

    public int Index { get; }

    public CampaignTransferState State { get; }

    public sealed record HeroChoice : CampaignTransferCandidate
    {
        public HeroChoice(Hero hero, int price, int index, CampaignTransferState state)
            : base(price, index, state)
            => Hero = hero;

        public Hero Hero { get; }
    }

    public sealed record ItemChoice : CampaignTransferCandidate
    {
        public ItemChoice(Item item, int price, int index, CampaignTransferState state)
            : base(price, index, state)
            => Item = item;

        public Item Item { get; }
    }

    public sealed record UnitChoice : CampaignTransferCandidate
    {
        public UnitChoice(Troop unit, int price, int index, CampaignTransferState state)
            : base(price, index, state)
            => Unit = unit;

        public Troop Unit { get; }
    }
}

/// <summary>Whether a transfer candidate is still available or already chosen.</summary>
internal enum CampaignTransferState
{
    Available = 0,
    Selected = 1,
}
