using System.Globalization;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiFormat;

namespace Aow.Game.World.Structures;

// Production id 14: loot the city and raze it.
public sealed record Loot : ProductionOrder
{
    public const int Kind = 14;

    // The relation lost when looting starts, and paid back when a loot is cancelled before it runs.
    private const int RelationChange = 30;

    // The relation paid back when a loot is cancelled after it has started.
    private const int PartialCancelRelationChange = 20;

    // The gold of a finished loot is this many times the city's income.
    private const int GoldIncomes = 3;

    public override (int Kind, int Parameter, int GroupId) ToFields() => (Kind, 0, 0);

    public override CityAction CityAction => CityAction.Loot;

    public override string Name(ProductionControl control)
        => control.ProductionCity() is not null ? AbilityRules.TranslateResourceString(control.Engine, text: GameText.LootText) : base.Name(control);

    public override string NameProgressive(ProductionControl control)
        => control.ProductionCity() is not null ? AbilityRules.TranslateResourceString(control.Engine, text: s_lootingText) : base.NameProgressive(control);

    public override Verdict CanExecute(ProductionControl control)
    {
        City? city = control.ProductionCity();
        return city is null
            ? base.CanExecute(control)
            : city.CanLoot();
    }

    public override void Executed(ProductionControl control)
    {
        City? city = control.ProductionCity();
        if (city is null)
        {
            return;
        }

        control.Settings.TurnsTotal = CountDomain.FitSignedDuration(city.LootTime());
        control.Settings.TurnsLeft = control.Settings.TurnsTotal;
        control.Settings.Player = control.GetPlayer();
        control.Settings.Gold = 0;
        // Loot pays no mana, so it writes 0. The original leaves the stored mana.
        if (!GateSwitches.EmulateOriginalBugs)
        {
            control.Settings.Mana = 0;
        }
        ChangeRelation(control, city, change: -RelationChange);
        LocationTextEventLog log = new(null, holder: control)
        {
            Player = control.GetPlayer(),
            Text = Format(AbilityRules.TranslateResourceString(control.Engine, text: s_cityLootingFormat), args: [city.GetName()]),
        };
        log.SetLocation(level: city.HexLevel, y: city.HexY, x: city.HexX);
        EventLog.DistributeLocationEventLog(y: city.HexY, mapLevel: city.HexLevel, x: city.HexX, log: log, player: control.GetPlayer(), execute: false);
        city.Overlay.Mode = CityOverlayHexSprite.OverlayMode.Looting;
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
        Log(control, city, text: Format(AbilityRules.TranslateResourceString(control.Engine, text: s_cityLootedFormat), args: [city.GetName(), (city.Income * GoldIncomes).ToString(CultureInfo.InvariantCulture)]));
        StrategicMap strategicMap = control.Engine.StrategicMap;
        Player? playerGems = strategicMap.Players[control.GetPlayer()];
        strategicMap.Players[control.GetPlayer()].SetGems(playerGems.Gems + (city.Income * GoldIncomes));
        city.Overlay.Mode = CityOverlayHexSprite.OverlayMode.Idle;
        // The razing deletes the queue, and that cancels this order after its last turn. The cancel pays 20 of
        // the 30 relation points back, so a finished looting costs 10. The owner decided to keep it (issue 677).
        city.SetRazed(true);
    }

    public override void Cancel(ProductionControl control)
    {
        // Loot pays no gold and no mana, so a cancel writes 0 before the refund.
        // A running loot from an older save still holds a price this order did not pay.
        // The relation this cancel pays stays as it was.
        if (!GateSwitches.EmulateOriginalBugs)
        {
            control.Settings.Gold = 0;
            control.Settings.Mana = 0;
        }

        City? city = control.ProductionCity();
        if (city is not null)
        {
            PayBackRelation(control, city, change: control.Settings.TurnsLeft == control.Settings.TurnsTotal ? RelationChange : PartialCancelRelationChange);
        }
    }

    public override bool Loopable(ProductionControl control) => control.ProductionCity() is null;

    public override bool LocksQueue(ProductionControl control) => control.ProductionCity() is not null;

    public override int ActivityImage(City city) => 45;

    public override int? CitySequence(City city, int row) => 45 + row;

    public override int? RealmActivity(City city) => 3;

    private static readonly string s_cityLootedFormat = "%0:s looted (%1:s gold gained)";
    private static readonly string s_cityLootingFormat = "%s is being looted";
    private static readonly string s_lootingText = "Looting";
}
