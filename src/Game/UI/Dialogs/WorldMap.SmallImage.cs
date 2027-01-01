using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// The campaign map on an image lower than 480 rows, and the choice of a destination with a finger on an image of
// any size (issue 778).
public sealed partial class WorldMap
{
    private const int MapWidth = WindowManager.FullImageWidth;
    private const int MapHeight = WindowManager.FullImageHeight;

    // The rows of the map picture above a small image. The label "Select a Destination" is the first thing below them.
    private const int SmallMapCut = 56;

    // The top of that label, and the last row of the description of a destination on a full image.
    private const int SelectLabelTop = 60;
    private const int DescriptionBottom = 460;

    // The buttons of a small image stand in one row at the lower right.
    private const int SmallButtonRight = 8;
    private const int SmallButtonBottom = 8;
    private const int SmallButtonGap = 4;

    // The portraits of a small image. The picture of the info panel is dark down to the strip at its lower end. The
    // word "Allies" stands at the end of the dark part, and the portraits of the allies stand on the strip.
    private const int InfoStripTop = 378;
    private const int SmallPortraitGap = 2;
    private const int SmallPortraitBottom = 4;
    private const int SmallLeaderLeft = 8;
    private const int SmallLeaderWidth = 52;
    private const int SmallLeaderHeight = 64;
    private const int SmallAllyLeft = 68;
    private const int SmallAllyGap = 4;
    private const int SmallAllyWidth = 36;
    private const int SmallAllyHeight = 44;
    private const int LowestAllyHeight = 30;
    private const int SmallAlliesLabelHeight = 14;

    // This label is bound to the lower edge of the info panel, and it belongs to a place of the map.
    private const int AzracLabelTop = 364;

    // The red ring of the map library. It stands around the place that a finger has marked.
    private const int MarkPicture = 4;

    // The rows of the map that lie above the image now. The map picture, the places, the pawns with their paths and
    // the presses on them all follow this one number.
    private int _mapCut;

    // The place that the first tap of a finger marked. The second tap goes there.
    private int? _markedPath;
    private bool _isPathTapped;
    private bool _isPawnTapped;

    // The description takes the place of the label "Select a Destination", which is hidden for that time.
    private bool _hidesSelectLabel;

    private Image[] PlaceImages => [Path1Image, Path2Image, Path3Image];

    private bool IsDescriptionAtTop => UI.General.Manager.IsSmallImage || General.IsTouch;

    private void FollowSmallImages()
    {
        WorldPanel.SmallLayout = ArrangeSmallMap;
        WorldPanel.LayoutSwitched += (_, _) => MoveMap();
        WorldPanel.MousePressed += (_, e) => EndTap(e.Shift);
        Image[] places = PlaceImages;
        for (int i = 0; i < places.Length; i++)
        {
            int index = i;
            places[i].Drawn += (_, e) => DrawMark(places[index], index: index, e.Surface);
        }
    }

    private int ImageCut => UI.General.Manager.IsSmallImage ? Math.Min(SmallMapCut, val2: MapHeight - UI.General.Manager.WinHeight) : 0;

