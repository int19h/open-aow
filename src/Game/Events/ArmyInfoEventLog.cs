// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Audio;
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

    private int? _pendingSelection;

    public int Selection
    {
        get
        {
            if (_pendingSelection is not int pending)
            {
                return ArmySelectionMask.Write(SelectedUnits, units: ArmyView.Units);
            }

            if (ArmyView.Units.Count == 0)
            {
                return pending;
            }

            ApplySelection(pending);
            return ArmySelectionMask.Write(SelectedUnits, units: ArmyView.Units);
        }
        set
        {
            if (ArmyView.Units.Count == 0)
            {
                _pendingSelection = value;
                SelectedUnits = default;
            }
            else
            {
                ApplySelection(value);
            }
        }
    }

    private void ApplySelection(int selection)
    {
        SelectedUnits = ArmySelectionMask.Read(ArmyView.Units, selection: selection);
        _pendingSelection = null;
    }

    public void SelectAll()
    {
        SelectedUnits = TroopSelection.All(ArmyView);
        _pendingSelection = null;
    }

    public void SelectCopies(TroopSelection units)
    {
        _pendingSelection = null;
        if (units.IsLiveAll)
        {
            SelectedUnits = TroopSelection.All(ArmyView);
            return;
        }

        int[] unitIds = [.. units.Select(troop => troop.UnitId)];
        SelectedUnits = TroopSelection.Of(ArmyView.Units, selected: ArmyView.Units.Where(troop => unitIds.Contains(troop.UnitId)));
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
        _ = Selection;
        int[] offered = [.. ArmyView.Units.Select(troop => troop.UnitId)];
        List<int> selected = [.. SelectedUnits.Select(troop => troop.UnitId)];
        bool isAll = persister.SelectedUnits(offered, selected: selected, all: SelectedUnits.IsLiveAll);
        if (persister.Loading)
        {
            SelectedUnits = isAll
                ? TroopSelection.All(ArmyView)
                : TroopSelection.Of(ArmyView.Units, selected: ArmyView.Units.Where(troop => selected.Contains(troop.UnitId)));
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
