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
        => control.ProductionCity() is not null ? AbilityRules.TranslateResourceString(control.Engine, text: GameText.FortifyText) : base.Name(control);

    public override string NameProgressive(ProductionControl control)
        => control.ProductionCity() is not null ? AbilityRules.TranslateResourceString(control.Engine, text: s_fortifyingText) : base.NameProgressive(control);

    public override Verdict CanExecute(ProductionControl control)
    {
        City? city = control.ProductionCity();
        if (city is null)
        {
            return base.CanExecute(control);
        }

        // A finished wall has no price. The old -1 compared as enough gold and then paid -1.
        return city.FortifyCost() is not { } fortifyCost
            ? new Verdict.Refused(AbilityRules.TranslateAddedRefusal(control.Engine, text: City.MaxFortifyLevelReachedText))
            : control.Engine.StrategicMap.Players[control.GetPlayer()].Gems >= fortifyCost
                ? Verdict.Allow
                : new Verdict.Refused(AbilityRules.TranslateResourceString(control.Engine, text: GameText.NotEnoughGoldText));
    }

    public override void Executed(ProductionControl control)
    {
        City? city = control.ProductionCity();
        if (city is null)
        {
            return;
        }

        control.Settings.TurnsTotal = CountDomain.FitSignedDuration(city.FortifyTime());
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
            StrategicMap strategicMap = control.Engine.StrategicMap;
            Player playerGems = strategicMap.Players[control.GetPlayer()];
            strategicMap.Players[control.GetPlayer()].SetGems(playerGems.Gems - fortifyCost);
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
                city.WallType = (byte)WallType.Wood;
                break;
            case (byte)WallType.Wood:
                city.WallType = (byte)WallType.Stone;
                break;
            default:
                break;
        }

        Log(control, city, text: DelphiFormat.Format(AbilityRules.TranslateResourceString(control.Engine, text: s_cityFortifiedFormat), args: [city.GetName()]));
        city.UpdateImages();
        ChangeRelation(control, city, change: 5);
        control.ProductionDone();
    }

    public override bool Loopable(ProductionControl control) => control.ProductionCity() is null;

    public override int ActivityImage(City city) => city.WallType == (byte)WallType.None ? 41 : 42;

    public override int? CitySequence(City city, int row) => city.WallType switch
    {
        (byte)WallType.None => 30 + row,
        (byte)WallType.Wood => 48 + row,
        _ => NoCityPicture,
    };

    public override int? RealmActivity(City city) => city.WallType == (byte)WallType.Wood ? 1 : 0;

    private static readonly string s_cityFortifiedFormat = "%s fortified";
    private static readonly string s_fortifyingText = "Fortifying";
}
