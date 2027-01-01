using Aow.Game.Magic.Abilities;

using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.World.Structures;

// Production id 13: the city's people move out and Race moves in.
public sealed record Migrate(int Race) : ProductionOrder
{
    public const int Kind = 13;

    // The relation lost when a migration starts, and paid back when it is cancelled before anyone moves.
    private const int RelationChange = 15;

    // The relation once the move has started: the finished migration, and a cancel after the first turn.
    private const int SettledRelationChange = 10;

    public override (int Kind, int Parameter, int GroupId) ToFields() => (Kind, Race, 0);

    public override CityAction CityAction => CityAction.Migrate;

    public override string Name(ProductionControl control) => control.ProductionCity() is not null
        ? AbilityRules.Format(AbilityRules.TranslateResourceString(control.Engine, text: MigrateFormat), arguments: [AbilityRules.TranslateResourceString(control.Engine, text: GameTables.RaceNamesPluralTexts[Race])])
        : base.Name(control);

    public override string NameProgressive(ProductionControl control) => control.ProductionCity() is not null
        ? AbilityRules.Format(AbilityRules.TranslateResourceString(control.Engine, text: s_migratingFormat), arguments: [AbilityRules.TranslateResourceString(control.Engine, text: GameTables.RaceNamesPluralTexts[Race])])
        : base.NameProgressive(control);

    public override Verdict CanExecute(ProductionControl control)
    {
        City? city = control.ProductionCity();
        return city is null
            ? base.CanExecute(control)
            : city.CanMigrate(Race.TruncateToSByte());
    }

    public override void Executed(ProductionControl control)
    {
        City? city = control.ProductionCity();
        if (city is null)
        {
            return;
        }

        // A race the city cannot take has no time. The stored turn keeps the duration minimum.
        int? migrationTime = city.MigrationTime(Race.TruncateToSByte());
        int storedTurns = migrationTime is { } time ? time : CountDomain.TurnMinimum;
        control.Settings.TurnsTotal = CountDomain.FitSignedDuration(storedTurns);
        control.Settings.TurnsLeft = control.Settings.TurnsTotal;
        control.Settings.Player = control.GetPlayer();
        // Migration pays no gold and no mana, so it writes 0. The original leaves the stored price.
        // An idle control from an older save still holds a price this order did not pay.
        if (!GateSwitches.EmulateOriginalBugs)
        {
            control.Settings.Gold = 0;
            control.Settings.Mana = 0;
        }

        control.Status = ProductionControlStatus.Producing;
        ChangeRelation(control, city, change: -RelationChange);
    }

    public override void Completed(ProductionControl control)
    {
        City? city = control.ProductionCity();
        if (city is null)
        {
            return;
        }

        using HeldLock update = control.BeginUpdate();
        string raceNamesPlural = AbilityRules.TranslateResourceString(control.Engine, text: GameTables.RaceNamesPluralTexts[Race]);
        Log(control, city, text: AbilityRules.Format(AbilityRules.TranslateResourceString(control.Engine, text: s_cityMigratedToFormat), arguments: [city.GetName(), raceNamesPlural]));
        city.SetRace(Race.TruncateToSByte());
        ChangeRelation(control, city, change: SettledRelationChange);
        control.UnitProductions.Clear();
        city.SetUpgradeLevel(city.UpgradeLevel);
        control.ProductionDone();
    }

    public override void Cancel(ProductionControl control)
    {
        // Migration pays no gold and no mana, so a cancel writes 0 before the refund.
        // A running migration from an older save still holds a price this order did not pay.
        if (!GateSwitches.EmulateOriginalBugs)
        {
            control.Settings.Gold = 0;
            control.Settings.Mana = 0;
        }

        City? city = control.ProductionCity();
        if (city is not null)
        {
            PayBackRelation(control, city, change: control.Settings.TurnsLeft == control.Settings.TurnsTotal ? RelationChange : SettledRelationChange);
        }
    }

    public override bool Loopable(ProductionControl control) => control.ProductionCity() is null;

    public override bool LocksQueue(ProductionControl control) => control.ProductionCity() is not null;

    public override int ActivityImage(City city) => 44;

    public override int? CitySequence(City city, int row) => 39 + row;

    public override int? RealmActivity(City city) => 4;

    private static readonly string s_cityMigratedToFormat = "%0:s migrated to %1:s";

    internal static string MigrateFormat { get; } = "Migrate to %s";

    private static readonly string s_migratingFormat = "Migrating to %s";
}
