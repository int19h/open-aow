using Aow.Game.Magic;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 778. The window of Disjunction on an image lower than 480 rows: the map is shorter and the list keeps its rows.</summary>
public sealed class SmallDisjunctionWindowTests
{
    private static readonly string[] s_enchantments = ["Enchanted Roads", "Path of Life", "Death Storm", "Wind Walking", "Fire Halo", "Tremors", "Great Hail", "Sacred Woods", "Tranquility"];

    [InstalledFact]
    public void TheMapAndTheListFit()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            DisjunctionDialog dialog = Open(form);
            CheckPlaces(form, dialog, windowHeight: 430, mapHeight: 142, visibleRowCount: 7);
            string[] full = WindowLayoutCheck.Layout(dialog.Window);
            foreach ((int width, int height, int windowHeight, int mapHeight, int visibleRowCount) in (ReadOnlySpan<(int, int, int, int, int)>)
                [(734, 372, 372, 101, 6), (852, 393, 393, 105, 7), (720, 360, 360, 89, 6), (640, 320, 320, 49, 6), (800, 430, 430, 142, 7)])
            {
                WindowLayoutCheck.Resize(form, width, height);
                CheckPlaces(form, dialog, windowHeight: windowHeight, mapHeight: mapHeight, visibleRowCount: visibleRowCount);
            }

            WindowLayoutCheck.Resize(form, 640, 480);
            CheckPlaces(form, dialog, windowHeight: 430, mapHeight: 142, visibleRowCount: 7);
            Assert.Equal(full, WindowLayoutCheck.Layout(dialog.Window));
        });

    [InstalledFact]
    public void AWindowThatOpensOnASmallImageWorksByTapAlone()
        => WindowLayoutCheck.Boot(734, 372, loadSave: true, body: static (form, host) =>
        {
            host.CursorShown = false;
            DisjunctionDialog dialog = Open(form);
            CheckPlaces(form, dialog, windowHeight: 372, mapHeight: 101, visibleRowCount: 6);

            // The third entry of a list that is at its end.
            ListBox list = dialog.EnchantmentList;
            VerticalScrollBar bar = dialog.EnchantmentsScrollBar;
            for (int i = 0; i < s_enchantments.Length; i++)
            {
                SmallWindowTests.Click(form, bar.AbsoluteLeft + (bar.WinWidth / 2), bar.AbsoluteTop + bar.WinHeight - 5);
            }

            Assert.Equal((3, 3), (list.ListOffset, dialog.OwnerList.ListOffset));
            SmallWindowTests.Click(form, list.AbsoluteLeft + 40, list.AbsoluteTop + 5 + (list.ItemHeight * 2));
            Assert.Equal((5, 5), (list.Selected, dialog.OwnerList.Selected));

            // The full window shows one entry more, so both lists move back by one row.
            WindowLayoutCheck.Resize(form, 640, 480);
            TitleSceneSizeTests.Step(form);
            Assert.Equal((2, 2, 2), (list.ListOffset, dialog.OwnerList.ListOffset, bar.Position));
            Assert.Equal((5, 5), (list.Selected, dialog.OwnerList.Selected));

            WindowLayoutCheck.Resize(form, 734, 372);
            SmallWindowTests.Tap(form, control: dialog.Window.Children.OfType<Button>().Single(static button => button.Name == "CancelBtn"));
            Assert.False(dialog.Window.Visible);
        });

    internal static DisjunctionDialog Open(MainForm form)
    {
        StrategicMap map = SmallWindowTests.Map(form);
        map.Engine.Hooks.SuppressAI = true;
        PlayerId enemy = map.Players.GameIds.First(player => player != map.SeatedPlayer && map.Players[player].Leader is not null);
        for (int i = 0; i < s_enchantments.Length; i++)
        {
            GlobalEnchantment enchantment = new(null)
            {
                Holder = map.Engine,
                Name = s_enchantments[i],
                EnchantmentId = 900_001 + i,
                PlayerIndex = enemy,
                DispelMana = 50,
            };
            _ = map.GlobalMagicControl.Enchantments.AddChild(enchantment);
        }

        // The window owns its caster until it closes.
        DisjunctionSpellCaster caster = new(null)
        {
            Holder = map.Engine,
            CasterUnit = map.Players[map.SeatedPlayer].Leader,
            CasterSpellId = SpellId.Disjunction,
        };
        form.UI.DisjunctionDialog.Execute(caster);
        TitleSceneSizeTests.Step(form);
        TitleSceneSizeTests.Step(form);
        return form.UI.DisjunctionDialog;
    }

    private static void CheckPlaces(MainForm form, DisjunctionDialog dialog, int windowHeight, int mapHeight, int visibleRowCount)
    {
        WindowLayoutCheck.Check(form, window: dialog.Window, pictureName: "disjunction");
        Assert.Equal((400, windowHeight), (dialog.Window.WinWidth, dialog.Window.WinHeight));
        Assert.Equal((30, mapHeight), (dialog.MapView.WinTop, dialog.MapView.WinHeight));
        UIComponent mapPanel = dialog.Window.Children.Single(static child => child.Name == "MapViewPnl");
        Assert.Equal((dialog.MapView.WinTop, dialog.MapView.WinHeight), (mapPanel.WinTop, mapPanel.WinHeight));
        Assert.Equal((visibleRowCount, visibleRowCount), (dialog.EnchantmentList.VisibleRows, dialog.OwnerList.VisibleRows));
    }
}
