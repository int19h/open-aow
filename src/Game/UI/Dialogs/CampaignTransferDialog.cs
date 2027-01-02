// Translated from AoWCampaignTransferDlg.pas.
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Game.Audio;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Graphics;
using Aow.Rtl;
using HeroChoice = Aow.Game.Session.CampaignTransferCandidate.HeroChoice;
using ItemChoice = Aow.Game.Session.CampaignTransferCandidate.ItemChoice;
using UnitChoice = Aow.Game.Session.CampaignTransferCandidate.UnitChoice;
namespace Aow.Game.UI.Dialogs;

// hero scroll. unit scroll. item scroll. left selection kind/index. right selection kind/index
public sealed partial class CampaignTransferDialog(UIContext ui) : UIModule(ui)
{
    private enum TransferList : byte
    {
        None = 0,
        Hero = 1,
        Item = 2,
        Unit = 3,
    }

    /// <summary>The slots one page of a hero, item or unit list shows.</summary>
    private const int VisibleSlotCount = 4;

    /// <summary>The alpha of the shade on a candidate that is already selected.</summary>
    private const int SelectedCandidateOpacity = 65;

    /// <summary>The intensity of the frame drawn on the slot under the pointer.</summary>
    private const int LitSlotIntensity = 50;

    /// <summary>The CampaignTrans cell of the frame drawn on the slot under the pointer.</summary>
    private const int LitSlotPicture = 20;

    /// <summary>The CampaignTrans cell of the plaque under a transfer price.</summary>
    private const int PricePlaquePicture = 31;

    // The places in a slot. The price is a text in the middle of its plaque.
    private const int PricePlaqueLeft = 10;
    private const int PricePlaqueTop = 55;
    private const int PriceCenter = 24;
    private const int PriceTop = 56;
    private const int ItemLeft = 5;
    private const int ItemTop = 10;

    // The picture of a unit is wider than the slot and starts this far left of it.
    private const int UnitShift = 8;

    // InitializeComponent sets every layout member before the module runs.
    public CheckBox AvailableHero1CheckBox { get; private set; } = null!;
    public CheckBox AvailableHero2CheckBox { get; private set; } = null!;
    public CheckBox AvailableHero3CheckBox { get; private set; } = null!;
    public CheckBox AvailableHero4CheckBox { get; private set; } = null!;
    public CheckBox AvailableItem1CheckBox { get; private set; } = null!;
    public Panel AvailableItemPanel { get; private set; } = null!;
    public CheckBox AvailableItem2CheckBox { get; private set; } = null!;
    public CheckBox AvailableItem3CheckBox { get; private set; } = null!;
    public CheckBox AvailableItem4CheckBox { get; private set; } = null!;
    public CheckBox AvailableUnit1CheckBox { get; private set; } = null!;
    public Panel AvailableUnitPanel { get; private set; } = null!;
    public CheckBox AvailableUnit2CheckBox { get; private set; } = null!;
    public CheckBox AvailableUnit3CheckBox { get; private set; } = null!;
    public CheckBox AvailableUnit4CheckBox { get; private set; } = null!;
    public BookWindow Book { get; private set; } = null!;
    public Panel TransferPanel { get; private set; } = null!;
    public Label TransferPointsLabel { get; private set; } = null!;
    public Label AvailableGoldLabel { get; private set; } = null!;
    public Label AvailableManaLabel { get; private set; } = null!;
    public Panel AvailableHeroPanel { get; private set; } = null!;
    public CheckBox TransferHero1CheckBox { get; private set; } = null!;
    public CheckBox TransferHero2CheckBox { get; private set; } = null!;
    public CheckBox TransferHero3CheckBox { get; private set; } = null!;
    public CheckBox TransferHero4CheckBox { get; private set; } = null!;
    public CheckBox TransferItem1CheckBox { get; private set; } = null!;
    public Panel TransferItemPanel { get; private set; } = null!;
    public CheckBox TransferItem2CheckBox { get; private set; } = null!;
    public CheckBox TransferItem3CheckBox { get; private set; } = null!;
    public CheckBox TransferItem4CheckBox { get; private set; } = null!;
    public CheckBox TransferUnit1CheckBox { get; private set; } = null!;
    public Panel TransferUnitPanel { get; private set; } = null!;
    public CheckBox TransferUnit2CheckBox { get; private set; } = null!;
    public CheckBox TransferUnit3CheckBox { get; private set; } = null!;
    public CheckBox TransferUnit4CheckBox { get; private set; } = null!;
    public Panel TransferHeroPanel { get; private set; } = null!;
    public HorizontalScrollBar GoldSlider { get; private set; } = null!;
    public HorizontalScrollBar ManaSlider { get; private set; } = null!;
    public Button AvailableHeroPreviousButton { get; private set; } = null!;
    public Button AvailableItemPreviousButton { get; private set; } = null!;
    public Button AvailableUnitPreviousButton { get; private set; } = null!;
    public Button AvailableHeroNextButton { get; private set; } = null!;
    public Button AvailableItemNextButton { get; private set; } = null!;
    public Button AvailableUnitNextButton { get; private set; } = null!;
    public Button TransferHeroPreviousButton { get; private set; } = null!;
    public Button TransferItemPreviousButton { get; private set; } = null!;
    public Button TransferUnitPreviousButton { get; private set; } = null!;
    public Button TransferHeroNextButton { get; private set; } = null!;
    public Button TransferItemNextButton { get; private set; } = null!;
    public Button TransferUnitNextButton { get; private set; } = null!;
    public Label TransferGoldLabel { get; private set; } = null!;
    public Label TransferManaLabel { get; private set; } = null!;

