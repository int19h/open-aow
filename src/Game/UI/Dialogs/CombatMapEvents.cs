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

using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class CombatMapEvents(UIContext ui) : UIModule(ui)
{
    private int _chatHeight;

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
            UI.TaskBar.CombatUnitButton.Visible = false;
            UI.CombatUnitInfo.MainWindow.Visible = false;
        }
    }

    // aowTCMapEvents.pas:169
    public void CombatMapMapChanged(in MapChangedInfo mapChangedInfo) => UI.CombatScanner.Scanner.DrawMap(mapChangedInfo.Bounds.Left - 8, mapChangedInfo.Bounds.Top - 6, mapChangedInfo.Bounds.Right - mapChangedInfo.Bounds.Left, mapChangedInfo.Bounds.Bottom - mapChangedInfo.Bounds.Top);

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
                    int hits = targetUnit.GetHits();
                    UI.CombatUnitInfo.TargetHitsLabel.Text = $"{hitPoints.ToString(CultureInfo.InvariantCulture)}/{hits.ToString(CultureInfo.InvariantCulture)}";
                    int movePoints = targetUnit.GetMovePoints();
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
                    MoveTypes moveTypes = targetUnit.GetMoveTypes();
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
        UI.CombatScanner.CombatScannerWindow.Visible = UI.Engine.CombatMap.PlaySounds;
        CombatMap combatMap = UI.Engine.CombatMap;
        if (combatMap.SeatedCombatPlayer == -1)
        {
            UI.TaskBar.AutoCombatCheckBox.Checked = false;
        }
        else
        {
            TacticalBattlePlayer playerLocal = combatMap.Players.GetPlayers(combatMap.SeatedCombatPlayer);
            UI.TaskBar.AutoCombatCheckBox.Checked = playerLocal.Auto;
        }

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
        Player? player = UI.Engine.StrategicMap.Players.GetPlayers(UI.Engine.CombatMap.CurrentPlayer);
        UI.TaskBar.CombatTurnButton.CurrentPlayer = player.PlayerRace;
        if (UI.TaskBar.CombatTurnButton.CurrentPlayer == -1)
        {
            UI.TaskBar.CombatTurnButton.CurrentPlayer = 12;
        }

        UI.TaskBar.CombatTurnButton.LastPlayer = -1;

        UI.General.Manager.OverlayPriority = 49;
        UI.TaskBar.CombatPlayerIndicatorFrame.IsDrawn = false;
    }

    private static readonly string s_damageText = "Damage";

    private static void RefreshCombatUnit(CombatUnitInfo window)
    {
        if (window.UI.General.CombatUnit is not null)
        {
            Troop? fTroop = window.UI.General.CombatUnit.Unit.TroopOrNull;
            Hero? hero = fTroop is Hero faceTroop ? faceTroop : null;
            if (!window.MainWindow.Visible)
            {
                window.UnitManaGauge.Visible = false;
                window.UI.TaskBar.CombatUnitButton.Visible = true;
            }
            if (hero is not null)
            {
                if (hero.GetCastingPointsMax() > 0)
                {
                    window.UnitManaGauge.Visible = true;
                    int castingPointsMax = hero.GetCastingPointsMax();
                    window.UnitManaGauge.Max = castingPointsMax;
                    int castingPoints = hero.GetCastingPoints();
                    window.UnitManaGauge.Position = castingPoints;
                }
                Panel unitFrame = window.UnitFramePanel;
                unitFrame.Alignment.TopOffset = 7;
                unitFrame.WinHeight = 54;
            }
            else
            {
                Panel unitFrame = window.UnitFramePanel;
                unitFrame.Alignment.TopOffset = 0;
                unitFrame.WinHeight = 61;
            }
            window.UnitFramePanel.Aligned = false;
            if (fTroop is not null)
            {
                if (window.UI.General.CombatUnit.SelectedAbility == -1)
                {
                    window.CombatUnitPanel.Visible = true;
                    window.CombatAbilityPanel.Visible = false;
                    window.TargetSelectPanel.Visible = false;
                    int hitPoints = fTroop.GetHitPoints();
                    int hits = fTroop.GetHits();
                    window.UnitHitsLabel.Text = $"{hitPoints.ToString(CultureInfo.InvariantCulture)}/{hits.ToString(CultureInfo.InvariantCulture)}";
                    int moves = fTroop.Moves;
                    window.UnitMovesLabel.Text = $"{window.UI.General.CombatUnit.Unit.MovePoints.ToString(CultureInfo.InvariantCulture)}/{moves.ToString(CultureInfo.InvariantCulture)}";
                    int attack = fTroop.GetAttack();
                    window.UnitAttackLabel.Text = attack.ToString(CultureInfo.InvariantCulture);
                    int damage = fTroop.GetDamage();
                    window.UnitDamageLabel.Text = damage.ToString(CultureInfo.InvariantCulture);
                    int defense = fTroop.GetDefense();
                    window.UnitDefenseLabel.Text = defense.ToString(CultureInfo.InvariantCulture);
                    int resistance = fTroop.GetResistance();
                    window.UnitResistanceLabel.Text = resistance.ToString(CultureInfo.InvariantCulture);
                    MoveTypes moveTypes = fTroop.GetMoveTypes();
                    int moveIconIndex = window.UI.General.MoveTypesToInt32(moveTypes);
                    window.UnitMovesIcon.SetCurrent(moveIconIndex);
                    window.UI.General.CombatUnit.ListAbilities((DelphiStringCollection)(object)window.UnitAbilityList.Items, types: null, sources: null);
                    window.UnitAbilityList.Selected = -1;
                    window.UnitAbilityList.HoverItem = -1;
                    window.UnitAbilityList.ListOffset = 0;
                }
                else if (window.UI.General.CombatUnit.SelectedAbility == 52 && SpellId.FromRawOrNull(window.UI.General.CombatUnit.SelectedSpell) is SpellId selectedSpell)
                {
                    window.CombatUnitPanel.Visible = false;
                    window.CombatAbilityPanel.Visible = true;
                    window.TargetSelectPanel.Visible = false;
                    SpellCombatInfo info = default;
                    GamePack gamePack = window.UI.Engine.GamePack;
                    gamePack.SpellControl[selectedSpell].GetCombatInfo(window.UI.General.CombatUnit.Unit.Troop, ref info);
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
                    AbilityCombatInfo abilityCombatInfo = default;
                    GamePack engineGamePack = window.UI.Engine.GamePack;
                    engineGamePack.AbilityControl[AbilityId.FromInt32(window.UI.General.CombatUnit.SelectedAbility)].GetCombatInfo(window.UI.General.CombatUnit.Unit.Troop, info: ref abilityCombatInfo);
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
                string unitName = fTroop.GetName();
                _ = window.UnitNameMemo.Items.Add(unitName);
                int maximumHits = fTroop.GetHits();
                window.UnitHitsGauge.Max = maximumHits;
                int currentHitPoints = fTroop.GetHitPoints();
                window.UnitHitsGauge.Position = currentHitPoints;
            }
        }
        window.UI.CombatUnitInfo.MainWindow.Visible = true;
    }

    private static bool StopSong() => AudioHost.SoundSystem is not null && AudioHost.SoundSystem.StopSong();
}
