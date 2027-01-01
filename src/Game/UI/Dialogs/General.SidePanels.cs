using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The side panels on a small image (issue 778): one stack beside the map of the world, one beside the map of a battle.
public sealed partial class General
{
    private SidePanelStack? _worldPanels;

    /// <summary>World Map, then Party or Structure or the Target Selector, then Events.</summary>
    public SidePanelStack WorldPanels => _worldPanels ??= new(
        Manager,
        isShown: () => !WindowsHidden && UI.MapWindow is { MainWindow.Visible: true, IsAtBattlePlace: false },
        titleBarPressed: PlayTitleBarSound,
        places:
        [
            [new(UI.ScannerWindow.MainWindow, static () => true)],
            [
                new(UI.TargetSelectionDialog.Window, () => UI.TargetSelectionDialog.Window.Visible) { IsOpenedByGame = true, IsInterruption = true },
                new(UI.ControlWindow.MainWindow, () => UnitList is not null) { IsOpenedByGame = true },
                new(UI.InfoWindow.MainWindow, () => Structure is not null || UI.InfoWindow.ItemBag is not null) { IsOpenedByGame = true },
            ],
            [new(UI.PlayerInfoWindow.MainWindow, static () => true)],
        ]);

    /// <summary>Battle Map, then Unit.</summary>
    public SidePanelStack BattlePanels => field ??= new(
        Manager,
        isShown: () => UI.MapWindow is { MainWindow.Visible: true, IsAtBattlePlace: true },
        titleBarPressed: PlayTitleBarSound,
        places:
        [
            [new(UI.CombatScanner.CombatScannerWindow, static () => true)],
            [new(UI.CombatUnitInfo.MainWindow, () => CombatUnit is not null) { IsOpenedByGame = true }],
        ]);

    public override void Loaded()
    {
        base.Loaded();
        // The map can select something in its update, and the panels follow before the frame is drawn.
        Manager.UpdateFinished += (_, _) => ArrangeSidePanels();
    }

    internal void StartBattlePanels() => BattlePanels.Start();

    private void StartWorldPanels() => WorldPanels.Start();

    // The panels of a full image work as in the original, so the stacks do nothing there.
    private SidePanelStack[] SidePanelStacks()
        => Manager.IsSmallImage || _worldPanels is not null ? [WorldPanels, BattlePanels] : [];

    private void ArrangeSidePanels()
    {
        if (UI.Engine.StrategicMapOrNull is null)
        {
            return;
        }

        foreach (SidePanelStack stack in SidePanelStacks())
        {
            stack.FollowImage();
            stack.Arrange();
        }
    }

    // The two methods for a hidden and a shown map keep the state of a full image. The stack shows the panels anyway.
    private bool IsSidePanelVisible(Window window)
        => _worldPanels is { IsActive: true } stack && stack.Find(window) is { } panel ? panel.HasContent && panel.IsFullVisible : window.Visible;

    private void ShowSidePanel(Window window, bool isVisible)
    {
        if (_worldPanels is not { IsActive: true } stack || stack.Find(window) is not { } panel)
        {
            window.Visible = isVisible;
            return;
        }

        panel.IsFullVisible = isVisible || !panel.HasContent;
        stack.IsHeld = true;
        try
        {
            window.Visible = isVisible;
        }
        finally
        {
            stack.IsHeld = false;
        }
    }

    private void PlayTitleBarSound() => PlayButtonSound(ButtonSound.Click);
}