    private void ArrangeSmallMap()
    {
        WorldPanel.TakeImageHeight();
        int height = UI.General.Manager.WinHeight;
        int cut = ImageCut;
        SelectLabel.Alignment.TopOffset -= cut;
        StarImage.Alignment.TopOffset -= cut;
        Button[] buttons = [QuitButton, ShowButton, SetButton];
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].Alignment.RightOffset = SmallButtonRight + (i * (buttons[i].WinWidth + SmallButtonGap));
            buttons[i].Alignment.BottomOffset = SmallButtonBottom;
        }

        Alignment azrac = NamedControl("Azrac").Alignment;
        azrac.AlignHeight = AlignHeight.Top;
        azrac.TopOffset = AzracLabelTop;
        foreach (Label label in InfoPanel.Children.OfType<Label>())
        {
            label.Alignment.TopOffset -= cut;
        }

        // The lowest names of a very low image end above the buttons (issue 788).
        int buttonTop = height - SmallButtonBottom - QuitButton.WinHeight;
        LiftAbove(buttonTop, name: "VoW");
        LiftAbove(buttonTop, name: "Azrac");
        LiftAbove(azrac.TopOffset, name: "Steppe");

        int stripTop = InfoStripTop - cut;
        // The strip of a very low image is below the lower edge, and the portraits then stand on the map.
        int allyTop = Math.Min(stripTop + SmallPortraitGap, val2: height - SmallPortraitBottom - LowestAllyHeight);
        int allyHeight = Math.Min(SmallAllyHeight, val2: height - SmallPortraitBottom - allyTop);
        int allyWidth = SmallAllyWidth * allyHeight / SmallAllyHeight;
        int allyStep = allyWidth + SmallAllyGap;
        Frame[] allies = [Ally1Frame, Ally2Frame, Ally3Frame];
        for (int i = 0; i < allies.Length; i++)
        {
            Place(allies[i], left: SmallAllyLeft + (i * allyStep), top: allyTop, width: allyWidth, height: allyHeight);
        }

        Place(HeroFrame, left: SmallLeaderLeft, top: allyTop + allyHeight - SmallLeaderHeight, width: SmallLeaderWidth, height: SmallLeaderHeight);
        UIComponent alliesLabel = NamedControl("AlliesLnl");
        alliesLabel.Alignment.TopOffset = 0;
        int alliesWidth = ((allies.Length - 1) * allyStep) + allyWidth;
        Place(NamedControl("Frame"), left: SmallAllyLeft, top: allyTop - SmallPortraitGap - SmallAlliesLabelHeight, width: alliesWidth, height: SmallAlliesLabelHeight);
    }

    private void LiftAbove(int bottom, string name)
    {
        UIComponent label = NamedControl(name);
        label.Alignment.TopOffset = Math.Min(label.Alignment.TopOffset, val2: bottom - label.Font.GetTextHeight(label.Text));
    }

    private static void Place(UIComponent control, int left, int top, int width, int height)
    {
        control.Alignment.AlignHeight = AlignHeight.Top;
        control.Alignment.LeftOffset = left;
        control.Alignment.TopOffset = top;
        control.WinWidth = width;
        control.WinHeight = height;
    }

    // Runs when the map has its height on the new image.
    private void MoveMap()
    {
        int cut = ImageCut;
        SizedRectangle? mapArea = cut == 0 ? null : new SizedRectangle(0, -cut, MapWidth, MapHeight);
        WorldPanel.TextureArea = mapArea;
        InfoPanel.TextureArea = mapArea;

        // Without a campaign the images have no place on the map yet.
        if (CampaignOrNull is not null)
        {
            foreach (Image image in (ReadOnlySpan<Image>)[.. PlaceImages, PlayerPawnImage, EnemyPawnImage])
            {
                image.WinTop += _mapCut - cut;
            }
        }

        _mapCut = cut;
        PlaceDescription();
    }

    // The row counts from the top of the whole map picture.
    private void PlaceOnMap(Image image, int x, int y)
    {
        image.WinLeft = x;
        image.WinTop = y - _mapCut;
    }

    // The foot of the pawn stands on the place.
    private void PlacePawn(Image pawn, int x, int y) => PlaceOnMap(pawn, x - 25, y - 65);

    private void ShowDescription(string description)
    {
        DescriptionLabel.Text = description;
        PlaceDescription();
    }

    private void PlaceDescription()
    {
        bool isAtTop = IsDescriptionAtTop;
        Alignment alignment = DescriptionLabel.Alignment;
        alignment.AlignHeight = isAtTop ? AlignHeight.Top : AlignHeight.Bottom;
        alignment.TopOffset = isAtTop ? SelectLabelTop - _mapCut : 0;
        int top = isAtTop ? alignment.TopOffset : DescriptionBottom - DescriptionLabel.WinHeight;
        if (DescriptionLabel.WinTop != top)
        {
            DescriptionLabel.WinTop = top;
        }

        bool hidesSelectLabel = isAtTop && DescriptionLabel.Text.Length > 0;
        if (hidesSelectLabel && SelectLabel.Visible)
        {
            SelectLabel.Visible = false;
            _hidesSelectLabel = true;
        }
        else if (!hidesSelectLabel && _hidesSelectLabel)
        {
            // The info panel hides the label too.
            SelectLabel.Visible = !InfoPanel.Visible;
            _hidesSelectLabel = false;
        }
    }

    private void PointAtPath(int index)
    {
        // The description follows the taps of a finger, and not its way over the map.
        if (!General.IsTouch)
        {
            _markedPath = null;
            ShowPathDescription(index);
        }

        _descriptionHandled = true;
    }

    private void ShowPathDescription(int index)
    {
        if (Campaign.State != WorldMapCampaignState.ChoosePath)
        {
            return;
        }

        int? path = WorldMapCampaign.GetCampaignScenario(Campaign, index: Campaign.CurrentScenarioId).GetPath(index);
        if (IndexOfScenario(Campaign, pathId: path) is { } scenarioIndex)
        {
            string description = WorldMapCampaign.GetCampaignScenario(Campaign, index: scenarioIndex).PathDescription;
            if (DescriptionLabel.Text != description)
            {
                ShowDescription(description);
            }
        }
    }

    private void PressPath(int index, ShiftStates shift)
    {
        if (Book.Visible || Campaign.State != WorldMapCampaignState.ChoosePath || (General.IsTouch && !shift.Contains(ShiftStates.Tap)))
        {
            return;
        }

        _isPathTapped = true;
        if (General.IsTouch && _markedPath != index)
        {
            _markedPath = index;
            ShowPathDescription(index);
            return;
        }

        _markedPath = null;
        DescriptionLabel.Text = "";
        SelectCampaignPath(Campaign, index: index);
        UpdateCampaignState();
    }

    // The pawn of the player covers a part of a place that is near. A tap there is for the place, because a finger
    // cannot aim beside the pawn.
    private bool IsPlaceAt(int x, int y)
    {
        foreach (Image place in PlaceImages)
        {
            if (place.Visible && x >= place.WinLeft && x < place.WinLeft + place.WinWidth && y >= place.WinTop && y < place.WinTop + place.WinHeight)
            {
                return true;
            }
        }

        return false;
    }

    // A place can lie under the pawn. Its press comes after this one and shows its own description.
    private void TapEnemyPawn(Image pawn, int x)
    {
        string description = EnemyPawnDescription(x);
        if (description.Length > 0)
        {
            ShowPawnDescription(pawn, description);
            _isPawnTapped = true;
        }
    }

    // The map gets each press after the places and the pawns. A tap beside them takes the mark away.
    private void EndTap(ShiftStates shift)
    {
        if (shift.Contains(ShiftStates.Tap) && !_isPathTapped)
        {
            _markedPath = null;
            // The description of the move of the other faction stays.
            if (!_isPawnTapped && Campaign.State != WorldMapCampaignState.EnemyPawnMoves)
            {
                DescriptionLabel.Text = "";
            }
        }

        _isPathTapped = false;
        _isPawnTapped = false;
    }

    private void DrawMark(Image image, int index, LockedSurface surface)
    {
        if (General.IsTouch && _markedPath == index)
        {
            ImageDraw.Required(UI.Graphics.WorldMap, index: MarkPicture).ShowBlended(image.AbsoluteLeft, image.AbsoluteTop, lockedSurface: surface, table: GraphicsState.AlphaBlendTable.Lookup[100]);
        }
    }
}