    private int _leftHero;
    private int _rightHero;
    private int _leftUnit;
    private int _rightUnit;
    private int _leftItem;
    private int _rightItem;
    private TransferList _leftKind;
    private int _leftSelection;
    private TransferList _rightKind;
    private int _rightSelection;

    // One pass over the candidate list. Every slot of a draw reuses it until the controls update.
    private IReadOnlyList<CampaignTransferCandidate>? _candidates;

    // The world map opens this dialog, and it shows a campaign.
    private CampaignTransferSettings TransferSettings => UI.Engine.Campaign!.TransferSettings;

    // AoWCampaignTransferDlg.pas:683
    public void UpdateControls()
    {
        CampaignTransferSettings transferSettings = TransferSettings;
        TransferPointsLabel.Text = $"{transferSettings.TransferPointsLeft.ToString(CultureInfo.InvariantCulture)}/{transferSettings.TransferPointsMax.ToString(CultureInfo.InvariantCulture)}";
        TransferManaLabel.Text = transferSettings.SelectedTransferMana.ToString(CultureInfo.InvariantCulture);
        TransferGoldLabel.Text = transferSettings.SelectedTransferGold.ToString(CultureInfo.InvariantCulture);
        AvailableManaLabel.Text = (transferSettings.TransferManaMax - transferSettings.SelectedTransferMana).ToString(CultureInfo.InvariantCulture);
        AvailableGoldLabel.Text = (transferSettings.TransferGoldMax - transferSettings.SelectedTransferGold).ToString(CultureInfo.InvariantCulture);
        ManaSlider.Position = transferSettings.SelectedTransferMana;
        GoldSlider.Position = transferSettings.SelectedTransferGold;
        ForgetCandidates();
        AvailableHeroPreviousButton.Visible = _leftHero != 0;
        AvailableHeroNextButton.Visible = transferSettings.Heroes.Count > _leftHero + VisibleSlotCount;
        AvailableItemPreviousButton.Visible = _leftItem != 0;
        AvailableItemNextButton.Visible = transferSettings.Items.Count > _leftItem + VisibleSlotCount;
        AvailableUnitPreviousButton.Visible = _leftUnit != 0;
        AvailableUnitNextButton.Visible = transferSettings.Units.Count > _leftUnit + VisibleSlotCount;
        TransferHeroPreviousButton.Visible = _rightHero != 0;
        TransferHeroNextButton.Visible = _rightHero + VisibleSlotCount < Selected<HeroChoice>();
        TransferItemPreviousButton.Visible = _rightItem != 0;
        TransferItemNextButton.Visible = _rightItem + VisibleSlotCount < Selected<ItemChoice>();
        TransferUnitPreviousButton.Visible = _rightUnit != 0;
        TransferUnitNextButton.Visible = _rightUnit + VisibleSlotCount < Selected<UnitChoice>();
        Book.IsDrawn = false;
    }

    // AoWCampaignTransferDlg.pas:710
    public void ResetSelection()
    {
        _leftHero = 0;
        _rightHero = 0;
        _leftUnit = 0;
        _rightUnit = 0;
        _leftItem = 0;
        _rightItem = 0;
        ClearLeftSelection();
        ClearRightSelection();
    }

