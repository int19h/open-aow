// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Draw;

using Aow.Game.Draw.Images;

using Aow.Game.Session;

using Aow.Game.World.Map;

using Aow.Game.World.Structures;

using Aow.Rtl;

namespace Aow.Game.World;

// { Interface declaration run owned by P1. }
// race resources, flag library
public class FlagControl : ControlStyleObject
{

    private readonly RaceResourceList _raceResources;

    // PlayerC.PAS:1931
    private const int FlagAnimationFrameCount = 12;

    public CustomImageLibrary? Flags { get; set; }

    // PlayerC.PAS:1909
    private protected FlagControl(ConstructionContext context, CustomNode owner) : base(context, owner)
    {
        // Both creation paths pass the game set: GamePack.Create and a game set child load.
        GamePack gameSet = GetOwner<GamePack>();
        Flags = gameSet.ImageLibraryManager.LinkToImageLibrary(ImageLibraryManagerCategories.Disk, fileName: "Flags.ILB");
        _raceResources = gameSet.RaceResources;

        ControlStyle = ControlStyles.FixedChild;
    }

    // PlayerC.PAS:1927
    public void ShowFlag(int x, int y, int frameOffset, byte flagId, in LockedSurface lockedSurface)
    {
        ImageDraw.Required(Flags, index: 4).Show(x, y, lockedSurface);
        frameOffset = (frameOffset >>> 2) % FlagAnimationFrameCount;
        if ((flagId & PlayerStructure.IndependentFlag) != 0)
        {
            ImageDraw.Required(Flags, index: frameOffset + 22).Show(x - 21, y - 16, lockedSurface);
        }
        else
        {
            ImageDraw.Required(_raceResources.GetRaceResource(flagId & PlayerStructure.FlagRaceMask).ImageLibrary, index: frameOffset + 12).Show(x - 21, y - 16, lockedSurface);
        }
    }

    // PlayerC.PAS:1937
    public void ShowFlag(int x, int y, int frameOffset, byte flagId, in LockedSurface lockedSurface, bool showBase)
    {
        if (showBase)
        {
            ImageDraw.Required(Flags, index: 4).Show(x, y, lockedSurface);
        }

        frameOffset = (frameOffset >>> 2) % FlagAnimationFrameCount;
        if ((flagId & PlayerStructure.IndependentFlag) != 0)
        {
            ImageDraw.Required(Flags, index: frameOffset + 22).Show(x - 21, y - 16, lockedSurface);
        }
        else
        {
            ImageDraw.Required(_raceResources.GetRaceResource(flagId & PlayerStructure.FlagRaceMask).ImageLibrary, index: frameOffset + 12).Show(x - 21, y - 16, lockedSurface);
        }
    }

    // PlayerC.PAS:1947
    public void ShowStructureFlag(int x, int y, int frameOffset, byte flagId, in LockedSurface lockedSurface)
    {
        ImageDraw.Required(Flags, index: flagId >>> 6).Show(x, y, lockedSurface);
        frameOffset = (frameOffset >>> 1) % FlagAnimationFrameCount;
        if ((flagId & PlayerStructure.IndependentFlag) != 0)
        {
            ImageDraw.Required(Flags, index: frameOffset + 10).Show(x - 21, y - 16, lockedSurface);
        }
        else
        {
            ImageDraw.Required(_raceResources.GetRaceResource(flagId & PlayerStructure.FlagRaceMask).ImageLibrary, index: frameOffset).Show(x - 21, y - 16, lockedSurface);
        }
    }

    // PlayerC.PAS:1957
    public void ShowStructureFlag(int x, int y, int frameOffset, byte flagId, in LockedSurface lockedSurface, bool showBase)
    {
        if (showBase)
        {
            ImageDraw.Required(Flags, index: flagId >>> 6).Show(x, y, lockedSurface);
        }

        frameOffset = (frameOffset >>> 1) % FlagAnimationFrameCount;
        if ((flagId & PlayerStructure.IndependentFlag) != 0)
        {
            ImageDraw.Required(Flags, index: frameOffset + 10).Show(x - 21, y - 16, lockedSurface);
        }
        else
        {
            ImageDraw.Required(_raceResources.GetRaceResource(flagId & PlayerStructure.FlagRaceMask).ImageLibrary, index: frameOffset).Show(x - 21, y - 16, lockedSurface);
        }
    }

    // PlayerC.PAS:1909
    public static FlagControl Create(CustomNode? owner)
        => ConstructionContext.Create(owner, static (context, owner) => new FlagControl(context, owner: owner ?? throw new NullReferenceException()));
}
