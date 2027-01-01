// Translated from aowIntGfxMod.pas.
using Aow.Game.Draw.Images;
using Aow.Game.Magic;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class UIGraphics : DataModule
{
    public UIGraphics() : base(null)
    { }

    // InitializeComponent sets every layout member before the module runs.
    public InterfaceImageLibrary GenericTextures { get; private set; } = null!;
    public InterfaceImageLibrary GenericFrames { get; private set; } = null!;
    public InterfaceImageLibrary CelticDecorations { get; private set; } = null!;
    public InterfaceImageLibrary Cursors { get; private set; } = null!;
    public InterfaceImageLibrary ScannerTiles { get; private set; } = null!;
    public InterfaceImageLibrary ScannerFog { get; private set; } = null!;
    public InterfaceImageLibrary ScannerHighlights { get; private set; } = null!;
    public InterfaceImageLibrary UnitBackgrounds { get; private set; } = null!;
    public InterfaceImageLibrary FastBattleWindow { get; private set; } = null!;
    public InterfaceImageLibrary Menus { get; private set; } = null!;
    public InterfaceImageLibrary DragonMenu { get; private set; } = null!;
    public InterfaceImageLibrary ScannerWindow { get; private set; } = null!;
    public InterfaceImageLibrary GenericIcons { get; private set; } = null!;
    public InterfaceImageLibrary UnitWindow { get; private set; } = null!;
    public InterfaceImageLibrary UnitIcons { get; private set; } = null!;
    public InterfaceImageLibrary TurnButton { get; private set; } = null!;
    public InterfaceImageLibrary TaskBar { get; private set; } = null!;
    public InterfaceImageLibrary BookLeftPage { get; private set; } = null!;
    public InterfaceImageLibrary BookRightPage { get; private set; } = null!;
    public InterfaceImageLibrary FactionWindow { get; private set; } = null!;
    public InterfaceImageLibrary RelationWindow { get; private set; } = null!;
    public InterfaceImageLibrary WorldMap { get; private set; } = null!;
    public InterfaceImageLibrary BookWindow { get; private set; } = null!;
    public InterfaceImageLibrary TitleScreen { get; private set; } = null!;
    public InterfaceImageLibrary Shields { get; private set; } = null!;

    /// <summary>The ShieldsM.ILB index of race 0 for the image controls that add a race number.
    /// The fast-battle shields use the race number itself, and that is a different cell of the same file.</summary>
    internal const int RaceShieldPictureBase = 13;

    /// <summary>The up cell of a sphere button. The down cell is the next index.
    /// The lit cell is <see cref="SphereButtonLitOffset"/> past the up cell.
    /// AoWWinMan.pas:95 and AoWLeaderSetup.pas:877 use the same cells.
    /// <see cref="SphereButton"/> picks the cell for a sphere.</summary>
    internal const int LifeSphereButton = 27;
    internal const int DeathSphereButton = 30;
    internal const int EarthSphereButton = 33;
    internal const int AirSphereButton = 36;
    internal const int WaterSphereButton = 39;
    internal const int FireSphereButton = 42;

    /// <summary>The lit cell of a sphere button, past its up cell.</summary>
    internal const int SphereButtonLitOffset = 2;

    /// <summary>The up cell of the button of a sphere. Cosmos, Secret and None have no button.</summary>
    internal static int? SphereButton(MagicSphere sphere) => sphere switch
    {
        MagicSphere.Life => LifeSphereButton,
        MagicSphere.Death => DeathSphereButton,
        MagicSphere.Earth => EarthSphereButton,
        MagicSphere.Air => AirSphereButton,
        MagicSphere.Water => WaterSphereButton,
        MagicSphere.Fire => FireSphereButton,
        MagicSphere.Cosmos or MagicSphere.Secret or MagicSphere.None or _ => null,
    };

    /// <summary>Gives a button the three cells of a sphere. A sphere without a button leaves the cells that it has.</summary>
    internal static void ShowSphere(Button button, MagicSphere sphere)
    {
        if (SphereButton(sphere) is { } up)
        {
            ShowUpPicture(button, up: up);
        }
    }

    /// <summary>Gives a button three cells in a row: up, down and lit.</summary>
    internal static void ShowUpPicture(Button button, int up)
    {
        button.ImageLibraryIndexDown = up + 1;
        button.ImageLibraryIndexLit = up + SphereButtonLitOffset;
        button.ImageLibraryIndexUp = up;
    }

    /// <summary>
    /// The PlayerIcons cell of a player type: the human, then the computer players by strength. The independents and
    /// an open seat have no icon.
    /// </summary>
    internal static int? PlayerTypeIcon(PlayerType playerType) => playerType switch
    {
        PlayerType.Human => 0,
        PlayerType.Cpu1 => 1,
        PlayerType.Cpu2 => 2,
        PlayerType.Cpu3 => 3,
        PlayerType.Cpu4 => 4,
        PlayerType.Cpu5 => 5,
        PlayerType.Independent or PlayerType.Free or _ => null,
    };

    /// <summary>The UnitBGs cell drawn over a unit the dialog is not offering. Alignments occupy 0 through 6.</summary>
    internal const int InactiveUnitBackground = 7;

    /// <summary>The clear slot of the city window sheet. A researched production and a transfer candidate use it.</summary>
    internal const int CitySlotPicture = 4;

    /// <summary>The shaded slot of the city window sheet. An unresearched production and a selected transfer candidate use it.</summary>
    internal const int CitySlotShadePicture = 5;

    /// <summary>The CityWindow cell of the slot that razes a city or a place.</summary>
    internal const int RazePicture = 46;

    /// <summary>A unit in a slot of the city window sheet starts this far left of the slot, so that it stands in the middle.</summary>
    internal const int CitySlotUnitShift = 4;

    /// <summary>The empty production cell of the city window sheet.</summary>
    internal const int EmptyProductionPicture = 62;

    /// <summary>The alpha of the shade drawn over a production that is not researched.</summary>
    internal const int UnresearchedProductionOpacity = 45;

    /// <summary>The FactionWindow and character-generation cell of the Keepers. The Cult of Storms is the next cell.</summary>
    internal const int FactionTextureBase = 10;

    /// <summary>The shield control's picture of race 0. <see cref="RaceShieldPictureBase"/> is a different cell of ShieldsM.ILB.</summary>
    internal const int ShieldListRaceBase = 26;

    /// <summary>The relation-icon cell of Hostile. Wary, Neutral, Polite and Friendly are the next cells.</summary>
    internal const int RelationIconBase = 11;

    /// <summary>The cell of the RelationWindow sheet that frames the face of race 0. The other races are the next cells.</summary>
    internal const int RaceFrameBase = 16;

    /// <summary>The alignment scale of the RelationWindow sheet, with a ring on the alignment that the name gives.</summary>
    internal const int PureGoodAlignmentIcon = 31;
    internal const int GoodAlignmentIcon = 32;
    internal const int NeutralAlignmentIcon = 33;
    internal const int EvilAlignmentIcon = 34;
    internal const int PureEvilAlignmentIcon = 35;

    /// <summary>The size at which a large frame shows the face of a leader or a hero.</summary>
    internal const int FaceWidth = 103;
    internal const int FaceHeight = 128;

    /// <summary>The frame with the wings at the foot of the hero windows ends this far above the lower edge of the window.</summary>
    internal const int WingedFrameEmptyRows = 34;

    /// <summary>The cast-image cell the spell lists draw as the spell picture.</summary>
    internal const int SpellCastIcon = 10;

    /// <summary>The city and production windows list at least this many queue lines. Empty lines fill the rest.</summary>
    internal const int MinimumShownQueueLines = 5;

    public InterfaceImageLibrary ProductionWindow { get; private set; } = null!;
    public InterfaceImageLibrary MiscArt { get; private set; } = null!;
    public InterfaceImageLibrary Units { get; private set; } = null!;
    public InterfaceImageLibrary SoundWindow { get; private set; } = null!;
    public InterfaceImageLibrary TitleIcons { get; private set; } = null!;
    public InterfaceImageLibrary MoveIcons { get; private set; } = null!;
    public InterfaceImageLibrary ListIcons { get; private set; } = null!;
    public InterfaceImageLibrary EventIcons { get; private set; } = null!;
    public InterfaceImageLibrary ProductionIcons { get; private set; } = null!;
    public InterfaceImageLibrary GenericButtons { get; private set; } = null!;
    public InterfaceImageLibrary GenericEdits { get; private set; } = null!;
    public InterfaceImageLibrary GenericScrollBars { get; private set; } = null!;
    public InterfaceImageLibrary VictoryFrames { get; private set; } = null!;
    public InterfaceImageLibrary EndScene { get; private set; } = null!;
    public InterfaceImageLibrary PyreFrames { get; private set; } = null!;
    public InterfaceImageLibrary CityWindow { get; private set; } = null!;
    public InterfaceImageLibrary CampaignTransfer { get; private set; } = null!;
    public ImageLibrary ScannerObjects { get; private set; } = null!;
    public InterfaceImageLibrary PlayerIcons { get; private set; } = null!;
}
