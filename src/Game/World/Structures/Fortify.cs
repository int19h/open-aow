using Aow.Game.Combat;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.World.Structures;

// Production id 12: build the city's next wall.
public sealed record Fortify : ProductionOrder
{
    public const int Kind = 12;

    public override (int Kind, int Parameter, int GroupId) ToFields() => (Kind, 0, 0);

    public override CityAction CityAction => CityAction.Fortify;

    public override string Name(ProductionControl control)
        => control.ProductionCity() is not null ? AbilityRules.TranslateResourceString(control.GetEngine(), text: GameText.FortifyText) : base.Name(control);

    public override string NameProgressive(ProductionControl control)
        => control.ProductionCity() is not null ? AbilityRules.TranslateResourceString(control.GetEngine(), text: s_fortifyingText) : base.NameProgressive(control);

    public override Verdict CanExecute(ProductionControl control)
    {
        City? city = control.ProductionCity();
        if (city is null)
        {
            return base.CanExecute(control);
        }

        // A finished wall has no price. The old -1 compared as enough gold and then paid -1.
        return city.FortifyCost() is not { } fortifyCost
            ? new Verdict.Refused()
            : control.GetEngine().StrategicMap.Players.GetPlayers(control.GetPlayer()).Gems >= fortifyCost
                ? Verdict.Allow
                : new Verdict.Refused(AbilityRules.TranslateResourceString(control.GetEngine(), text: GameText.NotEnoughGoldText));
    }

    public override void Executed(ProductionControl control)
    {
        City? city = control.ProductionCity();
        if (city is null)
        {
            return;
        }

        control.Settings.TurnsTotal = CountDomain.FitTurn(city.FortifyTime());
        control.Settings.TurnsLeft = control.Settings.TurnsTotal;
        control.Settings.Player = control.GetPlayer();
        // A wall pays gold and no mana, so it writes 0 mana. The original leaves the stored mana.
        if (!GateSwitches.EmulateOriginalBugs)
        {
            control.Settings.Mana = 0;
        }

        if (city.FortifyCost() is { } fortifyCost)
        {
            control.Settings.Gold = fortifyCost;
            StrategicMap strategicMap = control.GetEngine().StrategicMap;
            Player playerGems = strategicMap.Players.GetPlayers(control.GetPlayer());
            strategicMap.Players.GetPlayers(control.GetPlayer()).SetGems(playerGems.Gems - fortifyCost);
        }
        else
        {
            control.Settings.Gold = 0;
        }
        control.Status = ProductionControlStatus.Producing;
    }

    public override void Completed(ProductionControl control)
    {
        City? city = control.ProductionCity();
        if (city is null)
        {
            return;
        }

        using HeldLock update = control.BeginUpdate();
        switch (city.WallType)
        {
            case (byte)WallType.None:
                city.WallType = 1;
                break;
            case (byte)WallType.Wood:
                city.WallType = 2;
                break;
            default:
                break;
        }

        Log(control, city, text: DelphiFormat.Format(AbilityRules.TranslateResourceString(control.GetEngine(), text: s_cityFortifiedFormat), args: [city.GetName()]));
        city.UpdateImages();
        ChangeRelation(control, city, change: 5);
        control.ProductionDone();
    }

    public override bool Loopable(ProductionControl control) => control.ProductionCity() is null;

    public override int ActivityImage(City city) => city.WallType == 0 ? 41 : 42;

    public override int? CitySequence(City city, int row) => city.WallType switch
    {
        0 => 30 + row,
        1 => 48 + row,
        _ => NoCityPicture,
    };

    public override string RealmActivity(City city) => city.WallType == 1 ? "1" : "0";

    private static readonly string s_cityFortifiedFormat = "%s fortified";
    private static readonly string s_fortifyingText = "Fortifying";
}