    // AoWCampaignTransferDlg.pas:722
    public void ClearLeftSelection()
    {
        AvailableHero1CheckBox.Checked = false;
        AvailableHero2CheckBox.Checked = false;
        AvailableHero3CheckBox.Checked = false;
        AvailableHero4CheckBox.Checked = false;
        AvailableItem1CheckBox.Checked = false;
        AvailableItem2CheckBox.Checked = false;
        AvailableItem3CheckBox.Checked = false;
        AvailableItem4CheckBox.Checked = false;
        AvailableUnit1CheckBox.Checked = false;
        AvailableUnit2CheckBox.Checked = false;
        AvailableUnit3CheckBox.Checked = false;
        AvailableUnit4CheckBox.Checked = false;
        _leftKind = TransferList.None;
        _leftSelection = -1;
    }

    // AoWCampaignTransferDlg.pas:740
    public void ClearRightSelection()
    {
        TransferHero1CheckBox.Checked = false;
        TransferHero2CheckBox.Checked = false;
        TransferHero3CheckBox.Checked = false;
        TransferHero4CheckBox.Checked = false;
        TransferItem1CheckBox.Checked = false;
        TransferItem2CheckBox.Checked = false;
        TransferItem3CheckBox.Checked = false;
        TransferItem4CheckBox.Checked = false;
        TransferUnit1CheckBox.Checked = false;
        TransferUnit2CheckBox.Checked = false;
        TransferUnit3CheckBox.Checked = false;
        TransferUnit4CheckBox.Checked = false;
        _rightKind = TransferList.None;
        _rightSelection = -1;
    }

    // AoWCampaignTransferDlg.pas:173
    public void BookStartClick()
    {
        Book.Visible = false;
        if (UI.WorldMap.Campaign is null)
        {
            return;
        }

        _ = AudioPlayback.PlaySample("Sfx\\Int\\BookClse.wav");
        WorldMapCampaign campaign = UI.WorldMap.Campaign;
        campaign.State += 1;
        UI.WorldMap.UpdateCampaignState();
    }

    // AoWCampaignTransferDlg.pas:181
    public void CancelClick()
    {
        Book.Visible = false;
        if (UI.Engine.Campaign is null)
        {
            return;
        }

        // The world map opens this dialog, and it shows a campaign.
        UI.Engine.Campaign.ResetNextScenario();
        _ = AudioPlayback.PlaySample("Sfx\\Int\\BookClse.wav");
        UI.WorldMap.Campaign.State = WorldMapCampaignState.ChoosePath;
        UI.WorldMap.UpdateCampaignState();
    }

