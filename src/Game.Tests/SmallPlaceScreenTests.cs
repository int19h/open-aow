using System.Reflection;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 778. The screens of a city and of the other places on an image lower than 480 rows.</summary>
public sealed class SmallPlaceScreenTests
{
    private const int FullWindowHeight = 432;

    [InstalledFact]
    public void ThePanelsOfACityLieAboveEachOther()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            City city = Structures<City>(map).OrderByDescending(city => (city.Player == map.SeatedPlayer ? 100 : 0) + (city.WallType * 10) + city.Size).First();
            city.SetPlayer(map.SeatedPlayer);
            HashSet<string> fullFaults = [];
            CityScreen screen = form.UI.CityScreen;
            screen.ShowCity(city);
            // A control gets its size when its page opens for the first time.
            CheckCityPages(form, screen: screen, missingRows: 0, fullFaults: fullFaults);
            string[] full = WindowLayoutCheck.Layout(screen.Window);
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                CheckCityPages(form, screen: screen, missingRows: FullWindowHeight - height, fullFaults: fullFaults);
            }

            // The screen opens in place on a small image too, and the page of the orders gets its full layout back.
            screen.Window.Visible = false;
            WindowLayoutCheck.Resize(form, 734, 372);
            screen.ShowCity(city);
            CheckCityPages(form, screen: screen, missingRows: 60, fullFaults: fullFaults);
            screen.CityBtn1Click();
            WindowLayoutCheck.Resize(form, 640, 480);
            Assert.Equal((164, 152, false), (screen.ActivityPanel.WinTop, screen.MapView.WinHeight, screen.LeftPillar.Visible));
            screen.CityBtn3Click();
            CheckCityPages(form, screen: screen, missingRows: 0, fullFaults: fullFaults);
            WindowLayoutCheck.AssertSameLayout(full, actual: WindowLayoutCheck.Layout(screen.Window));
        });

    [InstalledFact]
    public void ThePanelsOfTheOtherPlacesLieAboveEachOther()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            ProductionPlace[] places = [.. Structures<ProductionPlace>(map).DistinctBy(static place => place.GetType())];
            Assert.Contains(places, static place => place is Shipyard);
            Assert.Contains(places, static place => place is BuildersGuild);
            Assert.Contains(places, static place => place.MagicSphere != Magic.MagicSphere.None);
            HashSet<string> fullFaults = [];
            ProductionScreen screen = form.UI.ProductionScreen;
            foreach (ProductionPlace place in places)
            {
                place.Player = map.SeatedPlayer;
                string name = place.GetType().Name;
                WindowLayoutCheck.Resize(form, 640, 480);
                screen.ShowPlace(place);
                CheckPlacePages(form, screen: screen, name: name, missingRows: 0, fullFaults: fullFaults);
                string[] full = WindowLayoutCheck.Layout(screen.Window);
                foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
                {
                    WindowLayoutCheck.Resize(form, width, height);
                    CheckPlacePages(form, screen: screen, name: name, missingRows: FullWindowHeight - height, fullFaults: fullFaults);
                }

                WindowLayoutCheck.Resize(form, 640, 480);
                CheckPlacePages(form, screen: screen, name: name, missingRows: 0, fullFaults: fullFaults);
                WindowLayoutCheck.AssertSameLayout(full, actual: WindowLayoutCheck.Layout(screen.Window));
                screen.Window.Visible = false;
            }
        });

    [InstalledFact]
    public void TheScrollPositionOfTheTownIsTheSameOnEveryImage()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            City city = Structures<City>(map).First();
            city.SetPlayer(map.SeatedPlayer);
            CityScreen screen = form.UI.CityScreen;
            FieldInfo view = typeof(CityScreen).GetField("_viewY", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!;
            screen.ShowCity(city);
            TitleSceneSizeTests.Step(form);
            object full = view.GetValue(screen)!;
            WindowLayoutCheck.Resize(form, 734, 372);
            Assert.Equal(full, view.GetValue(screen));
            screen.ShowCity(city);
            TitleSceneSizeTests.Step(form);
            Assert.Equal(full, view.GetValue(screen));

            screen.DlgKeyDown(VirtualKey.Down, shift: ShiftStates.None);
            TitleSceneSizeTests.Step(form);
            Assert.Equal((int)full + 16, view.GetValue(screen));
            screen.DlgKeyDown(VirtualKey.Up, shift: ShiftStates.None);
            WindowLayoutCheck.Resize(form, 640, 480);
            Assert.Equal(full, view.GetValue(screen));
        });

    [InstalledFact]
    public void AnEdgeOfTheTownStaysAnEdgeOnEveryImage()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, display) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            City city = Structures<City>(map).First();
            city.SetPlayer(map.SeatedPlayer);
            CityScreen screen = form.UI.CityScreen;
            screen.ShowCity(city);
            TitleSceneSizeTests.Step(form);
            foreach (VirtualKey key in (ReadOnlySpan<VirtualKey>)[VirtualKey.Down, VirtualKey.Up])
            {
                foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
                {
                    // From the edge of a small image to a full one, and back.
                    WindowLayoutCheck.Resize(form, width, height);
                    int small = Scroll(key);
                    WindowLayoutCheck.Resize(form, 640, 480);
                    int full = Row();
                    Assert.Equal(full, Scroll(key));
                    if (key == VirtualKey.Down)
                    {
                        WindowLayoutCheck.Resize(form, width, height);
                        Assert.Equal(small, Row());

                        // The first press the other way moves the picture.
                        screen.DlgKeyDown(VirtualKey.Up, shift: ShiftStates.None);
                        TitleSceneSizeTests.Step(form);
                        Assert.Equal(small - 16, Row());
                        WindowLayoutCheck.Resize(form, 640, 480);
                        _ = Scroll(key);
                    }
                }
            }

            int Row()
            {
                object preview = typeof(CityScreen).GetField("_preview", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(screen)!;
                return (int)typeof(CityScreen).GetMethod("FirstPictureRow", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(screen, parameters: [preview])!;
            }

            // Presses the key until the picture stops, and gives the first row of the town that it shows then.
            int Scroll(VirtualKey key)
            {
                int row;
                do
                {
                    row = Row();
                    screen.DlgKeyDown(key, shift: ShiftStates.None);
                    TitleSceneSizeTests.Step(form);
                }
                while (Row() != row);
                return row;
            }
        });

    private static void CheckCityPages(MainForm form, CityScreen screen, int missingRows, HashSet<string> fullFaults)
    {
        TitleSceneSizeTests.Step(form);
        Assert.Equal((210 - missingRows, missingRows == 0), (screen.InfoPanel.WinTop, screen.LeftPillar.Visible));
        CheckPlace(form, window: screen.Window, picture: screen.MapView, lower: screen.InfoPanel, pictureName: "city", fullFaults: fullFaults);
        SmallWindowTests.Tap(form, control: screen.CityButton1);
        Assert.Equal(164 - missingRows, screen.ActivityPanel.WinTop);
        (CheckBox Slot, string Name)[] orders = [(screen.Action1CheckBox, "trade"), (screen.Production1CheckBox, "unit"), (screen.Action2CheckBox, "upgrade"), (screen.Action4CheckBox, "migrate")];
        foreach ((CheckBox slot, string name) in orders)
        {
            if (!slot.Checked)
            {
                SmallWindowTests.Tap(form, control: slot);
            }

            Assert.True(slot.Checked, userMessage: name);
            CheckPlace(form, window: screen.Window, picture: screen.MapView, lower: screen.ActivityPanel, pictureName: $"city-{name}", fullFaults: fullFaults);
        }

        SmallWindowTests.Tap(form, control: screen.CityButton3);
        Assert.True(screen.InfoPanel.Visible);
    }

    private static void CheckPlacePages(MainForm form, ProductionScreen screen, string name, int missingRows, HashSet<string> fullFaults)
    {
        TitleSceneSizeTests.Step(form);
        Assert.Equal(227 - missingRows, screen.InfoPanel.WinTop);
        CheckPlace(form, window: screen.Window, picture: screen.MapView, lower: screen.InfoPanel, pictureName: $"place-{name}", fullFaults: fullFaults);
        SmallWindowTests.Tap(form, control: screen.MainButton1);
        CheckPlace(form, window: screen.Window, picture: screen.MapView, lower: screen.ActivityPanel, pictureName: $"place-{name}-unit", fullFaults: fullFaults);
        SmallWindowTests.Tap(form, control: screen.Action6CheckBox);
        CheckPlace(form, window: screen.Window, picture: screen.MapView, lower: screen.ActivityPanel, pictureName: $"place-{name}-raze", fullFaults: fullFaults);
        SmallWindowTests.Tap(form, control: screen.MainButton3);
        Assert.True(screen.InfoPanel.Visible);
    }

    // The picture ends where the panel below it starts, and that one ends above the row of the buttons.
    private static void CheckPlace(MainForm form, Window window, UserDrawBox picture, Panel lower, string pictureName, HashSet<string> fullFaults)
    {
        WindowLayoutCheck.Draw(form, pictureName: pictureName);
        // Some labels of the full layout lie behind others. A small image adds none to them. The ornament in front of the
        // picture of a town ends behind the panel of an action on the lowest image.
        string[] faults = [.. WindowLayoutCheck.Faults(form, window).Select(static fault => fault[..fault.IndexOf(' ', comparisonType: StringComparison.Ordinal)])];
        if (window.WinHeight == FullWindowHeight)
        {
            fullFaults.UnionWith(faults);
        }

        string[] known = form.UI.General.Manager.WinHeight == 320 && pictureName is "city-migrate" or "city-trade" or "city-unit" or "city-upgrade" ? ["CityScreen/Dlg/Oval"] : [];
        Assert.Equal(known, faults.Except(fullFaults));

        Assert.Equal(lower.WinTop, picture.WinTop + picture.WinHeight);
        Assert.Equal(Math.Min(FullWindowHeight, val2: form.UI.General.Manager.WinHeight), window.WinHeight);
        Assert.InRange(window.WinHeight - lower.WinTop - lower.WinHeight, low: 73, high: 74);
    }

    internal static List<T> Structures<T>(StrategicMap map)
        where T : Structure
    {
        List<T> structures = [];
        for (int level = 0; level < map.MapContainer.LevelCount; level++)
        {
            for (int x = 0; x < map.MapContainer.Width; x++)
            {
                for (int y = 0; y < map.MapContainer.Height; y++)
                {
                    if (map.MapContainer.GetField(x, y, level).FindNoneTransparentHexSprite<Structure>() is T structure && !structures.Contains(structure))
                    {
                        structures.Add(structure);
                    }
                }
            }
        }

        return structures;
    }
}
