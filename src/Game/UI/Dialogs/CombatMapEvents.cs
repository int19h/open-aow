// Translated from aowTCMapEvents.pas.
using System.Globalization;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Draw;

using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class CombatMapEvents(UIContext ui) : UIModule(ui)
{
    private int _chatHeight;

    // The rows of the frame around the picture of the unit. The gauge with the mana of a hero takes the first of them.
    private const int UnitFrameRows = 61;
    private const int ManaGaugeRows = 7;

    /// <summary>During a battle, the height of the chat window before it. A battle without sounds stretches the window.</summary>
    internal int ChatHeightBeforeBattle => _chatHeight > 0 ? _chatHeight : UI.ChatWindow.MainWindow.WinHeight;

    // aowTCMapEvents.pas:105
    public void CombatMapDeactivateMap()
    {
        _ = StopSong();
        _ = AudioHost.SongPlayer.Resume();
        UI.MapWindow.MapViewer.HexSpriteMap = UI.Engine.StrategicMap;
        UI.ScannerWindow.Scanner.SetMap(UI.Engine.StrategicMap);
        UI.ScannerWindow.Scanner.PreviousWidth = 0;
        UI.ScannerWindow.Scanner.Incremental = false;
        UI.ScannerWindow.Scanner.Sized = false;
        UI.ScannerWindow.Scanner.UpdateStep = -1;

        if (_chatHeight > 0)
        {
            UI.ChatWindow.MainWindow.WinHeight = _chatHeight;
            _chatHeight = 0;
        }

        ChatWindow chatWindow = UI.ChatWindow;
        chatWindow.MainWindow.Alignment.AlignHeight = AlignHeight.Bottom;
        chatWindow.MainWindow.Visible = false;

        UI.ChatWindow.ScrollPending = true;
        UI.MapWindow.MapAlignWidth = UI.MapWindow.MainWindow.Alignment.AlignWidth;
        UI.MapWindow.MapAlignHeight = UI.MapWindow.MainWindow.Alignment.AlignHeight;
        Rect mapRectangle = UI.MapWindow.MapRectangle;
        mapRectangle.Left = UI.MapWindow.MainWindow.Alignment.LeftOffset;
        UI.MapWindow.MapRectangle = mapRectangle;
        Rect mapRectangleTop = UI.MapWindow.MapRectangle;
        mapRectangleTop.Top = UI.MapWindow.MainWindow.Alignment.TopOffset;
        UI.MapWindow.MapRectangle = mapRectangleTop;
        if (UI.MapWindow.MapAlignWidth == AlignWidth.Both)
        {
            Rect mapRectangleRight = UI.MapWindow.MapRectangle;
            mapRectangleRight.Right = UI.MapWindow.MainWindow.Alignment.RightOffset;
            UI.MapWindow.MapRectangle = mapRectangleRight;
        }
        else
        {
            Rect mapRectangleRight = UI.MapWindow.MapRectangle;
            mapRectangleRight.Right = UI.MapWindow.MainWindow.WinWidth;
            UI.MapWindow.MapRectangle = mapRectangleRight;
        }

        if (UI.MapWindow.MapAlignHeight == AlignHeight.Both)
        {
            Rect mapRectangleBottom = UI.MapWindow.MapRectangle;
            mapRectangleBottom.Bottom = UI.MapWindow.MainWindow.Alignment.BottomOffset;
            UI.MapWindow.MapRectangle = mapRectangleBottom;
        }
        else
        {
            Rect mapRectangleBottom = UI.MapWindow.MapRectangle;
            mapRectangleBottom.Bottom = UI.MapWindow.MainWindow.WinHeight;
            UI.MapWindow.MapRectangle = mapRectangleBottom;
        }

        UI.MapWindow.MainWindow.Alignment.LeftOffset = UI.MapWindow.WorldRectangle.Left;
        UI.MapWindow.MainWindow.Alignment.TopOffset = UI.MapWindow.WorldRectangle.Top;
        UI.MapWindow.MainWindow.Alignment.RightOffset = UI.MapWindow.WorldRectangle.Right;
        UI.MapWindow.MainWindow.Alignment.BottomOffset = UI.MapWindow.WorldRectangle.Bottom;
        UI.MapWindow.MainWindow.WinWidth = UI.MapWindow.WorldRectangle.Right;
        UI.MapWindow.MainWindow.WinHeight = UI.MapWindow.WorldRectangle.Bottom;
        UI.MapWindow.MainWindow.Alignment.AlignWidth = UI.MapWindow.WorldAlignWidth;
        UI.MapWindow.MainWindow.Alignment.AlignHeight = UI.MapWindow.WorldAlignHeight;
        UI.General.ShowWindows();
        UI.General.Manager.Aligned = false;
        UI.TaskBar.WorldPanel.Visible = true;
        UI.TaskBar.CombatPanel.Visible = false;
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        Player? player = strategicMap.Players.FindPlayer(strategicMap.SeatedPlayer);
        // Nobody is seated when a hot seat battle ends behind the turn window (docs/specs/deviations.md section 165).
        UI.TaskBar.WorldTurnButton.ButtonChecked = player is { SingleProcessCycle: true };
        UI.CombatScanner.CombatScannerWindow.Visible = false;
        UI.CombatUnitInfo.MainWindow.Visible = false;
        UI.General.CombatUnit = null;
        UI.CombatScanner.Scanner.SetMap(null);
        UI.General.Manager.OverlayPriority = 0;
        UI.MapEvents.TheMapGemsChanged((sbyte)PlayerIdExtensions.ToOriginal(UI.Engine.StrategicMap.SeatedPlayer));
        UI.MapEvents.TheMapIncomeChanged((sbyte)PlayerIdExtensions.ToOriginal(UI.Engine.StrategicMap.SeatedPlayer));
        UI.MapEvents.TheMapPlayerMagicChanged((sbyte)PlayerIdExtensions.ToOriginal(UI.Engine.StrategicMap.SeatedPlayer));
    }

    // aowTCMapEvents.pas:157
    public void TCMapDeselected(HexSprite? hexSprite)
    {
        if (hexSprite is TacticalBattleUnitHexSprite)
        {
            UI.General.CombatUnit = null;
            UI.General.SelectedUnit = null;
            UI.UnitWindow.MainWindow.Visible = false;
            UI.TaskBar.HasCombatUnit = false;
            UI.CombatUnitInfo.MainWindow.Visible = false;
        }
    }

    // aowTCMapEvents.pas:169
    public void CombatMapMapChanged(in MapChangedInfo mapChangedInfo) => UI.CombatScanner.Scanner.DrawMap(mapChangedInfo.Bounds.Left - Scanner.BattlefieldSideBorder, mapChangedInfo.Bounds.Top - MapLevel.BorderWidth, mapChangedInfo.Bounds.Right - mapChangedInfo.Bounds.Left, mapChangedInfo.Bounds.Bottom - mapChangedInfo.Bounds.Top);

    // aowTCMapEvents.pas:174
    public void CombatMapMouseOverTarget(HexSprite? hexSprite)
    {
        if (UI.CombatUnitInfo.MainWindow.Visible)
        {
            UI.CombatUnitInfo.TargetSelectPanel.Visible = hexSprite is not null;
            UI.CombatUnitInfo.NoTargetPanel.Visible = hexSprite is null;
            if (hexSprite is not null)
            {
                if (hexSprite is TacticalBattleUnitHexSprite unitHexSprite)
                {
                    Troop? targetUnit = unitHexSprite.Unit.Troop;
                    string name = targetUnit.GetName();
                    UI.CombatUnitInfo.TargetUnitLabel.Text = name;
                    int hitPoints = targetUnit.GetHitPoints();
                    int hits = targetUnit.Hits;
                    UI.CombatUnitInfo.TargetHitsLabel.Text = $"{hitPoints.ToString(CultureInfo.InvariantCulture)}/{hits.ToString(CultureInfo.InvariantCulture)}";
                    int movePoints = targetUnit.MovePoints;
                    int moves = targetUnit.Moves;
                    UI.CombatUnitInfo.TargetMovesLabel.Text = $"{movePoints.ToString(CultureInfo.InvariantCulture)}/{moves.ToString(CultureInfo.InvariantCulture)}";
                    int attack = targetUnit.GetAttack();
                    UI.CombatUnitInfo.TargetAttackLabel.Text = attack.ToString(CultureInfo.InvariantCulture);
                    int damage = targetUnit.GetDamage();
                    UI.CombatUnitInfo.TargetDamageLabel.Text = damage.ToString(CultureInfo.InvariantCulture);
                    int defense = targetUnit.GetDefense();
                    UI.CombatUnitInfo.TargetDefenseLabel.Text = defense.ToString(CultureInfo.InvariantCulture);
                    int resistance = targetUnit.GetResistance();
                    UI.CombatUnitInfo.TargetResistanceLabel.Text = resistance.ToString(CultureInfo.InvariantCulture);
                    MoveTypes moveTypes = targetUnit.MoveTypes;
                    int moveIconIndex = UI.General.MoveTypesToInt32(moveTypes);
                    UI.CombatUnitInfo.TargetMovesIcon.SetCurrent(moveIconIndex);
                    targetUnit.ListAbilities(UI.CombatUnitInfo.TargetAbilityList.Items);
                }
            }
        }
    }

    // aowTCMapEvents.pas:199
    public void CombatMapSeatedPlayerChanged(sbyte player)
    {
        UI.MapWindow.MainWindow.Visible = UI.Engine.CombatMap.PlaySounds;
        UI.CombatScanner.CombatScannerWindow.Visible = UI.Engine.CombatMap.PlaySounds && !UI.General.IsClosedByPlayer(UI.CombatScanner.CombatScannerWindow);
        CombatMap combatMap = UI.Engine.CombatMap;
        UI.TaskBar.AutoCombatCheckBox.Checked = combatMap.SeatedCombatPlayer is { } seated && combatMap.Players.GetPlayers(seated).Auto;

        UI.MapEvents.TheMapGemsChanged(player);
        UI.MapEvents.TheMapIncomeChanged(player);
        UI.MapEvents.TheMapPlayerMagicChanged(player);
    }

    // aowTCMapEvents.pas:210
    public void TCMapSelected(HexSprite? hexSprite)
    {
        if (hexSprite is TacticalBattleUnitHexSprite unitHexSprite)
        {
            UI.General.CombatUnit = unitHexSprite;
            RefreshCombatUnit(UI.CombatUnitInfo);
        }
    }

    // aowTCMapEvents.pas:219
    public void CombatMapShowMessage(in ShowMessageInfo info)
    {
        UI.TaskBar.CombatMessageEdit.TextColor = info.Color;
        UI.TaskBar.CombatMessageEdit.Text = info.Text;
    }

    // aowTCMapEvents.pas:225
    public void CombatMapUnitChanged(TacticalBattleUnitHexSprite? hexSprite)
    {
        if (hexSprite == UI.General.CombatUnit && hexSprite is not null)
        {
            RefreshCombatUnit(UI.CombatUnitInfo);
        }
    }

    // aowTCMapEvents.pas:230
    public void CombatMapCastSpell(CombatSpellCaster caster)
    {
        // The caster is the selected unit.
        int selectSpell = UI.General.CombatUnit!.SelectSpell(caster.CombatCasterSpellId);
        UI.CombatUnitInfo.UnitAbilityList.Selected = selectSpell;
    }

    // aowTCMapEvents.pas:235
    public void CombatMapActivateAbility(AbilityActivation info)
    {
        if (info.AbilityId == AbilityId.SpellCasting)
        {
            UI.SpellBook.ShowCombatCasting(info);
        }
    }

    // aowTCMapEvents.pas:240
    public void CombatMapTurnChanged()
    {
        Player? player = UI.Engine.StrategicMap.Players[UI.Engine.CombatMap.CurrentPlayer];
        UI.TaskBar.CombatTurnButton.CurrentPlayer = player.PlayerRace ?? RaceNumber.Independents;

        UI.TaskBar.CombatTurnButton.LastPlayer = -1;

        UI.General.Manager.OverlayPriority = WindowManager.ModalOverlayPriority;
        UI.TaskBar.CombatPlayerIndicatorFrame.IsDrawn = false;
    }

    private static readonly string s_damageText = "Damage";

    private static void RefreshCombatUnit(CombatUnitInfo window)
    {
        if (window.UI.General.CombatUnit is not null)
        {
            Troop? troop = window.UI.General.CombatUnit.Unit.TroopOrNull;
            Hero? hero = troop is Hero faceTroop ? faceTroop : null;
            if (!window.MainWindow.Visible)
            {
                window.UnitManaGauge.Visible = false;
                window.UI.TaskBar.HasCombatUnit = true;
            }
            if (hero is not null)
            {
                if (hero.GetCastingPointsMax() > 0)
                {
                    window.UnitManaGauge.Visible = true;
                    int castingPointsMax = hero.GetCastingPointsMax();
                    window.UnitManaGauge.Max = castingPointsMax;
                    int castingPoints = hero.CastingPoints;
                    window.UnitManaGauge.Position = castingPoints;
                }
                Panel unitFrame = window.UnitFramePanel;
                unitFrame.Alignment.TopOffset = ManaGaugeRows;
                unitFrame.WinHeight = UnitFrameRows - ManaGaugeRows;
            }
            else
            {
                Panel unitFrame = window.UnitFramePanel;
                unitFrame.Alignment.TopOffset = 0;
                unitFrame.WinHeight = UnitFrameRows;
            }
            window.UnitFramePanel.Aligned = false;
            if (troop is not null)
            {
                if (window.UI.General.CombatUnit.SelectedAbility == -1)
                {
                    window.CombatUnitPanel.Visible = true;
                    window.CombatAbilityPanel.Visible = false;
                    window.TargetSelectPanel.Visible = false;
                    int hitPoints = troop.GetHitPoints();
                    int hits = troop.Hits;
                    window.UnitHitsLabel.Text = $"{hitPoints.ToString(CultureInfo.InvariantCulture)}/{hits.ToString(CultureInfo.InvariantCulture)}";
                    int moves = troop.Moves;
                    window.UnitMovesLabel.Text = $"{window.UI.General.CombatUnit.Unit.MovePoints.ToString(CultureInfo.InvariantCulture)}/{moves.ToString(CultureInfo.InvariantCulture)}";
                    int attack = troop.GetAttack();
                    window.UnitAttackLabel.Text = attack.ToString(CultureInfo.InvariantCulture);
                    int damage = troop.GetDamage();
                    window.UnitDamageLabel.Text = damage.ToString(CultureInfo.InvariantCulture);
                    int defense = troop.GetDefense();
                    window.UnitDefenseLabel.Text = defense.ToString(CultureInfo.InvariantCulture);
                    int resistance = troop.GetResistance();
                    window.UnitResistanceLabel.Text = resistance.ToString(CultureInfo.InvariantCulture);
                    MoveTypes moveTypes = troop.MoveTypes;
                    int moveIconIndex = window.UI.General.MoveTypesToInt32(moveTypes);
                    window.UnitMovesIcon.SetCurrent(moveIconIndex);
                    window.UI.General.CombatUnit.ListAbilities((DelphiStringCollection)(object)window.UnitAbilityList.Items, types: null, sources: null);
                    window.UnitAbilityList.Selected = -1;
                    window.UnitAbilityList.HoverItem = -1;
                    window.UnitAbilityList.ListOffset = 0;
                }
                else if (window.UI.General.CombatUnit.SelectedAbility == AbilityId.SpellCasting.Value && SpellId.FromRawOrNull(window.UI.General.CombatUnit.SelectedSpell) is SpellId selectedSpell)
                {
                    window.CombatUnitPanel.Visible = false;
                    window.CombatAbilityPanel.Visible = true;
                    window.TargetSelectPanel.Visible = false;
                    GamePack gamePack = window.UI.Engine.GamePack;
                    SpellCombatInfo info = gamePack.SpellControl[selectedSpell].GetCombatInfo(window.UI.General.CombatUnit.Unit.Troop);
                    Spell? spell = gamePack.SpellControl[selectedSpell];
                    window.AbilityNameLabel.Text = spell.SpellName;
                    window.AbilityAttackLabel.Text = info.Attack > 0 ? ((int)info.Attack).ToString(CultureInfo.InvariantCulture) : "-";
                    window.AbilityDamageLabel.Text = info.Damage > 0 ? ((int)info.Damage).ToString(CultureInfo.InvariantCulture) : "-";
                    window.AbilityStatisticsList.Items.Clear();
                    if (info.DamageTypes.Contains(DamageTypes.Fire))
                    {
                        string fireText = window.UI.Engine.TranslateResourceString(GameTables.FireText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{fireText} {damageWord}");
                    }
                    if (info.DamageTypes.Contains(DamageTypes.Cold))
                    {
                        string coldText = window.UI.Engine.TranslateResourceString(GameText.ColdText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{coldText} {damageWord}");
                    }
                    if (info.DamageTypes.Contains(DamageTypes.Lightning))
                    {
                        string lightningText = window.UI.Engine.TranslateResourceString(GameText.LightningText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{lightningText} {damageWord}");
                    }
                    if (info.DamageTypes.Contains(DamageTypes.Magic))
                    {
                        string magicText = window.UI.Engine.TranslateResourceString(GameText.MagicText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{magicText} {damageWord}");
                    }
                    if (info.DamageTypes.Contains(DamageTypes.Poison))
                    {
                        string poisonText = window.UI.Engine.TranslateResourceString(GameText.PoisonText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{poisonText} {damageWord}");
                    }
                    if (info.DamageTypes.Contains(DamageTypes.Death))
                    {
                        string deathText = window.UI.Engine.TranslateResourceString(GameTables.DeathText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{deathText} {damageWord}");
                    }
                    if (info.DamageTypes.Contains(DamageTypes.Holy))
                    {
                        string holyText = window.UI.Engine.TranslateResourceString(GameText.HolyText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{holyText} {damageWord}");
                    }
                    if (info.DamageTypes.Contains(DamageTypes.Physical))
                    {
                        string physicalText = window.UI.Engine.TranslateResourceString(GameText.PhysicalText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{physicalText} {damageWord}");
                    }
                    if (info.DamageTypes.Contains(DamageTypes.Wall))
                    {
                        string wallText = window.UI.Engine.TranslateResourceString(GameText.WallText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{wallText} {damageWord}");
                    }
                }
                else
                {
                    window.CombatUnitPanel.Visible = false;
                    window.CombatAbilityPanel.Visible = true;
                    window.TargetSelectPanel.Visible = false;
                    GamePack engineGamePack = window.UI.Engine.GamePack;
                    AbilityCombatInfo abilityCombatInfo = engineGamePack.AbilityControl[AbilityId.FromInt32(window.UI.General.CombatUnit.SelectedAbility)].GetCombatInfo(window.UI.General.CombatUnit.Unit.Troop, info: default);
                    string name = engineGamePack.AbilityControl[AbilityId.FromInt32(window.UI.General.CombatUnit.SelectedAbility)].GetName(window.UI.General.CombatUnit.Unit.Troop);
                    window.AbilityNameLabel.Text = name;
                    window.AbilityAttackLabel.Text = abilityCombatInfo.Attack > 0 ? ((int)abilityCombatInfo.Attack).ToString(CultureInfo.InvariantCulture) : "-";
                    window.AbilityDamageLabel.Text = abilityCombatInfo.Damage > 0 ? ((int)abilityCombatInfo.Damage).ToString(CultureInfo.InvariantCulture) : "-";
                    window.AbilityStatisticsList.Items.Clear();
                    if (abilityCombatInfo.DamageTypes.Contains(DamageTypes.Fire))
                    {
                        string fireText = window.UI.Engine.TranslateResourceString(GameTables.FireText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{fireText} {damageWord}");
                    }
                    if (abilityCombatInfo.DamageTypes.Contains(DamageTypes.Cold))
                    {
                        string coldText = window.UI.Engine.TranslateResourceString(GameText.ColdText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{coldText} {damageWord}");
                    }
                    if (abilityCombatInfo.DamageTypes.Contains(DamageTypes.Lightning))
                    {
                        string lightningText = window.UI.Engine.TranslateResourceString(GameText.LightningText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{lightningText} {damageWord}");
                    }
                    if (abilityCombatInfo.DamageTypes.Contains(DamageTypes.Magic))
                    {
                        string magicText = window.UI.Engine.TranslateResourceString(GameText.MagicText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{magicText} {damageWord}");
                    }
                    if (abilityCombatInfo.DamageTypes.Contains(DamageTypes.Poison))
                    {
                        string poisonText = window.UI.Engine.TranslateResourceString(GameText.PoisonText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{poisonText} {damageWord}");
                    }
                    if (abilityCombatInfo.DamageTypes.Contains(DamageTypes.Death))
                    {
                        string deathText = window.UI.Engine.TranslateResourceString(GameTables.DeathText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{deathText} {damageWord}");
                    }
                    if (abilityCombatInfo.DamageTypes.Contains(DamageTypes.Holy))
                    {
                        string holyText = window.UI.Engine.TranslateResourceString(GameText.HolyText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{holyText} {damageWord}");
                    }
                    if (abilityCombatInfo.DamageTypes.Contains(DamageTypes.Physical))
                    {
                        string physicalText = window.UI.Engine.TranslateResourceString(GameText.PhysicalText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{physicalText} {damageWord}");
                    }
                    if (abilityCombatInfo.DamageTypes.Contains(DamageTypes.Wall))
                    {
                        string wallText = window.UI.Engine.TranslateResourceString(GameText.WallText);
                        string damageWord = window.UI.Engine.TranslateResourceString(s_damageText);
                        _ = window.AbilityStatisticsList.Items.Add($"{wallText} {damageWord}");
                    }
                }
                window.UnitNameMemo.Items.Clear();
                string unitName = troop.GetName();
                _ = window.UnitNameMemo.Items.Add(unitName);
                int maximumHits = troop.Hits;
                window.UnitHitsGauge.Max = maximumHits;
                int currentHitPoints = troop.GetHitPoints();
                window.UnitHitsGauge.Position = currentHitPoints;
            }
        }
        window.UI.CombatUnitInfo.MainWindow.Visible = true;
    }

    private static bool StopSong() => AudioHost.SoundSystem is not null && AudioHost.SoundSystem.StopSong();
}
