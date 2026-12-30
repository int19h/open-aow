// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Events;

// ArmyView. Selection. Messages. Title. Text. Description. Triggers
public partial class ArmyInfoEventLog : EventLog
{
    // Army.PAS:255
    public ArmyInfoEventLog(CustomNode? owner, EngineObject holder) : base(owner, holder: holder)
    {
        Messages = new DelphiStringList();
        ArmyView = new ArmyView(null) { Holder = CreationHolder() };
        Triggers = DefaultTriggers;
    }

    public new const int ClassId = 131_817;

    private const ExecuteTriggers DefaultTriggers = ExecuteTriggers.Event | ExecuteTriggers.User | ExecuteTriggers.NewTurn;

    public ArmyView ArmyView { get; }

    public TroopSelection SelectedUnits { get; private set; }

    public void SelectAll() => SelectedUnits = TroopSelection.All(ArmyView);

    /// <summary>
    /// Selects copies in <see cref="ArmyView"/>. A troop is either a copy itself or has the same unit id
    /// at the same index in its source order and in the view. A chosen troop without that copy is an error.
    /// </summary>
    public void SelectCopies(TroopSelection units)
    {
        if (units.IsLiveAll)
        {
            SelectedUnits = TroopSelection.All(ArmyView);
            return;
        }

        List<Troop> copies = [];
        foreach (Troop troop in units)
        {
            bool matched = false;
            if (ArmyView.Units.Contains(troop))
            {
                copies.Add(troop);
                matched = true;
            }
            else
            {
                for (int i = 0; i < units.Order.Count; i++)
                {
                    if (ReferenceEquals(units.Order[i], troop) && i < ArmyView.Units.Count && ArmyView.Units[i].UnitId == troop.UnitId)
                    {
                        copies.Add(ArmyView.Units[i]);
                        matched = true;
                        break;
                    }
                }
            }

            if (!matched)
            {
                throw new ArgumentException($"No copy of unit {troop.UnitId} exists in the army view.", paramName: nameof(units));
            }
        }

        SelectedUnits = TroopSelection.Of(ArmyView.Units, selected: copies);
    }

    public DelphiStringCollection Messages { get; }

    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public string Description { get; set; } = "";

    /// <summary>
    /// The occasions that open the window of this log. The original stored no triggers, so the copy that
    /// each player's logbook receives and a loaded log opened on every one (deviations.md section 161).
    /// </summary>
    public ExecuteTriggers Triggers { get; set; }

    // Army.PAS:273
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        persister.Object("ArmyView", objectValue: ArmyView);
        persister.Lines(name: "Messages", lines: Messages);
        int[] offered = [.. ArmyView.Units.Select(troop => troop.UnitId)];
        List<int> selected = [.. SelectedUnits.Select(troop => troop.UnitId)];
        bool isAll = persister.SelectedUnits(offered, selected: selected, all: SelectedUnits.IsLiveAll);
        if (persister.Loading)
        {
            if (isAll)
            {
                SelectedUnits = TroopSelection.All(ArmyView);
            }
            else
            {
                List<Troop> copies = [];
                foreach (int unitId in selected)
                {
                    for (int i = 0; i < ArmyView.Units.Count; i++)
                    {
                        Troop copy = ArmyView.Units[i];
                        if (copy.UnitId == unitId && !copies.Contains(copy))
                        {
                            copies.Add(copy);
                            break;
                        }
                    }
                }

                SelectedUnits = TroopSelection.Of(ArmyView.Units, selected: copies);
            }
        }
        Title = persister.String("Title", value: Title);
        Text = persister.String("Text", value: Text);
        Description = persister.String("Description", value: Description);
        ExecuteTriggers? triggers = persister.PortSet("Triggers", live: Triggers, storeWhen: Triggers != DefaultTriggers);
        if (persister.Loading)
        {
            Triggers = triggers ?? DefaultTriggers;
        }
    }

    // Army.PAS:287
    public override string GetText() => Text;

    // Army.PAS:297
    public override bool Execute(bool isImmediate, ExecuteTrigger trigger, ExecuteDoneEvent? done)
    {
        if (Triggers.Contains(trigger.ToFlag()))
        {
            switch (trigger)
            {
                case ExecuteTrigger.User:
                    Engine.StrategicMap.TriggerExecuteEventLog(this, isImmediate: false, done);
                    return true;
                case ExecuteTrigger.NewTurn:
                    if (Engine.StrategicMap.SeatedPlayer == Player || Engine.StrategicMap.SeatedPlayer == ArmyView.Player)
                    {
                        Engine.StrategicMap.TriggerExecuteEventLog(this, isImmediate: false, done);
                        return true;
                    }

                    break;
                case ExecuteTrigger.Event:
                    if (Engine.StrategicMap.ConnectionType == PlayerConnectionType.Local && (Engine.StrategicMap.SeatedPlayer == Player || Engine.StrategicMap.SeatedPlayer == ArmyView.Player))
                    {
                        Engine.StrategicMap.TriggerExecuteEventLog(this, isImmediate: false, done);
                        return true;
                    }
                    else
                    {
                        _ = AudioPlayback.PlaySample("SFX\\EVENTS\\NEWEVENT.WAV");
                    }

                    break;
                default:
                    break;
            }
        }

        return false;
    }

    // Army.PAS:290
    public override void ViewLocation()
    {
        ArmyView army = ArmyView;
        if (army is not null && army.Location.IsPlaced)
        {
            CenterViewTo(army.Location.X, army.Location.Y, mapLevel: army.Location.MapLevel);
        }
    }
}