    // AoWCampaignTransferDlg.pas:190
    public void GoldSliderChange()
    {
        CampaignTransferSettings campaignTransferSettings = TransferSettings;
        campaignTransferSettings.SelectedTransferGold = GoldSlider.Position;

        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:197
    public void ManaSliderChange()
    {
        CampaignTransferSettings campaignTransferSettings = TransferSettings;
        campaignTransferSettings.SelectedTransferMana = ManaSlider.Position;

        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:204
    public void LHeroLBClick()
    {
        if (_leftHero != 0)
        {
            _leftHero -= 1;
        }

        AvailableHeroPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:211
    public void LHeroRBClick()
    {
        if (TransferSettings.Heroes.Count > _leftHero + VisibleSlotCount)
        {
            _leftHero += 1;
        }

        AvailableHeroPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:218
    public void LItemLBClick()
    {
        if (_leftItem != 0)
        {
            _leftItem -= 1;
        }

        AvailableItemPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:225
    public void LItemRBClick()
    {
        if (TransferSettings.Items.Count > _leftItem + VisibleSlotCount)
        {
            _leftItem += 1;
        }

        AvailableItemPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:232
    public void LUnitLBClick()
    {
        if (_leftUnit != 0)
        {
            _leftUnit -= 1;
        }

        AvailableUnitPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:239
    public void LUnitRBClick()
    {
        if (TransferSettings.Units.Count > _leftUnit + VisibleSlotCount)
        {
            _leftUnit += 1;
        }

        AvailableUnitPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:246
    public void RHeroLBClick()
    {
        if (_rightHero != 0)
        {
            _rightHero -= 1;
        }

        TransferHeroPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:253
    public void RHeroRBClick()
    {
        if (_rightHero + VisibleSlotCount < Selected<HeroChoice>())
        {
            _rightHero += 1;
        }

        TransferHeroPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:260
    public void RItemLBClick()
    {
        if (_rightItem != 0)
        {
            _rightItem -= 1;
        }

        TransferItemPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:267
    public void RItemRBClick()
    {
        if (_rightItem + VisibleSlotCount < Selected<ItemChoice>())
        {
            _rightItem += 1;
        }

        TransferItemPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:274
    public void RUnitLBClick()
    {
        if (_rightUnit != 0)
        {
            _rightUnit -= 1;
        }

        TransferUnitPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:281
    public void RUnitRBClick()
    {
        if (_rightUnit + VisibleSlotCount < Selected<UnitChoice>())
        {
            _rightUnit += 1;
        }

        TransferUnitPanel.IsDrawn = false;
        UpdateControls();
    }

    // AoWCampaignTransferDlg.pas:288
    public void LHeroesDraw(CheckBox sender, LockedSurface lockedSurface, int slot)
    {
        Rect slotRectangle;
        if (At<HeroChoice>(_leftHero + slot) is { Hero: Hero hero } candidate)
        {
            CheckBox checkBox = sender;
            slotRectangle = new Rect(AvailableHeroPanel.AbsoluteLeft + checkBox.WinLeft + 1, AvailableHeroPanel.AbsoluteTop + checkBox.WinTop + 2, AvailableHeroPanel.AbsoluteLeft + checkBox.WinLeft + checkBox.WinWidth - 2, AvailableHeroPanel.AbsoluteTop + checkBox.WinTop + checkBox.WinHeight - 2);

            slotRectangle.Left += 1;
            hero.ShowFace(slotRectangle, lockedSurface);
            slotRectangle.Left -= 1;
            if (candidate.State == CampaignTransferState.Selected)
            {
                ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotShadePicture).ShowBlended(slotRectangle.Left, slotRectangle.Top, lockedSurface, table: GraphicsState.AlphaBlendTable.LookupTables[SelectedCandidateOpacity]);
            }

            if (sender.Lit)
            {
                ImageDraw.Required(UI.Graphics.CampaignTransfer, index: LitSlotPicture).ShowBlended(slotRectangle.Left - 1, slotRectangle.Top - 2, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[LitSlotIntensity]);
            }
            ImageDraw.Required(UI.Graphics.CampaignTransfer, index: PricePlaquePicture).Show(slotRectangle.Left + PricePlaqueLeft, slotRectangle.Top + PricePlaqueTop, lockedSurface);
            UI.Fonts.Age8.Color = Color.White;
            int campaignTransferPoints = candidate.Price;
            UI.Fonts.Age8.SetTextCentered(slotRectangle.Left + PriceCenter, slotRectangle.Top + PriceTop, text: campaignTransferPoints.ToString(CultureInfo.InvariantCulture), lockedSurface);
        }
    }

    // AoWCampaignTransferDlg.pas:316
    public void RHeroesDraw(CheckBox sender, LockedSurface lockedSurface, int slot)
    {
        Rect slotRectangle;
        if (_rightHero + slot < Selected<HeroChoice>())
        {
            int selectedHero = TransferSettings.SelectedHeroes[_rightHero + slot];
            if (At<HeroChoice>(selectedHero) is { Hero: Hero hero } candidate)
            {
                CheckBox checkBox = sender;
                slotRectangle = new Rect(TransferHeroPanel.AbsoluteLeft + checkBox.WinLeft + 1, TransferHeroPanel.AbsoluteTop + checkBox.WinTop + 2, TransferHeroPanel.AbsoluteLeft + checkBox.WinLeft + checkBox.WinWidth - 2, TransferHeroPanel.AbsoluteTop + checkBox.WinTop + checkBox.WinHeight - 2);

                slotRectangle.Left += 1;
                hero.ShowFace(slotRectangle, lockedSurface);
                slotRectangle.Left -= 1;
                if (sender.Lit)
                {
                    ImageDraw.Required(UI.Graphics.CampaignTransfer, index: LitSlotPicture).ShowBlended(slotRectangle.Left - 1, slotRectangle.Top - 2, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[LitSlotIntensity]);
                }
                ImageDraw.Required(UI.Graphics.CampaignTransfer, index: PricePlaquePicture).Show(slotRectangle.Left + PricePlaqueLeft, slotRectangle.Top + PricePlaqueTop, lockedSurface);
                UI.Fonts.Age8.Color = Color.White;
                int campaignTransferPoints = candidate.Price;
                UI.Fonts.Age8.SetTextCentered(slotRectangle.Left + PriceCenter, slotRectangle.Top + PriceTop, text: campaignTransferPoints.ToString(CultureInfo.InvariantCulture), lockedSurface);
            }
        }
    }

    // AoWCampaignTransferDlg.pas:345
    public void LUnitsDraw(CheckBox sender, LockedSurface lockedSurface, int slot)
    {
        UnitShowInfo info = default;
        if (At<UnitChoice>(_leftUnit + slot) is { Unit: Troop unit } candidate)
        {
            CheckBox checkBox = sender;
            Rect slotRectangle = new(AvailableUnitPanel.AbsoluteLeft + checkBox.WinLeft + 1, AvailableUnitPanel.AbsoluteTop + checkBox.WinTop + 2, AvailableUnitPanel.AbsoluteLeft + checkBox.WinLeft + checkBox.WinWidth - 2, AvailableUnitPanel.AbsoluteTop + checkBox.WinTop + checkBox.WinHeight - 2);
            ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotPicture).Show(slotRectangle.Left + 1, slotRectangle.Top, lockedSurface);
            info.Direction = UnitHexSprite.DefaultDirection;
            info.Overlays = UnitOverlayModes.Rank;
            info.Animation = UnitAnimation.StandStill;
            info.Frame = 0;
            info.Looped = false;
            _ = unit.Show(slotRectangle.Left - UnitShift, slotRectangle.Top, lockedSurface, info);
            if (candidate.State == CampaignTransferState.Selected)
            {
                ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotShadePicture).ShowBlended(slotRectangle.Left, slotRectangle.Top, lockedSurface, table: GraphicsState.AlphaBlendTable.LookupTables[SelectedCandidateOpacity]);
            }

            if (sender.Lit)
            {
                ImageDraw.Required(UI.Graphics.CampaignTransfer, index: LitSlotPicture).ShowBlended(slotRectangle.Left - 1, slotRectangle.Top - 2, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[LitSlotIntensity]);
            }
            ImageDraw.Required(UI.Graphics.CampaignTransfer, index: PricePlaquePicture).Show(slotRectangle.Left + PricePlaqueLeft, slotRectangle.Top + PricePlaqueTop, lockedSurface);
            UI.Fonts.Age8.Color = Color.White;
            int campaignTransferPoints = candidate.Price;
            UI.Fonts.Age8.SetTextCentered(slotRectangle.Left + PriceCenter, slotRectangle.Top + PriceTop, text: campaignTransferPoints.ToString(CultureInfo.InvariantCulture), lockedSurface);
        }
    }

    // AoWCampaignTransferDlg.pas:381
    public void RUnitsDraw(CheckBox sender, LockedSurface lockedSurface, int slot)
    {
        UnitShowInfo info = default;
        if (_rightUnit + slot < Selected<UnitChoice>())
        {
            int selectedUnit = TransferSettings.SelectedUnits[_rightUnit + slot];
            if (At<UnitChoice>(selectedUnit) is { Unit: Troop unit } candidate)
            {
                CheckBox checkBox = sender;
                Rect slotRectangle = new(TransferUnitPanel.AbsoluteLeft + checkBox.WinLeft + 1, TransferUnitPanel.AbsoluteTop + checkBox.WinTop + 2, TransferUnitPanel.AbsoluteLeft + checkBox.WinLeft + checkBox.WinWidth - 2, TransferUnitPanel.AbsoluteTop + checkBox.WinTop + checkBox.WinHeight - 2);
                ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotPicture).Show(slotRectangle.Left + 1, slotRectangle.Top, lockedSurface);
                info.Direction = UnitHexSprite.DefaultDirection;
                info.Overlays = UnitOverlayModes.Rank;
                info.Animation = UnitAnimation.StandStill;
                info.Frame = 0;
                info.Looped = false;
                _ = unit.Show(slotRectangle.Left - UnitShift, slotRectangle.Top, lockedSurface, info);
                if (sender.Lit)
                {
                    ImageDraw.Required(UI.Graphics.CampaignTransfer, index: LitSlotPicture).ShowBlended(slotRectangle.Left - 1, slotRectangle.Top - 2, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[LitSlotIntensity]);
                }
                ImageDraw.Required(UI.Graphics.CampaignTransfer, index: PricePlaquePicture).Show(slotRectangle.Left + PricePlaqueLeft, slotRectangle.Top + PricePlaqueTop, lockedSurface);
                UI.Fonts.Age8.Color = Color.White;
                int campaignTransferPoints = candidate.Price;
                UI.Fonts.Age8.SetTextCentered(slotRectangle.Left + PriceCenter, slotRectangle.Top + PriceTop, text: campaignTransferPoints.ToString(CultureInfo.InvariantCulture), lockedSurface);
            }
        }
    }

    // AoWCampaignTransferDlg.pas:415
    public void LItemsDraw(CheckBox sender, LockedSurface lockedSurface, int slot)
    {
        if (At<ItemChoice>(_leftItem + slot) is { Item: Item item } candidate)
        {
            CheckBox checkBox = sender;
            Rect slotRectangle = new(AvailableItemPanel.AbsoluteLeft + checkBox.WinLeft + 2, AvailableItemPanel.AbsoluteTop + checkBox.WinTop + 2, AvailableItemPanel.AbsoluteLeft + checkBox.WinLeft + checkBox.WinWidth - 4, AvailableItemPanel.AbsoluteTop + checkBox.WinTop + checkBox.WinHeight - 2);
            ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotPicture).Show(slotRectangle.Left, slotRectangle.Top, lockedSurface);
            item.Show(slotRectangle.Left + ItemLeft, slotRectangle.Top + ItemTop, surface: lockedSurface);
            if (candidate.State == CampaignTransferState.Selected)
            {
                ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotShadePicture).ShowBlended(slotRectangle.Left, slotRectangle.Top, lockedSurface, table: GraphicsState.AlphaBlendTable.LookupTables[SelectedCandidateOpacity]);
            }

            if (sender.Lit)
            {
                ImageDraw.Required(UI.Graphics.CampaignTransfer, index: LitSlotPicture).ShowBlended(slotRectangle.Left - 1, slotRectangle.Top - 2, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[LitSlotIntensity]);
            }
            ImageDraw.Required(UI.Graphics.CampaignTransfer, index: PricePlaquePicture).Show(slotRectangle.Left + PricePlaqueLeft, slotRectangle.Top + PricePlaqueTop, lockedSurface);
            UI.Fonts.Age8.Color = Color.White;
            int campaignTransferPoints = candidate.Price;
            UI.Fonts.Age8.SetTextCentered(slotRectangle.Left + PriceCenter, slotRectangle.Top + PriceTop, text: campaignTransferPoints.ToString(CultureInfo.InvariantCulture), lockedSurface);
        }
    }

    // AoWCampaignTransferDlg.pas:442
    public void RItemsDraw(CheckBox sender, LockedSurface lockedSurface, int slot)
    {
        if (_rightItem + slot < Selected<ItemChoice>())
        {
            int selectedItem = TransferSettings.SelectedItems[_rightItem + slot];
            if (At<ItemChoice>(selectedItem) is { Item: Item item } candidate)
            {
                CheckBox checkBox = sender;
                Rect slotRectangle = new(TransferItemPanel.AbsoluteLeft + checkBox.WinLeft + 2, TransferItemPanel.AbsoluteTop + checkBox.WinTop + 2, TransferItemPanel.AbsoluteLeft + checkBox.WinLeft + checkBox.WinWidth - 4, TransferItemPanel.AbsoluteTop + checkBox.WinTop + checkBox.WinHeight - 2);
                ImageDraw.Required(UI.Graphics.CityWindow, index: UIGraphics.CitySlotPicture).Show(slotRectangle.Left, slotRectangle.Top, lockedSurface);
                item.Show(slotRectangle.Left + ItemLeft, slotRectangle.Top + ItemTop, surface: lockedSurface);
                if (sender.Lit)
                {
                    ImageDraw.Required(UI.Graphics.CampaignTransfer, index: LitSlotPicture).ShowBlended(slotRectangle.Left - 1, slotRectangle.Top - 2, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[LitSlotIntensity]);
                }
                ImageDraw.Required(UI.Graphics.CampaignTransfer, index: PricePlaquePicture).Show(slotRectangle.Left + PricePlaqueLeft, slotRectangle.Top + PricePlaqueTop, lockedSurface);
                UI.Fonts.Age8.Color = Color.White;
                int campaignTransferPoints = candidate.Price;
                UI.Fonts.Age8.SetTextCentered(slotRectangle.Left + PriceCenter, slotRectangle.Top + PriceTop, text: campaignTransferPoints.ToString(CultureInfo.InvariantCulture), lockedSurface);
            }
        }
    }

    // AoWCampaignTransferDlg.pas:470
    public void LHeroesSelect(CheckBox sender, int slot)
    {
        if (sender.Checked)
        {
            ClearLeftSelection();
            CheckBox checkBox = sender;
            checkBox.Checked = true;
            _leftKind = TransferList.Hero;
            _leftSelection = slot + _leftHero;
        }
    }

    // AoWCampaignTransferDlg.pas:484
    public void LItemsSelect(CheckBox sender, int slot)
    {
        ClearLeftSelection();
        CheckBox checkBox = sender;
        checkBox.Checked = true;
        _leftKind = TransferList.Item;
        _leftSelection = slot + _leftItem;
    }

    // AoWCampaignTransferDlg.pas:495
    public void LUnitSelect(CheckBox sender, int slot)
    {
        ClearLeftSelection();
        CheckBox checkBox = sender;
        checkBox.Checked = true;
        _leftKind = TransferList.Unit;
        _leftSelection = slot + _leftUnit;
    }

    // AoWCampaignTransferDlg.pas:506
    public void RHeroesSelect(CheckBox sender, int slot)
    {
        ClearRightSelection();
        CheckBox checkBox = sender;
        checkBox.Checked = true;
        _rightKind = TransferList.Hero;
        _rightSelection = slot + _rightHero;
    }

    // AoWCampaignTransferDlg.pas:517
    public void RItemsSelect(CheckBox sender, int slot)
    {
        ClearRightSelection();
        CheckBox checkBox = sender;
        checkBox.Checked = true;
        _rightKind = TransferList.Item;
        _rightSelection = slot + _rightItem;
    }

    // AoWCampaignTransferDlg.pas:528
    public void RUnitsSelect(CheckBox sender, int slot)
    {
        ClearRightSelection();
        CheckBox checkBox = sender;
        checkBox.Checked = true;
        _rightKind = TransferList.Unit;
        _rightSelection = slot + _rightUnit;
    }

    // AoWCampaignTransferDlg.pas:539
    public void AddBtnClick()
    {
        CampaignTransferCandidate? candidate = Choice(_leftKind, index: _leftSelection);
        if (candidate is not null && TransferSettings.Add(candidate))
        {
            MarkTransferPanels(candidate);
            UpdateControls();
            ClearLeftSelection();
        }
    }

    // AoWCampaignTransferDlg.pas:569
    // A slot past the selected list reads index 0, as TIntegerList.Get does.
    public void RemoveBtnClick()
    {
        CampaignTransferSettings transferSettings = TransferSettings;
        int index = _rightKind switch
        {
            TransferList.Hero => transferSettings.SelectedHeroes.ItemOrDefault(_rightSelection, defaultValue: 0),
            TransferList.Item => transferSettings.SelectedItems.ItemOrDefault(_rightSelection, defaultValue: 0),
            TransferList.Unit => transferSettings.SelectedUnits.ItemOrDefault(_rightSelection, defaultValue: 0),
            TransferList.None => -1,
            _ => -1,
        };
        CampaignTransferCandidate? candidate = index < 0 ? null : Choice(_rightKind, index: index);
        if (candidate is not null && transferSettings.Delete(candidate))
        {
            MarkTransferPanels(candidate);
            TransferPanel.IsDrawn = false;
            UpdateControls();
            ClearRightSelection();
            Book.IsDrawn = false;
        }
    }

    // AoWCampaignTransferDlg.pas:605
    public void LHeroesUpdate(CheckBox sender, int slot)
    {
        HeroChoice? candidate = At<HeroChoice>(slot + _leftHero);
        sender.Checked = _leftKind == TransferList.Hero && slot + _leftHero == _leftSelection;
        CheckBox checkBox = sender;
        checkBox.CaptureInput = !checkBox.Checked && candidate is { State: CampaignTransferState.Available };
    }

    // AoWCampaignTransferDlg.pas:617
    public void LItemsUpdate(CheckBox sender, int slot)
    {
        ItemChoice? candidate = At<ItemChoice>(slot + _leftItem);
        sender.Checked = _leftKind == TransferList.Item && slot + _leftItem == _leftSelection;
        CheckBox checkBox = sender;
        checkBox.CaptureInput = !checkBox.Checked && candidate is { State: CampaignTransferState.Available };
    }

    // AoWCampaignTransferDlg.pas:629
    public void LUnitsUpdate(CheckBox sender, int slot)
    {
        UnitChoice? candidate = At<UnitChoice>(slot + _leftUnit);
        sender.Checked = _leftKind == TransferList.Unit && slot + _leftUnit == _leftSelection;
        CheckBox checkBox = sender;
        checkBox.CaptureInput = !checkBox.Checked && candidate is { State: CampaignTransferState.Available };
    }

    // AoWCampaignTransferDlg.pas:641
    public void RHeroesUpdate(CheckBox sender, int slot)
    {
        sender.Checked = _rightKind == TransferList.Hero && slot + _rightHero == _rightSelection;
        CheckBox checkBox = sender;
        checkBox.CaptureInput = !checkBox.Checked && slot + _rightHero < Selected<HeroChoice>();
    }

    // AoWCampaignTransferDlg.pas:652
    public void RItemsUpdate(CheckBox sender, int slot)
    {
        sender.Checked = _rightKind == TransferList.Item && slot + _rightItem == _rightSelection;
        CheckBox checkBox = sender;
        checkBox.CaptureInput = !checkBox.Checked && slot + _rightItem < Selected<ItemChoice>();
    }

    // AoWCampaignTransferDlg.pas:663
    public void RUnitsUpdate(CheckBox sender, int slot)
    {
        sender.Checked = _rightKind == TransferList.Unit && slot + _rightUnit == _rightSelection;
        CheckBox checkBox = sender;
        checkBox.CaptureInput = !checkBox.Checked && slot + _rightUnit < Selected<UnitChoice>();
    }

    // AoWCampaignTransferDlg.pas:674
    // Auto clears and refills the selected heroes, items and units, so a right-hand selection
    // made before it names a slot of the old lists. The original keeps it, and Remove then reads
    // a slot past the shorter list as 0 and removes hero, item or unit 0 (deviations.md).
    public void AutoBtnClick()
    {
        TransferSettings.AutoSelect();
        ClearRightSelection();
        UpdateControls();
        Book.IsDrawn = false;
    }

    // AoW.exe pushes "Scenario\Campaign\"
    // False leaves the world-map controls as they were. The selection is unchanged.
    public bool Execute()
    {
        // The player picked a scenario of the campaign on the world map.
        // A campaign that reaches Execute names its next scenario. A missing one is broken.
        Campaign campaign = UI.Engine.Campaign!;
        if (campaign.NextScenarioId is not { } nextId)
        {
            throw new InvalidOperationException("The campaign has no next scenario.");
        }

        CampaignScenario nextScenario = campaign.Scenarios.ItemOrNull(nextId)
            ?? throw new InvalidOperationException("The campaign's next scenario is not in the list.");
        string scenarioFile = FileBoundary.ReadName($"{UI.Engine.StartupDirectory}Scenario\\Campaign\\{nextScenario.FileName}");
        (bool Selected, FileLogRecord? Record) selection = campaign.TransferSettings.SetupSelection(scenarioFile);
        if (!selection.Selected)
        {
            UI.FileDialogWindow.PresentLoadFailure(scenarioFile, recorded: selection.Record);
            return false;
        }

        ResetSelection();
        if (campaign.TransferSettings.TransferPointsMax > 0)
        {
            GoldSlider.Max = campaign.TransferSettings.TransferGoldMax;
            ManaSlider.Max = campaign.TransferSettings.TransferManaMax;
            UpdateControls();
            Book.Visible = true;
        }
        else
        {
            BookStartClick();
        }

        return true;
    }

    private void ForgetCandidates() => _candidates = null;

    private IReadOnlyList<CampaignTransferCandidate> Candidates()
        => _candidates ??= UI.Engine.Campaign?.TransferSettings.Candidates ?? [];

    private T? At<T>(int index) where T : CampaignTransferCandidate
        => Candidates().OfType<T>().FirstOrDefault(choice => choice.Index == index);

    private int Selected<T>() where T : CampaignTransferCandidate
        => Candidates().Count(candidate => candidate is T { State: CampaignTransferState.Selected });

    private CampaignTransferCandidate? Choice(TransferList kind, int index)
        => kind switch
        {
            TransferList.Hero => At<HeroChoice>(index),
            TransferList.Item => At<ItemChoice>(index),
            TransferList.Unit => At<UnitChoice>(index),
            TransferList.None => null,
            _ => null,
        };

    private void MarkTransferPanels(CampaignTransferCandidate candidate)
    {
        switch (candidate)
        {
            case HeroChoice:
                AvailableHeroPanel.IsDrawn = false;
                TransferHeroPanel.IsDrawn = false;
                break;
            case ItemChoice:
                AvailableItemPanel.IsDrawn = false;
                TransferItemPanel.IsDrawn = false;
                break;
            case UnitChoice:
                AvailableUnitPanel.IsDrawn = false;
                TransferUnitPanel.IsDrawn = false;
                break;
            default:
                break;
        }
    }
}
