// Translated from AoWSpellBook.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Graphics;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.UI.Dialogs;

// mode, page kind, spell type, spells, page, hero, activation, researched spell, callback,
// event, saved player pages
public sealed partial class SpellBook(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Label LeftHeaderLabel { get; private set; } = null!;
    public Panel LeftSpellPage { get; private set; } = null!;
    public Panel Spell1Panel { get; private set; } = null!;
    public Label Spell1SpellLabel { get; private set; } = null!;
    public Label Spell1ClassLabel { get; private set; } = null!;
    public Memo Spell1Memo { get; private set; } = null!;
    public Label Spell1CostLabel { get; private set; } = null!;
    public Image Spell1Icon { get; private set; } = null!;
    public Panel Spell2Panel { get; private set; } = null!;
    public Label Spell2SpellLabel { get; private set; } = null!;
    public Label Spell2ClassLabel { get; private set; } = null!;
    public Memo Spell2Memo { get; private set; } = null!;
    public Label Spell2CostLabel { get; private set; } = null!;
    public Image Spell2Icon { get; private set; } = null!;
    public Panel Spell3Panel { get; private set; } = null!;
    public Label Spell3SpellLabel { get; private set; } = null!;
    public Label Spell3ClassLabel { get; private set; } = null!;
    public Memo Spell3Memo { get; private set; } = null!;
    public Label Spell3CostLabel { get; private set; } = null!;
    public Image Spell3Icon { get; private set; } = null!;
    public Panel Spell4Panel { get; private set; } = null!;
    public Label Spell4SpellLabel { get; private set; } = null!;
    public Label Spell4ClassLabel { get; private set; } = null!;
    public Memo Spell4Memo { get; private set; } = null!;
    public Label Spell4CostLabel { get; private set; } = null!;
    public Image Spell4Icon { get; private set; } = null!;
    public Label RightHeaderLabel { get; private set; } = null!;
    public Panel RightSpellPage { get; private set; } = null!;
    public Panel Spell5Panel { get; private set; } = null!;
    public Label Spell5SpellLabel { get; private set; } = null!;
    public Label Spell5ClassLabel { get; private set; } = null!;
    public Memo Spell5Memo { get; private set; } = null!;
    public Label Spell5CostLabel { get; private set; } = null!;
    public Image Spell5Icon { get; private set; } = null!;
    public Panel Spell6Panel { get; private set; } = null!;
    public Label Spell6SpellLabel { get; private set; } = null!;
    public Label Spell6ClassLabel { get; private set; } = null!;
    public Memo Spell6Memo { get; private set; } = null!;
    public Label Spell6CostLabel { get; private set; } = null!;
    public Image Spell6Icon { get; private set; } = null!;
    public Panel Spell7Panel { get; private set; } = null!;
    public Label Spell7SpellLabel { get; private set; } = null!;
    public Label Spell7ClassLabel { get; private set; } = null!;
    public Memo Spell7Memo { get; private set; } = null!;
    public Label Spell7CostLabel { get; private set; } = null!;
    public Image Spell7Icon { get; private set; } = null!;
    public Panel Spell8Panel { get; private set; } = null!;
    public Label Spell8SpellLabel { get; private set; } = null!;
    public Label Spell8ClassLabel { get; private set; } = null!;
    public Memo Spell8Memo { get; private set; } = null!;
    public Label Spell8CostLabel { get; private set; } = null!;
    public Image Spell8Icon { get; private set; } = null!;
    public Button Spell1Button { get; private set; } = null!;
    public Label CurrentPointsLabel { get; private set; } = null!;
    public Label SlashLabel { get; private set; } = null!;
    public Label CastingPointsMaxLabel { get; private set; } = null!;
    public Button GlobalButton { get; private set; } = null!;
    public Button UnitButton { get; private set; } = null!;
    public Button CombatButton { get; private set; } = null!;
    public Button InfoButton { get; private set; } = null!;
    public Button PreviousButton { get; private set; } = null!;
    public Button NextButton { get; private set; } = null!;
    public Button Spell2Button { get; private set; } = null!;
    public Button Spell3Button { get; private set; } = null!;
    public Button Spell4Button { get; private set; } = null!;
    public Button Spell5Button { get; private set; } = null!;
    public Button Spell6Button { get; private set; } = null!;
    public Button Spell7Button { get; private set; } = null!;
    public Button Spell8Button { get; private set; } = null!;
    public Panel CastingPage { get; private set; } = null!;
    public Panel CastingPanel { get; private set; } = null!;
    public Label CastingSpellLabel { get; private set; } = null!;
    public Label CastingClassLabel { get; private set; } = null!;
    public Memo CastingMemo { get; private set; } = null!;
    public Label CastingCostLabel { get; private set; } = null!;
    public Panel LeftInfoPage { get; private set; } = null!;
    public Label CastingStatusLabel { get; private set; } = null!;
    public Label CastingPointsLabel { get; private set; } = null!;
    public Button CastingButton { get; private set; } = null!;
    public Button Sphere4Button { get; private set; } = null!;
    public Button Sphere3Button { get; private set; } = null!;
    public Button Sphere2Button { get; private set; } = null!;
    public Button Sphere1Button { get; private set; } = null!;
    public Button Sphere5Button { get; private set; } = null!;
    public Button Sphere6Button { get; private set; } = null!;
    public Button Sphere7Button { get; private set; } = null!;
    public Label SpellBookLabel { get; private set; } = null!;
    public Label NameLabel { get; private set; } = null!;
    public Label ManaPoolLabel { get; private set; } = null!;
    public BookWindow Book { get; private set; } = null!;
    public Label NoneCastingLabel { get; private set; } = null!;
    public Panel ResearchPage { get; private set; } = null!;
    public Label ResearchNameLabel { get; private set; } = null!;
    public Label ResearchClassLabel { get; private set; } = null!;
    public Memo ResearchMemo { get; private set; } = null!;
    public Label ResearchCostLabel { get; private set; } = null!;
    public Label ResearchStatusLabel { get; private set; } = null!;
    public Label ResearchNoneLabel { get; private set; } = null!;
    public Panel ResearchPanel { get; private set; } = null!;
    public Label ResearchLabel { get; private set; } = null!;
    public Panel RightInfoPage { get; private set; } = null!;
    public Label ResearchPointsLabel { get; private set; } = null!;
    public Label ResearchManaPoolLabel { get; private set; } = null!;
    public Label ResearchBookLabel { get; private set; } = null!;
    public Button CancelResearchButton { get; private set; } = null!;

    public BookMode Mode { get; set; }
    public BookPageKind PageKind { get; set; }

    /// <summary>The two open pages show four spells each.</summary>
    private const int ShownSpellCount = 8;

    /// <summary>The up cells of the button that leads to the spells of the world, and to the research while the book shows it.</summary>
    private const int GlobalSpellsButtonPicture = 16;
    private const int ResearchButtonPicture = 13;

    private SpellType _spellType;
    // SpellBookCreate sets it.
    private SpellList _spells = null!;

    public int Page { get; set; }

    // The caster, or the leader of the player while the book shows the research. The Show methods set it and Reset clears it.
    [AllowNull]
    private Hero Hero { get; set; }

    private Hero? HeroOrNull => Hero;

    private AbilityActivation? _activation;
    private SpellId? _researchedSpell = null;
    private ExecuteDoneEvent? _done;
    private PlayerMagicEventLog? _event;
    // SpellBookCreate sets it.
    private PlayerSpellPages _playerPages = null!;

    // AoWSpellBook.pas:393
    public void FinishDialog()
    {
        _ = AudioPlayback.PlaySample("SFX\\INT\\BOOKCLSE.WAV");
        ExecuteDoneEvent? done = _done;
        PlayerMagicEventLog? eventValue = _event;
        _done = null;
        _event = null;
        // The dialog stores the callback and its event together.
        done?.Invoke(eventValue!);

        UI.General.Manager.OverlayPriority = 0;
        UI.General.Manager.DrawOverlay = true;
        UI.MagicWindow.Window.IsDrawn = false;
    }

    // AoWSpellBook.pas:405
    public bool ValidateHero()
    {
        if (_activation is not null)
        {
            Hero = _activation.Unit is Hero { IsInPlay: true } hero ? hero : null;
            return HeroOrNull is not null;
        }
        else
        {
            return true;
        }
    }

    // AoWSpellBook.pas:427
    public void Reset()
    {
        _activation = null;

        _spells.Clear();
        Page = 0;
        Hero = null;
        ResearchPage.Visible = true;
        CastingPage.Visible = true;
        GlobalButton.Visible = true;
        ShowUpPicture(GlobalButton, up: GlobalSpellsButtonPicture);
        CombatButton.Visible = true;
        UnitButton.Visible = true;
        InfoButton.Visible = true;
        CurrentPointsLabel.Visible = true;
        CastingPointsMaxLabel.Visible = true;
        SlashLabel.Visible = true;
    }

    // AoWSpellBook.pas:439
    public void SetPageKind(BookPageKind kind)
    {
        PageKind = kind;
        LeftSpellPage.Visible = kind == BookPageKind.SpellList;
        RightSpellPage.Visible = kind == BookPageKind.SpellList;
        LeftInfoPage.Visible = kind == BookPageKind.Information;
        RightInfoPage.Visible = kind == BookPageKind.Information;
        switch (kind)
        {
            case BookPageKind.SpellList:
                int count = _spells.Count;
                NextButton.Visible = count - ((Page + 1) * ShownSpellCount) > 0;
                PreviousButton.Visible = Page != 0;
                break;
            case BookPageKind.Information:
                NextButton.Visible = false;
                PreviousButton.Visible = false;
                break;
            default:
                break;
        }
    }

    // AoWSpellBook.pas:582
    public void UpdateSpellPages()
    {
        if (ValidateHero())
        {
            switch (Mode)
            {
                case BookMode.Research:
                case BookMode.Researched:
                    _spells.Clear();
                    UI.Engine.StrategicMap.Players[UI.Engine.StrategicMap.SeatedPlayer].MagicControl.ListResearchSpells(_spells, spellTypes: SpellTypes.Combat | SpellTypes.Unit | SpellTypes.Global);
                    _spells.SortOnLevel();
                    string researchSpell = UI.Engine.TranslateResourceString(s_researchSpellText);
                    LeftHeaderLabel.Text = researchSpell;
                    RightHeaderLabel.Text = researchSpell;
                    break;
                case BookMode.WorldCasting:
                    {
                        _spells.Clear();
                        UI.Engine.StrategicMap.Players[UI.Engine.StrategicMap.SeatedPlayer].MagicControl.ListSpells(_spells, spellTypes: _spellType.ToFlag());
                        _spells.SortOnLevel();
                        string spellTypeText = UI.Engine.TranslateResourceString(GameTables.SpellTypeTexts[(int)_spellType]);
                        string header = AbilityRules.Format(UI.Engine.TranslateResourceString(s_castSpellFormat), arguments: [spellTypeText]);
                        LeftHeaderLabel.Text = header;
                        RightHeaderLabel.Text = header;
                        break;
                    }
                case BookMode.CombatCasting:
                    {
                        _spells.Clear();
                        UI.Engine.StrategicMap.Players[UI.Engine.CombatMap.SeatedPlayer].MagicControl.ListSpells(_spells, spellTypes: _spellType.ToFlag());
                        _spells.SortOnLevel();
                        string spellTypeText = UI.Engine.TranslateResourceString(GameTables.SpellTypeTexts[(int)_spellType]);
                        string header = AbilityRules.Format(UI.Engine.TranslateResourceString(s_castSpellFormat), arguments: [spellTypeText]);
                        LeftHeaderLabel.Text = header;
                        RightHeaderLabel.Text = header;
                        break;
                    }
                default:
                    break;
            }

            for (int spellIndex = _spells.Count - 1; spellIndex >= 0; spellIndex--)
            {
                // The list has no empty slot below its count.
                bool condition = _spells[spellIndex] is CombatSpell;
                if (condition)
                {
                    Spell spell = _spells[spellIndex]!;
                    condition = spell.BattleEffect == BattleEffectType.None;
                }

                if (condition)
                {
                    _spells.Delete(spellIndex);
                }
            }

            Spell? spellSpell = _spells[Page * ShownSpellCount];
            ShowSpellEntry(spellSpell, panel: Spell1Panel, button: Spell1Button, name: Spell1SpellLabel, spellClass: Spell1ClassLabel, cost: Spell1CostLabel, memo: Spell1Memo, icon: Spell1Icon);
            spellSpell = _spells[(Page * ShownSpellCount) + 1];
            ShowSpellEntry(spellSpell, panel: Spell2Panel, button: Spell2Button, name: Spell2SpellLabel, spellClass: Spell2ClassLabel, cost: Spell2CostLabel, memo: Spell2Memo, icon: Spell2Icon);
            spellSpell = _spells[(Page * ShownSpellCount) + 2];
            ShowSpellEntry(spellSpell, panel: Spell3Panel, button: Spell3Button, name: Spell3SpellLabel, spellClass: Spell3ClassLabel, cost: Spell3CostLabel, memo: Spell3Memo, icon: Spell3Icon);
            spellSpell = _spells[(Page * ShownSpellCount) + 3];
            ShowSpellEntry(spellSpell, panel: Spell4Panel, button: Spell4Button, name: Spell4SpellLabel, spellClass: Spell4ClassLabel, cost: Spell4CostLabel, memo: Spell4Memo, icon: Spell4Icon);
            spellSpell = _spells[(Page * ShownSpellCount) + 4];
            ShowSpellEntry(spellSpell, panel: Spell5Panel, button: Spell5Button, name: Spell5SpellLabel, spellClass: Spell5ClassLabel, cost: Spell5CostLabel, memo: Spell5Memo, icon: Spell5Icon);
            spellSpell = _spells[(Page * ShownSpellCount) + 5];
            ShowSpellEntry(spellSpell, panel: Spell6Panel, button: Spell6Button, name: Spell6SpellLabel, spellClass: Spell6ClassLabel, cost: Spell6CostLabel, memo: Spell6Memo, icon: Spell6Icon);
            spellSpell = _spells[(Page * ShownSpellCount) + 6];
            ShowSpellEntry(spellSpell, panel: Spell7Panel, button: Spell7Button, name: Spell7SpellLabel, spellClass: Spell7ClassLabel, cost: Spell7CostLabel, memo: Spell7Memo, icon: Spell7Icon);
            spellSpell = _spells[(Page * ShownSpellCount) + 7];
            ShowSpellEntry(spellSpell, panel: Spell8Panel, button: Spell8Button, name: Spell8SpellLabel, spellClass: Spell8ClassLabel, cost: Spell8CostLabel, memo: Spell8Memo, icon: Spell8Icon);
            if (Mode == BookMode.WorldCasting)
            {
                StrategicMap strategicMap = UI.Engine.StrategicMap;
                _playerPages.Remember(PlayerIdExtensions.ToOriginal(strategicMap.SeatedPlayer), spellType: _spellType, page: Page);
            }

            if (PageKind == BookPageKind.SpellList)
            {
                int count = _spells.Count;
                NextButton.Visible = count - ((Page + 1) * ShownSpellCount) > 0;
                PreviousButton.Visible = Page != 0;
            }
        }
        else
        {
            Book.Visible = false;
        }
    }

    // AoWSpellBook.pas:691
    public void UpdateInfoPages()
    {
        if (ValidateHero())
        {
            sbyte playerNumber = Mode == BookMode.CombatCasting ? (sbyte)PlayerIdExtensions.ToOriginal(UI.Engine.CombatMap.SeatedPlayer) : (sbyte)PlayerIdExtensions.ToOriginal(UI.Engine.StrategicMap.SeatedPlayer);

            // Every player above the independents has a leader, and a leader that fell stays with his player.
            Leader leader = UI.Engine.StrategicMap.Players[playerNumber].Leader!;
            for (int sphereIndex = 0; sphereIndex <= 6; sphereIndex++)
            {
                // The loop runs over the seven buttons, so the last arm is index 6.
                Button button = sphereIndex switch
                {
                    0 => Sphere1Button,
                    1 => Sphere2Button,
                    2 => Sphere3Button,
                    3 => Sphere4Button,
                    4 => Sphere5Button,
                    5 => Sphere6Button,
                    _ => Sphere7Button,
                };
                if (sphereIndex < leader.SphereCount)
                {
                    button.Visible = true;
                    switch ((int)leader.GetSpheres(sphereIndex) & 0b0111_1111)
                    {
                        case (int)MagicSphere.Life:
                            ShowUpPicture(button, up: UIGraphics.LifeSphereButton);
                            break;
                        case (int)MagicSphere.Fire:
                            ShowUpPicture(button, up: UIGraphics.FireSphereButton);
                            break;
                        case (int)MagicSphere.Earth:
                            ShowUpPicture(button, up: UIGraphics.EarthSphereButton);
                            break;
                        case (int)MagicSphere.Air:
                            ShowUpPicture(button, up: UIGraphics.AirSphereButton);
                            break;
                        case (int)MagicSphere.Water:
                            ShowUpPicture(button, up: UIGraphics.WaterSphereButton);
                            break;
                        case (int)MagicSphere.Death:
                            ShowUpPicture(button, up: UIGraphics.DeathSphereButton);
                            break;
                        default:
                            break;
                    }
                }
                else
                {
                    // The seven buttons are all that the loop counts.
                    button.Visible = false;
                }
            }

            NameLabel.Text = Hero.HeroName;
            Player? player = UI.Engine.StrategicMap.Players[playerNumber];
            string manaPool = UI.Engine.TranslateResourceString(s_manaPoolText);
            ManaPoolLabel.Text = $"{manaPool}: {player.MagicControl.Mana.ToString(CultureInfo.InvariantCulture)}";
            int castingPoints = Hero.CastingPoints;
            string castingPointsText = UI.Engine.TranslateResourceString(GameText.CastingPointsText);
            int castingPointsMax = Hero.GetCastingPointsMax();
            CastingPointsLabel.Text = $"{castingPointsText}: {castingPoints.ToString(CultureInfo.InvariantCulture)}/{castingPointsMax.ToString(CultureInfo.InvariantCulture)}";
            ResearchManaPoolLabel.Text = ManaPoolLabel.Text;
            int netPowerToResearch = UI.Engine.StrategicMap.Players[playerNumber].MagicControl.GetNetPowerToResearch();
            string researchPoints = UI.Engine.TranslateResourceString(s_researchPointsText);
            ResearchPointsLabel.Text = $"{researchPoints}: {netPowerToResearch.ToString(CultureInfo.InvariantCulture)}";
            Spell? spell;
            if (Mode is BookMode.Research or BookMode.Researched)
            {
                CurrentPointsLabel.Text = "";
                CastingPointsMaxLabel.Text = "";
                SpellBookLabel.Visible = false;
                ResearchBookLabel.Visible = true;
                CastingPage.Visible = false;
                PlayerMagicControl control = UI.Engine.StrategicMap.Players[playerNumber].MagicControl;
                if (control.ResearchSpellId is not null)
                {
                    ResearchPanel.Visible = true;
                    ResearchNoneLabel.Visible = false;
                    spell = UI.Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(control.ResearchSpellId))];
                    string currentlyResearching = UI.Engine.TranslateResourceString(s_currentlyResearchingText);
                    ResearchLabel.Text = $"{currentlyResearching}:";
                    ResearchMemo.Items = spell.SpellText;
                    ResearchNameLabel.Text = spell.SpellName;
                    string magicSphere = UI.Engine.TranslateResourceString(GameTables.MagicSphereTexts[(int)spell.MagicSphere]);
                    string level = UI.Engine.TranslateResourceString(GameText.LevelText);
                    ResearchClassLabel.Text = $"{magicSphere}, {level} {spell.SpellLevel.ToString(CultureInfo.InvariantCulture)}";
                    int castingMana = Hero.CastingMana(spell);
                    string castingCost = UI.Engine.TranslateResourceString(GameText.CastingCostText);
                    string mana = UI.Engine.TranslateResourceString(GameText.ManaText);
                    ResearchCostLabel.Text = $"{castingCost}: {castingMana.ToString(CultureInfo.InvariantCulture)} {mana}";
                    if (control.GetResearchTurnsLeft() < PlayerMagicControl.UnavailableResearchTurns)
                    {
                        string formatTurnsLeftString = DurationText.FormatTurnsLeftString(UI.Engine, turns: control.GetResearchTurnsLeft());
                        ResearchStatusLabel.Text = formatTurnsLeftString;
                    }
                    else
                    {
                        string format = AbilityRules.Format(UI.Engine.TranslateResourceString(GameText.TurnsFormat), arguments: [Cp1252.Byte('?')]);
                        ResearchStatusLabel.Text = format;
                    }

                    string cancel = UI.Engine.TranslateResourceString(GameText.CancelText);
                    CancelResearchButton.Text = cancel;
                    ResearchStatusLabel.Visible = true;
                }
                else
                {
                    if (Mode == BookMode.Researched)
                    {
                        ResearchPanel.Visible = true;
                        ResearchNoneLabel.Visible = false;
                        spell = UI.Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(_researchedSpell))];
                        string researched = UI.Engine.TranslateResourceString(s_researchedText);
                        ResearchLabel.Text = $"{researched}:";
                        ResearchMemo.Items = spell.SpellText;
                        ResearchNameLabel.Text = spell.SpellName;
                        string magicSphere = UI.Engine.TranslateResourceString(GameTables.MagicSphereTexts[(int)spell.MagicSphere]);
                        string level = UI.Engine.TranslateResourceString(GameText.LevelText);
                        ResearchClassLabel.Text = $"{magicSphere}, {level} {spell.SpellLevel.ToString(CultureInfo.InvariantCulture)}";
                        string castingCost = UI.Engine.TranslateResourceString(GameText.CastingCostText);
                        string mana = UI.Engine.TranslateResourceString(GameText.ManaText);
                        ResearchCostLabel.Text = $"{castingCost}: {spell.CastingManaWithOriginalSlip.ToString(CultureInfo.InvariantCulture)} {mana}";
                        ResearchStatusLabel.Visible = false;
                        string research = UI.Engine.TranslateResourceString(s_researchText);
                        CancelResearchButton.Text = research;
                        string researchNewSpell = UI.Engine.TranslateResourceString(s_researchNewSpellText);
                        CancelResearchButton.ToolTipText.Text = researchNewSpell;
                    }
                    else
                    {
                        ResearchPanel.Visible = false;
                        ResearchNoneLabel.Visible = true;
                        string research = UI.Engine.TranslateResourceString(s_researchText);
                        CancelResearchButton.Text = research;
                        string cancelSpellResearch = UI.Engine.TranslateResourceString(s_cancelSpellResearchText);
                        CancelResearchButton.ToolTipText.Text = cancelSpellResearch;
                    }
                }
            }
            else
            {
                if (Mode is BookMode.WorldCasting or BookMode.CombatCasting)
                {
                    int fHeroCastingPoints = Hero.CastingPoints;
                    CurrentPointsLabel.Text = fHeroCastingPoints.ToString(CultureInfo.InvariantCulture);
                    int fHeroCastingPointsMax = Hero.GetCastingPointsMax();
                    CastingPointsMaxLabel.Text = fHeroCastingPointsMax.ToString(CultureInfo.InvariantCulture);
                    SpellBookLabel.Visible = true;
                    ResearchBookLabel.Visible = false;
                    ResearchPage.Visible = false;
                    if (Hero.Casting())
                    {
                        NoneCastingLabel.Visible = false;
                        spell = UI.Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(Hero.CastingSpellId))];
                        CastingSpellLabel.Text = spell.SpellName;
                        string magicSphere = UI.Engine.TranslateResourceString(GameTables.MagicSphereTexts[(int)spell.MagicSphere]);
                        string level = UI.Engine.TranslateResourceString(GameText.LevelText);
                        CastingClassLabel.Text = $"{magicSphere}, {level} {spell.SpellLevel.ToString(CultureInfo.InvariantCulture)}";
                        string castingCost = UI.Engine.TranslateResourceString(GameText.CastingCostText);
                        string mana = UI.Engine.TranslateResourceString(GameText.ManaText);
                        CastingCostLabel.Text = $"{castingCost}: {Hero.CastingProgress.ToString(CultureInfo.InvariantCulture)} {mana}";
                        CastingMemo.Items = spell.SpellText;
                        // The original prints -1 for a hero without casting points (AoWSpellBook.pas:460).
                        string formatTurnsLeftString = DurationText.FormatTurnsLeftString(UI.Engine, turns: Hero.CastingTurnsLeft() ?? -1);
                        CastingStatusLabel.Text = $"({formatTurnsLeftString})";
                        CastingPanel.Visible = true;
                        if (Hero.CastingReady())
                        {
                            CastingButton.Visible = true;
                            string castingReady = UI.Engine.TranslateResourceString(s_castingReadyText);
                            CastingStatusLabel.Text = castingReady;
                        }
                        else
                        {
                            CastingButton.Visible = false;
                            CastingStatusLabel.Text = $"({formatTurnsLeftString})";
                        }
                    }
                    else
                    {
                        CastingPanel.Visible = false;
                        NoneCastingLabel.Visible = true;
                    }
                }
                else
                {
                    CastingPanel.Visible = false;
                    NoneCastingLabel.Visible = true;
                }
            }
        }
    }

    // AoWSpellBook.pas:638
    public void ShowSpellEntry(Spell? spell, Panel panel, Button button, Label name, Label spellClass, Label cost, Memo memo, Image icon)
    {
        if (spell is not null)
        {
            panel.Visible = true;
            name.Text = spell.SpellName;
            spellClass.Text = $"{UI.Engine.TranslateResourceString(GameTables.MagicSphereTexts[(int)spell.MagicSphere])}, {UI.Engine.TranslateResourceString(GameText.LevelText)} {spell.SpellLevel.ToString(CultureInfo.InvariantCulture)}";
            if (Mode == BookMode.Research)
            {
                if (spell.SpellControlTypes == SpellControlTypes.Global)
                {
                    string global = UI.Engine.TranslateResourceString(GameTables.GlobalText);
                    spellClass.Text = $"{spellClass.Text}, {global}";
                }
                else
                {
                    if (spell.SpellControlTypes == SpellControlTypes.Combat)
                    {
                        string combat = UI.Engine.TranslateResourceString(GameTables.CombatText);
                        spellClass.Text = $"{spellClass.Text}, {combat}";
                    }
                    else
                    {
                        if (spell.SpellControlTypes == (SpellControlTypes.Global | SpellControlTypes.Combat))
                        {
                            string global = UI.Engine.TranslateResourceString(GameTables.GlobalText);
                            string combat = UI.Engine.TranslateResourceString(GameTables.CombatText);
                            spellClass.Text = $"{spellClass.Text}, {global}/{combat}";
                        }
                    }
                }
            }

            memo.Items = spell.SpellText;
            if (HeroOrNull is null)
            {
                cost.Text = AbilityRules.Format(UI.Engine.TranslateResourceString(s_costFormat), arguments: [spell.CastingManaWithOriginalSlip]);
            }
            else
            {
                int castingMana = Hero.CastingMana(spell);
                cost.Text = AbilityRules.Format(UI.Engine.TranslateResourceString(s_costFormat), arguments: [castingMana]);
            }

            // Only the battle book asks, and only for a combat spell while the hero prepares no other cast.
            Verdict? castVerdict = Mode == BookMode.CombatCasting && spell.SpellControlTypes.Contains(SpellControlTypes.Combat) && !Hero.Casting()
                ? Hero.CanCastSpellInstantly(spell.SpellId, mana: spell.CastingManaWithOriginalSlip)
                : null;
            if ((Mode == BookMode.WorldCasting && (!spell.SpellControlTypes.Contains(SpellControlTypes.Global) || Hero.Casting())) || (Mode == BookMode.CombatCasting && castVerdict is not { IsAllowed: true }) || (Mode == BookMode.Research && UI.Engine.StrategicMap.Players[UI.Engine.StrategicMap.SeatedPlayer].MagicControl.ResearchSpellId is not null))
            {
                memo.TextColor = new Color(76, 76, 76);
                name.TextColor = new Color(76, 76, 76);
                spellClass.TextColor = new Color(76, 76, 76);
                cost.TextColor = new Color(76, 76, 76);
                button.Visible = false;
                icon.Tag |= 0b0001_0000;
            }
            else
            {
                memo.TextColor = new Color(60, 36, 19);
                name.TextColor = new Color(60, 36, 19);
                spellClass.TextColor = new Color(52, 39, 90);
                cost.TextColor = new Color(52, 39, 90);
                button.Visible = true;
                icon.Tag &= 0xF;
            }

            if (Mode == BookMode.CombatCasting && !button.Visible && castVerdict?.Text is { Length: > 0 } reason && !GateSwitches.EmulateOriginalBugs)
            {
                // A battle has no later turn for a cast in preparation. After the price, the line of the grey entry
                // says why the hero cannot cast the spell, in the words of a refused cast. The line has no room for
                // the upkeep too (deviations.md section 156).
                cost.Text = $"{cost.Text} {reason}";
                return;
            }

            if (spell.ManaUpkeep > 0)
            {
                string format = AbilityRules.Format(UI.Engine.TranslateResourceString(GameText.UpkeepFormat), arguments: [spell.ManaUpkeep]);
                cost.Text = $"{cost.Text} {format}";
            }

            int turns;
            if (Mode is BookMode.WorldCasting or BookMode.CombatCasting)
            {
                turns = Hero.CastingTurns(spell);
                string duration = turns == 0
                    ? UI.Engine.TranslateResourceString(s_instantText)
                    : AbilityRules.Format(UI.Engine.TranslateResourceString(s_turnsFormat), arguments: [turns.ToString(CultureInfo.InvariantCulture)]);

                cost.Text = $"{cost.Text} {duration}";
            }
            else
            {
                if (Mode is BookMode.Research or BookMode.Researched)
                {
                    StrategicMap strategicMap = UI.Engine.StrategicMap;
                    PlayerMagicControl control = strategicMap.Players[strategicMap.SeatedPlayer].MagicControl;
                    turns = control.ResearchTurns(control.GetNetPowerToResearch(), points: spell.ResearchCost);
                    if (turns < PlayerMagicControl.UnavailableResearchTurns)
                    {
                        string format = AbilityRules.Format(UI.Engine.TranslateResourceString(s_turnsFormat), arguments: [turns.ToString(CultureInfo.InvariantCulture)]);
                        cost.Text = $"{cost.Text} {format}";
                    }
                    else
                    {
                        string format = AbilityRules.Format(UI.Engine.TranslateResourceString(GameText.TurnsFormat), arguments: [Cp1252.Byte('?')]);
                        cost.Text = $"{cost.Text} {format}";
                    }
                }
            }
        }
        else
        {
            panel.Visible = false;
        }
    }

    // AoWSpellBook.pas:455
    public void SelectSpell(Spell? spell)
    {
        if (ValidateHero())
        {
            // Only an entry with a spell shows its button.
            switch (Mode)
            {
                case BookMode.Research:
                case BookMode.Researched:
                    if (UI.Engine.StrategicMap.Players[UI.Engine.StrategicMap.SeatedPlayer].MagicControl.ResearchSpell(spell!.SpellId))
                    {
                        if (_event is null || _event.Mode != PlayerMagicEventLog.EventMode.StartResearch)
                        {
                            Mode = BookMode.Research;
                            InfoBtnClick();
                        }
                        else
                        {
                            Book.Visible = false;
                        }
                    }

                    break;
                case BookMode.WorldCasting:
                    if (Hero.CastingPoints >= spell!.CastingManaWithOriginalSlip || UI.Engine.StrategicMap.Players[Hero.Player].MagicControl.CanCheat)
                    {
                        if (UI.Engine.StrategicMap.WarnUnlessAllowed(Hero.CastSpell(spell.SpellId)))
                        {
                            Book.Visible = false;
                        }
                    }
                    else
                    {
                        if (UI.Engine.StrategicMap.WarnUnlessAllowed(Hero.CastSpell(spell.SpellId)))
                        {
                            InfoBtnClick();
                        }
                    }

                    break;
                case BookMode.CombatCasting:
                    if (UI.Engine.CombatMap.WarnUnlessAllowed(Hero.CastCombatSpell(spell!.SpellId)))
                    {
                        Book.Visible = false;
                    }

                    break;
                default:
                    break;
            }
        }
        else
        {
            Book.Visible = false;
        }
    }

    // AoWSpellBook.pas:415
    public void PlayerChanged(PlayerId? player)
    {
        if (Book.Visible && player == UI.Engine.StrategicMap.SeatedPlayer)
        {
            UpdateSpellPages();
            UpdateInfoPages();
        }
    }

    // AoWSpellBook.pas:421
    public void UnitChanged(Troop unit)
    {
        if (Book.Visible && (unit is null || (Mode is BookMode.WorldCasting or BookMode.CombatCasting && unit == Hero)))
        {
            UpdateSpellPages();
            UpdateInfoPages();
        }
    }

    // AoWSpellBook.pas:488
    public void ShowResearch()
    {
        Reset();
        CastingPointsMaxLabel.Visible = false;
        CurrentPointsLabel.Visible = false;
        SlashLabel.Visible = false;
        ShowUpPicture(GlobalButton, up: ResearchButtonPicture);
        CombatButton.Visible = false;
        UnitButton.Visible = false;
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap.Players[strategicMap.SeatedPlayer].MagicControl.ResearchSpellId is not null)
        {
            SetPageKind(BookPageKind.Information);
        }
        else
        {
            SetPageKind(BookPageKind.SpellList);
        }

        Mode = BookMode.Research;
        _spellType = SpellType.Global;
        Page = 0;
        StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
        Hero = engineStrategicMap.Players[engineStrategicMap.SeatedPlayer].Leader;
        UpdateSpellPages();
        UpdateInfoPages();
        ShowBook();
    }

    // AoWSpellBook.pas:501
    public void ShowResearchEvent(PlayerMagicEventLog eventValue, ExecuteDoneEvent? done)
    {
        EventWindows.CloseForNextLog(Book, holdsLog: () => _event is not null, finish: FinishDialog);
        _event = eventValue;
        _done = done;
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap.Players[strategicMap.SeatedPlayer].MagicControl.ResearchSpellId is null)
        {
            Reset();
            ShowUpPicture(GlobalButton, up: ResearchButtonPicture);
            CombatButton.Visible = false;
            UnitButton.Visible = false;
            _researchedSpell = null;
            SetPageKind(BookPageKind.SpellList);
            Mode = BookMode.Research;
            _spellType = SpellType.Global;
            Page = 0;
            StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
            Hero = engineStrategicMap.Players[engineStrategicMap.SeatedPlayer].Leader;
            UpdateSpellPages();
            UpdateInfoPages();
            ShowBook();
            UI.Engine.StrategicMap.TutorialControl.ShowMessage(51, immediate: true, onceOnly: true);
        }
        else
        {
            ShowResearch();
        }
    }

    // AoWSpellBook.pas:518
    public void ShowResearchedEvent(PlayerMagicEventLog eventValue, ExecuteDoneEvent? done)
    {
        EventWindows.CloseForNextLog(Book, holdsLog: () => _event is not null, finish: FinishDialog);
        _event = eventValue;
        _done = done;
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap.Players[strategicMap.SeatedPlayer].MagicControl.ResearchSpellId is null)
        {
            Reset();
            _researchedSpell = eventValue.SpellId;
            SetPageKind(BookPageKind.Information);
            Mode = BookMode.Researched;
            _spellType = SpellType.Global;
            Page = 0;
            StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
            Hero = engineStrategicMap.Players[engineStrategicMap.SeatedPlayer].Leader;
            UpdateSpellPages();
            UpdateInfoPages();
            ShowBook();
        }
        else
        {
            ShowResearch();
        }
    }

    // AoWSpellBook.pas:531
    public void ShowCasting(AbilityActivation activation)
    {
        Reset();
        _activation = activation;
        Book.HasSubject = ValidateHero;
        Mode = BookMode.WorldCasting;
        if (ValidateHero())
        {
            StrategicMap strategicMap = UI.Engine.StrategicMap;
            PlayerSpellPages.PlayerSpellPage stored = _playerPages.Recall(PlayerIdExtensions.ToOriginal(strategicMap.SeatedPlayer));
            _spellType = stored.SpellType;
            Page = stored.Page;
            if (Hero.Casting())
            {
                SetPageKind(BookPageKind.Information);
            }
            else
            {
                _spells.Clear();
                StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
                engineStrategicMap.Players[engineStrategicMap.SeatedPlayer].MagicControl.ListSpells(_spells, spellTypes: _spellType.ToFlag());
                if (_spells.Count == 0 || _spells.Count <= Page * ShownSpellCount)
                {
                    Page = 0;
                    _spells.Clear();
                    _spellType = SpellType.Global + 1;
                    while (_spells.Count == 0 && _spellType != SpellType.Combat)
                    {
                        _spellType -= 1;
                        engineStrategicMap.Players[engineStrategicMap.SeatedPlayer].MagicControl.ListSpells(_spells, spellTypes: _spellType.ToFlag());
                    }
                }

                SetPageKind(BookPageKind.SpellList);
            }

            UpdateSpellPages();
            UpdateInfoPages();
            ShowBook();
        }
        else
        {
            Book.Visible = false;
            Reset();
        }
    }

    // AoWSpellBook.pas:559
    public void ShowCombatCasting(AbilityActivation activation)
    {
        Reset();
        _activation = activation;
        Book.HasSubject = ValidateHero;
        Mode = BookMode.CombatCasting;
        if (ValidateHero())
        {
            GlobalButton.Visible = true;
            if (Hero.Casting())
            {
                SetPageKind(BookPageKind.Information);
            }
            else
            {
                _spells.Clear();
                _spellType = SpellType.Global + 1;
                while (_spells.Count == 0 && _spellType != SpellType.Combat)
                {
                    _spellType -= 1;
                    UI.Engine.StrategicMap.Players[UI.Engine.CombatMap.SeatedPlayer].MagicControl.ListSpells(_spells, spellTypes: _spellType.ToFlag());
                }

                SetPageKind(BookPageKind.SpellList);
            }

            _spellType = SpellType.Combat;
            Page = 0;
            UpdateSpellPages();
            UpdateInfoPages();
            ShowBook();
        }
        else
        {
            Book.Visible = false;
            Reset();
        }
    }

    public void ForgetPages() => _playerPages?.Clear();

    // AoWSpellBook.pas:197
    public void SpellBookCreate()
    {
        _spells = new SpellList();
        _playerPages = new PlayerSpellPages();
    }

    // AoWSpellBook.pas:214
    public void CancelClick()
    {
        if (UI.Engine.StrategicMap.CombatMap is not null && UI.General.CombatUnit is not null)
        {
            _ = UI.General.CombatUnit.SelectAbility(-1);
        }

        UI.General.PlayButtonSound(ButtonSound.Click);
        Book.Visible = false;
    }

    // AoWSpellBook.pas:222
    public void NextBtnClick()
    {
        Page += 1;
        UpdateSpellPages();
        Book.StartAnimation(PageTurnMode.Left);
        Book.PageTurn.Speed = 25;
        _ = AudioPlayback.PlaySample("Sfx\\Int\\Pagef1.wav");
    }

    // AoWSpellBook.pas:229
    public void PrevBtnClick()
    {
        Page -= 1;
        UpdateSpellPages();
        Book.StartAnimation(PageTurnMode.Right);
        Book.PageTurn.Speed = 25;
        _ = AudioPlayback.PlaySample("Sfx\\Int\\Pagef1.wav");
    }

    // AoWSpellBook.pas:236
    public void SpellIconDraw(Image sender, LockedSurface lockedSurface, int slot)
    {
        int index = (Page * ShownSpellCount) + slot;
        if (index >= 0 && index < _spells.Count)
        {
            // The test above keeps the index below the count.
            if (_spells[index]!.CastImages.ItemOrNull(UIGraphics.SpellCastIcon) is not null)
            {
                Image image = sender;
                int x = image.Window.AbsoluteLeft;
                int y = image.Window.AbsoluteTop;
                _ = _spells[index]!.CastImages.Show(UIGraphics.SpellCastIcon, image.WinLeft + x, image.WinTop + y, frame: 0, lockedSurface);
            }
        }
    }

    // AoWSpellBook.pas:249
    public void SpellButtonClick(int slot) => SelectSpell(_spells[(Page * ShownSpellCount) + slot]);

    // AoWSpellBook.pas:254
    public void GlobalBtnClick()
    {
        if (_spellType != SpellType.Global || Page != 0 || PageKind != BookPageKind.SpellList)
        {
            if (PageKind == BookPageKind.Information)
            {
                Book.StartAnimation(PageTurnMode.Left);
            }
            else
            {
                Book.StartAnimation(PageTurnMode.Right);
            }

            _ = AudioPlayback.PlaySample("Sfx\\Int\\Pagef1.wav");
            _spellType = SpellType.Global;
            Page = 0;
            UpdateSpellPages();
            SetPageKind(BookPageKind.SpellList);
        }
    }

    // AoWSpellBook.pas:264
    public void UnitBtnClick()
    {
        if (_spellType != SpellType.Unit || Page != 0 || PageKind != BookPageKind.SpellList)
        {
            if (PageKind == BookPageKind.Information || _spellType == SpellType.Global)
            {
                Book.StartAnimation(PageTurnMode.Left);
            }
            else
            {
                Book.StartAnimation(PageTurnMode.Right);
            }

            _ = AudioPlayback.PlaySample("Sfx\\Int\\Pagef1.wav");
            _spellType = SpellType.Unit;
            Page = 0;
            UpdateSpellPages();
            SetPageKind(BookPageKind.SpellList);
        }
    }

    // AoWSpellBook.pas:275
    public void CombatBtnClick()
    {
        if (_spellType != SpellType.Combat || Page != 0 || PageKind != BookPageKind.SpellList)
        {
            Book.StartAnimation(PageTurnMode.Left);
            _ = AudioPlayback.PlaySample("Sfx\\Int\\Pagef1.wav");
            _spellType = SpellType.Combat;
            Page = 0;
            UpdateSpellPages();
            SetPageKind(BookPageKind.SpellList);
        }
    }

    // AoWSpellBook.pas:285
    public void InfoBtnClick()
    {
        if (PageKind != BookPageKind.Information)
        {
            Book.StartAnimation(PageTurnMode.Right);
            _ = AudioPlayback.PlaySample("Sfx\\Int\\Pagef1.wav");
            SetPageKind(BookPageKind.Information);
        }
    }

    // AoWSpellBook.pas:295
    public void CastingBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (ValidateHero())
        {
            switch (Mode)
            {
                case BookMode.WorldCasting:
                    if (UI.Engine.StrategicMap.WarnUnlessAllowed(Hero.CastSpell(SpellId.FromInt32(SpellIdExtensions.ToOriginal(Hero.CastingSpellId)))))
                    {
                        Book.Visible = false;
                    }

                    break;
                case BookMode.CombatCasting:
                    SelectSpell(UI.Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(Hero.CastingSpellId))]);
                    break;
                case BookMode.Research:
                case BookMode.Researched:
                default:
                    break;
            }
        }
    }

    // AoWSpellBook.pas:309
    public void CancelCastingBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (ValidateHero())
        {
            _ = Hero.CancelCasting();
        }
    }

    // AoWSpellBook.pas:315
    public void FaceDraw(Image sender, LockedSurface lockedSurface)
    {
        Rect faceRectangle = new(LeftInfoPage.AbsoluteLeft + sender.WinLeft, LeftInfoPage.AbsoluteTop + sender.WinTop, LeftInfoPage.AbsoluteLeft + sender.WinLeft + sender.WinWidth, LeftInfoPage.AbsoluteTop + sender.WinTop + sender.WinHeight);

        HeroOrNull?.GetFace()?.ShowStretched(faceRectangle, lockedSurface);
    }

    // AoWSpellBook.pas:325
    public void ResearchIcnDraw(Control sender, LockedSurface lockedSurface)
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        Player? player = strategicMap.Players[strategicMap.SeatedPlayer];
        GamePack gamePack = UI.Engine.GamePack;
        Spell? spell = player.MagicControl.ResearchSpellId is SpellId researchSpellId
            ? gamePack.SpellControl[researchSpellId]
            : null;
        if (spell is null && Mode == BookMode.Researched && _researchedSpell is SpellId researchedSpellId)
        {
            spell = gamePack.SpellControl[researchedSpellId];
        }

        if (spell is not null)
        {
            int x = sender.Window.AbsoluteLeft;
            _ = spell.CastImages.Show(UIGraphics.SpellCastIcon, sender.WinLeft + x, sender.Window.AbsoluteTop + sender.WinTop, frame: 0, lockedSurface);
        }
    }

    // AoWSpellBook.pas:337
    public void CastingIcnDraw(Control sender, LockedSurface lockedSurface)
    {
        if (HeroOrNull is not null)
        {
            if (Hero.Casting())
            {
                Spell? spell = UI.Engine.GamePack.SpellControl.FindSpell(SpellId.FromInt32(SpellIdExtensions.ToOriginal(Hero.CastingSpellId)));
                if (spell is not null)
                {
                    int x = sender.Window.AbsoluteLeft;
                    _ = spell.CastImages.Show(UIGraphics.SpellCastIcon, sender.WinLeft + x, sender.Window.AbsoluteTop + sender.WinTop, frame: 0, lockedSurface);
                }
            }
        }
    }

    // AoWSpellBook.pas:352
    public void CancelResearchBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (ValidateHero())
        {
            StrategicMap strategicMap = UI.Engine.StrategicMap;
            PlayerMagicControl control = strategicMap.Players[strategicMap.SeatedPlayer].MagicControl;
            if (control.ResearchSpellId is not null)
            {
                _ = control.ResearchSpell(null);
            }
            else
            {
                GlobalBtnClick();
            }
        }
    }

    // AoWSpellBook.pas:363
    public void Sel1Click() => UI.General.PlayButtonSound(ButtonSound.Click);

    // AoWSpellBook.pas:366
    public void DlgHide() => FinishDialog();

    // AoWSpellBook.pas:369
    public void DlgUpdate()
    {
        if (Book.Visible)
        {
            if (!ValidateHero())
            {
                Book.Visible = false;
            }
        }
    }

    // AoWSpellBook.pas:375
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            if (UI.Engine.StrategicMap.CombatMap is not null && UI.General.CombatUnit is not null)
            {
                _ = UI.General.CombatUnit.SelectAbility(-1);
            }

            Book.Visible = false;
        }
    }

    // AoWSpellBook.pas:385. The host surfaces reside in system memory.
    public void ShowBook()
    {
        UI.General.Manager.OverlayPriority = WindowManager.ModalOverlayPriority;
        Book.Visible = true;
    }

    private static readonly string s_cancelSpellResearchText = "Cancels current spell research";
    private static readonly string s_castSpellFormat = "Cast %s Spell";
    private static readonly string s_castingReadyText = "Casting Ready";
    private static readonly string s_costFormat = "Cost: %d";
    private static readonly string s_currentlyResearchingText = "Currently Researching";
    private static readonly string s_instantText = "Instant";
    private static readonly string s_manaPoolText = "Mana Pool";
    private static readonly string s_researchNewSpellText = "Research new spell";
    private static readonly string s_researchPointsText = "Research Points";
    private static readonly string s_researchText = "Research";
    private static readonly string s_researchSpellText = "Research Spell";
    private static readonly string s_researchedText = "Researched";
    private static readonly string s_turnsFormat = "Turns: %s";

    // The down cell is the next index, and the lit cell follows it.
    private static void ShowUpPicture(Button button, int up)
    {
        button.ImageLibraryIndexDown = up + 1;
        button.ImageLibraryIndexLit = up + UIGraphics.SphereButtonLitOffset;
        button.ImageLibraryIndexUp = up;
    }

    /// <summary>What the book is open for.</summary>
    public enum BookMode
    {
        WorldCasting = 0,
        CombatCasting = 1,
        Research = 2,

        /// <summary>The research has found a spell, and no new one is chosen.</summary>
        Researched = 3,
    }

    /// <summary>What the open pages show.</summary>
    public enum BookPageKind
    {
        Information = 0,
        SpellList = 1,
    }
}
