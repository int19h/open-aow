// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.AI.Groups;

using Aow.Game.Combat;
using Aow.Game.Commands;

using Aow.Game.Magic.Abilities;

using Aow.Game.Net;

using Aow.Game.Session;

using Aow.Game.Units;

using Aow.Game.World.Map;

using Aow.Rtl;
using Aow.Rtl.Host;

using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.World.Structures;

// The stored command of a production token. The field on the token stays an int.
internal enum ProductionCommand
{
    Add = 0,
    DeleteOne = 1,
    DeleteAll = 2,
    Retry = 3,
    SetLoop = 4,
}

// change event, update count, queue, loop queue, unit productions, status, settings
public partial class ProductionControl : EngineObject
{

    // Structur.PAS:191
    public ProductionControl(CustomNode? owner) : base(owner)
    {
        Settings = new ProductionSettings(null) { Holder = CreationHolder() };
        UnitProductions = new UnitProductionList(null) { Holder = CreationHolder() };
        Queue = new ProductionQueue(null)
        {
            Holder = CreationHolder(),
            ProductionControl = this
        };
        Status = ProductionControlStatus.Idle;
        Clear();
    }

    private event EventHandler? Changed;

    public int UpdateCount { get; private set; }
    public ProductionQueue Queue { get; }

    public bool LoopQueue { get; private set; }

    public UnitProductionList UnitProductions { get; }

    public ProductionControlStatus Status { get; set; }

    public ProductionSettings Settings { get; }

    // Structur.PAS:202
    public override void Dispose()
    {
        Settings.Dispose();
        UnitProductions.Dispose();
        Queue.Dispose();
        base.Dispose();
    }

    // Structur.PAS:783
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        persister.Object("Queue", objectValue: Queue);
        persister.Object("UnitProductions", objectValue: UnitProductions);
        persister.Object("Settings", objectValue: Settings);
        Status = persister.Enum("Status", value: Status);
        LoopQueue = persister.Boolean("LoopQueue", value: LoopQueue);
    }

    // Structur.PAS:261
    public virtual int CancelProductionReturnGold()
    {
        return Status == ProductionControlStatus.Producing
            ? Settings.TurnsTotal != 0 ? Round((double)(Settings.TurnsLeft * Settings.Gold) / Settings.TurnsTotal) : 0
            : 0;
    }

    // Structur.PAS:270
    public virtual int CancelProductionReturnMana()
    {
        return Status == ProductionControlStatus.Producing
            ? Settings.TurnsTotal != 0 ? Round((double)(Settings.TurnsLeft * Settings.Mana) / Settings.TurnsTotal) : 0
            : 0;
    }

    // Structur.PAS:295
    public virtual void ExecuteCancelProduction()
    {
        if (Status == ProductionControlStatus.Producing)
        {
            Queue[0].Order.Cancel(this);
            if (Settings.GroupId != 0)
            {
                UnregisterGroupProduction();
            }

            if (GetPlayer() is { } playerId)
            {
                Player? player = Engine.StrategicMap.Players[playerId];
                int cancelProductionReturnGold = CancelProductionReturnGold();
                Engine.StrategicMap.Players[playerId].SetGems(player.Gems + cancelProductionReturnGold);
                Player? playerForMana = Engine.StrategicMap.Players[playerId];
                int cancelProductionReturnMana = CancelProductionReturnMana();
                Engine.StrategicMap.Players[playerId].MagicControl.SetMana(playerForMana.MagicControl.Mana + cancelProductionReturnMana);
            }

            Settings.Clear();
            Status = ProductionControlStatus.Waiting;
            Update();
        }
    }

    // Structur.PAS:483
    public virtual bool ExecuteAIProduction(int index, int groupId)
    {
        ExecuteDeleteProductions();
        ProductionItem item = new(null)
        {
            Holder = CreationHolder(),
            Order = new ProduceUnit(index, groupId)
        };
        ExecuteAddProduction(item);
        item.Dispose();
        return true;
    }

    // Structur.PAS:497
    public virtual bool ExecuteAIResearch(int index)
    {
        if (!UnitProductions[index].Researched)
        {
            ExecuteDeleteProductions();
            ProductionItem item = new(null)
            {
                Holder = CreationHolder(),
                Order = new ResearchSpell(index)
            };
            ExecuteAddProduction(item);
            item.Dispose();
            return true;
        }
        else
        {
            return true;
        }
    }

    // Structur.PAS:392
    public virtual bool ExecuteProduction(ProductionItem item)
    {
        if (CanExecuteProduction(item).IsAllowed)
        {
            using (BeginUpdate())
            {
                ExecuteCancelProduction();
                Status = ProductionControlStatus.Waiting;
                item.Order.Execute(this);
            }
            item.Order.Executed(this);
            return true;
        }
        else
        {
            Status = ProductionControlStatus.Waiting;
            return false;
        }
    }

    // Structur.PAS:450
    public virtual void ExecuteAddProduction(ProductionItem sourceItem)
    {
        using HeldLock update = BeginUpdate();
        ProductionItem newItem = sourceItem.Copy<ProductionItem>(Engine);
        newItem.SetOwner(Queue);
        if (Queue.Count == 1)
        {
            _ = ExecuteProduction(newItem);
        }
    }

    // Structur.PAS:461
    public virtual void ExecuteDeleteProduction(int index)
    {
        using HeldLock update = BeginUpdate();
        if (index == 0)
        {
            ExecuteCancelProduction();
            Queue.GetItemOrNull(index)?.Dispose();
            if (Queue.Count != 0)
            {
                _ = ExecuteProduction(Queue[0]);
            }
            else
            {
                Status = ProductionControlStatus.Idle;
            }
        }
        else
        {
            Queue.GetItemOrNull(index)?.Dispose();
        }
    }

    // Structur.PAS:475
    public virtual void ExecuteDeleteProductions()
    {
        using HeldLock update = BeginUpdate();
        ExecuteCancelProduction();
        Queue.Clear();
    }

    // Structur.PAS:514
    public virtual ExecuteResult ExecuteProductionTokenEvent(ProductionTokenEvent tokenEvent)
    {
        switch (tokenEvent.Command)
        {
            case (int)ProductionCommand.Add:
                using (BeginUpdate())
                {
                    if (!tokenEvent.Queue)
                    {
                        ExecuteDeleteProductions();
                    }

                    // This command carries the item to add.
                    ExecuteAddProduction(tokenEvent.Item!);
                }

                break;
            case (int)ProductionCommand.DeleteOne:
                ExecuteDeleteProduction(tokenEvent.Index);
                return ExecuteResult.Done;
            case (int)ProductionCommand.DeleteAll:
                ExecuteDeleteProductions();
                return ExecuteResult.Done;
            case (int)ProductionCommand.Retry:
                if (Queue.Count != 0 && Status == ProductionControlStatus.Waiting)
                {
                    _ = ExecuteProduction(Queue[0]);
                }

                return ExecuteResult.Done;
            case (int)ProductionCommand.SetLoop:
                LoopQueue = tokenEvent.Index == 1;
                Update();
                return ExecuteResult.Done;
            default:
                return ExecuteResult.Done;
        }

        return ExecuteResult.Done;
    }

    // Structur.PAS:551
    public virtual ProductionTokenEvent CreateProductionTokenEvent()
    {
        ProductionTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
        _ = tokenEvent.Location.X;
        _ = tokenEvent.Location.Y;
        _ = tokenEvent.Location.MapLevel;
        MapCoordinate location = Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        tokenEvent.Location = new MapCoordinate((sbyte)x, (sbyte)y, (sbyte)mapLevel);
        tokenEvent.Player = GetPlayer();

        return tokenEvent;
    }

    // Structur.PAS:776
    public virtual MapCoordinate Location => MapCoordinate.None;

    // intf_P1_02.inc:133
    public virtual PlayerId? GetPlayer() => throw AbstractErrorException.Create("Abstract Error");

    // Structur.PAS:279
    public virtual int QueueSizeMax => 5;

    // Structur.PAS:282
    public virtual bool IsQueueLocked()
        => Queue.Count >= QueueSizeMax
            || Queue.FindLastIndex(this, match: static (control, item) => control.LockQueueProduction(item)) >= 0;

    // Structur.PAS:837
    public virtual bool LoopableProduction(ProductionItem item) => item.Order.Loopable(this);

    // Structur.PAS:834
    public virtual bool LockQueueProduction(ProductionItem item) => item.Order.LocksQueue(this);

    // Structur.PAS:561
    public virtual bool UnitProduced() => false;

    // Structur.PAS:636
    public virtual void UnitResearched() => UnitProductions[Settings.UnitProductionIndex].Researched = true;

    // Structur.PAS:219
    public virtual void Update()
    {
        if (UpdateCount == 0)
        {
            Changed?.Invoke(this, e: EventArgs.Empty);
        }
    }

    // Structur.PAS:564
    public virtual Unit? CreateUnitProduction(int index)
    {
        if (UnitProductions.GetItemOrNull(index) is not null)
        {
            Unit unit = new(null) { Holder = CreationHolder() };
            UnitProduction? unitProduction = UnitProductions[index];
            unit.SetUnitResource(Engine.GamePack.UnitResources.GetUnitResourceOrNull(unitProduction.UnitIndex));
            return unit;
        }
        else
        {
            return null;
        }
    }

    // Structur.PAS:225
    public virtual void Activate() => RegisterGroupProduction();

    // Structur.PAS:228
    public virtual void Deactivate() => UnregisterGroupProduction();

    // Structur.PAS:804
    public virtual void NewTurn(PlayerId player)
    {
        if (Status == ProductionControlStatus.Waiting && player == GetPlayer())
        {
            if (Queue.Count != 0)
            {
                _ = ExecuteProduction(Queue[0]);
            }
            else
            {
                Status = ProductionControlStatus.Idle;
            }
        }
        else
        {
            if (Status == ProductionControlStatus.Producing && player == Settings.Player)
            {
                if (Settings.TurnsLeft > 0)
                {
                    Settings.TurnsLeft = CountDomain.StepDownByte(Settings.TurnsLeft);
                }

                if (Settings.TurnsLeft == 0)
                {
                    Queue[0].Order.Complete(this, player);
                }
            }
        }

        // City.pas:496, PrdPlace.pas:231
        if (Status == ProductionControlStatus.Producing && player == Settings.Player && Settings.TurnsLeft == 0)
        {
            Queue[0].Order.Completed(this);
        }
    }

    // Structur.PAS:347
    public virtual void PlayerChanged()
    {
        for (int i = Queue.Count - 1; i >= 1; i--)
        {
            Queue.GetItemOrNull(i)?.Dispose();
        }

        UnregisterGroupProduction();
        LoopQueue = false;
        if (Queue.Count != 0 && Status != ProductionControlStatus.Producing)
        {
            Queue.GetItemOrNull(0)?.Dispose();
            Status = ProductionControlStatus.Idle;
        }
    }

    // Structur.PAS:361
    public virtual Verdict CanExecuteProduction(ProductionItem item) => item.Order.CanExecute(this);

    // Structur.PAS:710
    public virtual bool DeleteProduction(int index)
    {
        bool canDelete = index >= 0 && index < Queue.Count;
        if (canDelete)
        {
            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            canDelete = !Engine.StrategicMap.Players[playerNumber].IsBusy;
        }
        if (canDelete)
        {
            ProductionTokenEvent tokenEvent = CreateProductionTokenEvent();
            tokenEvent.Command = (int)ProductionCommand.DeleteOne;
            tokenEvent.Index = index;
            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            Engine.StrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(playerNumber)).AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Structur.PAS:726
    public virtual bool DeleteProductions()
    {
        bool canDelete = Queue.Count != 0;
        if (canDelete)
        {
            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            canDelete = !Engine.StrategicMap.Players[playerNumber].IsBusy;
        }
        if (canDelete)
        {
            ProductionTokenEvent tokenEvent = CreateProductionTokenEvent();
            tokenEvent.Command = (int)ProductionCommand.DeleteAll;
            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            Engine.StrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(playerNumber)).AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Structur.PAS:840
    public virtual string GetProductionName(ProductionItem item) => item.Order.Name(this);

    // Structur.PAS:865
    public virtual string GetProductionNameProgressive(ProductionItem item) => item.Order.NameProgressive(this);

    // Structur.PAS:577
    public virtual int UnitProductionGold(int index)
    {
        int unitIndex = UnitProductions[index].UnitIndex;
        return Engine.GamePack.UnitResources[unitIndex].ObtainValue;
    }

    // Structur.PAS:590
    public virtual int UnitProductionMana(int index) => 0;

    // Structur.PAS:585
    public virtual int UnitProductionGoldUpkeep(int index)
    {
        UnitProduction? unitProduction = UnitProductions[index];
        return (Engine.GamePack.UnitResources[unitProduction.UnitIndex].Level + 1) * 2;
    }

    // Structur.PAS:593
    public virtual int UnitProductionManaUpkeep(int index) => 0;

    // Structur.PAS:596
    public virtual int UnitProductionTime(int index)
    {
        int unitIndex = UnitProductions[index].UnitIndex;
        return Engine.GamePack.UnitResources[unitIndex].Level;
    }

    // Structur.PAS:604
    public virtual Verdict CanProduceUnit(int index, bool isQueued) => Verdict.Allow;

    // Structur.PAS:607
    public virtual bool ProduceUnit(int index, int groupId, bool isQueued)
    {
        bool canProduce = CanProduceUnit(index, isQueued).IsAllowed;
        if (canProduce)
        {
            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            canProduce = !Engine.StrategicMap.Players[playerNumber].IsBusy;
        }
        if (canProduce)
        {
            ProductionTokenEvent tokenEvent = CreateProductionTokenEvent();
            tokenEvent.Command = (int)ProductionCommand.Add;
            tokenEvent.Queue = isQueued;
            tokenEvent.Item = new ProductionItem(null)
            {
                Holder = CreationHolder(),             // { explicit item receiver }
                Order = new ProduceUnit(index, groupId)
            };

            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            Engine.StrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(playerNumber)).AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Structur.PAS:631
    public virtual bool ProduceUnit(int index, bool isQueued) => ProduceUnit(index, groupId: 0, isQueued);

    // Structur.PAS:641
    public virtual int UnitResearchGold(int index)
    {
        int unitIndex = UnitProductions[index].UnitIndex;
        return Engine.GamePack.UnitResources[unitIndex].ObtainValue;
    }

    // Structur.PAS:649
    public virtual int UnitResearchMana(int index) => 0;

    // Structur.PAS:652
    public virtual int UnitResearchTime(int index)
    {
        int unitIndex = UnitProductions[index].UnitIndex;
        return Engine.GamePack.UnitResources[unitIndex].Level;
    }

    // Structur.PAS:660
    public virtual Verdict CanResearchUnit(int index, bool isQueued)
        => !isQueued || Queue.IndexOf(new ResearchSpell(index)) == -1
            ? Verdict.Allow
            : new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: s_actionAlreadyQueuedText));

    // Structur.PAS:670
    public virtual bool ResearchUnit(int index, bool isQueued)
    {
        bool canResearch = CanResearchUnit(index, isQueued).IsAllowed;
        if (canResearch)
        {
            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            canResearch = !Engine.StrategicMap.Players[playerNumber].IsBusy;
        }
        if (canResearch)
        {
            ProductionTokenEvent tokenEvent = CreateProductionTokenEvent();
            tokenEvent.Command = (int)ProductionCommand.Add;
            tokenEvent.Queue = isQueued;
            tokenEvent.Item = new ProductionItem(null)
            {
                Holder = CreationHolder(),             // { explicit item receiver }
                Order = new ResearchSpell(index)
            };

            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            Engine.StrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(playerNumber)).AddEvent(tokenEvent);
            // { Original returns False after successfully queueing research. }
            return false;
        }
        else
        {
            return true;
        }
    }

    // Structur.PAS:210
    public HeldLock BeginUpdate()
    {
        UpdateCount += 1;
        return new HeldLock("production update", release: EndUpdate);
    }

    // Structur.PAS:213
    private void EndUpdate()
    {
        UpdateCount -= 1;
        if (UpdateCount == 0)
        {
            Update();
        }
    }

    // Structur.PAS:316
    public void RegisterGroupProduction()
    {
        if (Status == ProductionControlStatus.Producing && Settings.GroupId != 0)
        {
            AIGroup? group = Engine.StrategicMap.AIGroupManager.Groups.FindId(Settings.GroupId);
            // Only a unit in production carries a group id.
            group?.Productions.Add(this, troop: Settings.Unit!);
        }
    }

    // Structur.PAS:327
    public void UnregisterGroupProduction()
    {
        if (Status == ProductionControlStatus.Producing && Settings.GroupId != 0)
        {
            AIGroup? group = Engine.StrategicMap.AIGroupManager.Groups.FindId(Settings.GroupId);
            // Only a unit in production carries a group id.
            group?.Productions.DeleteUnit(Settings.Unit!);

            Settings.GroupId = 0;
        }
    }

    // Structur.PAS:339
    public void GroupProductionProduced(Troop troop, int groupId)
    {
        sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
        AIGroup? group = Engine.StrategicMap.Players[playerNumber].AIGroups.FindId(groupId);
        group?.UnitProduced(this, troop);
    }

    // Structur.PAS:693
    public bool Produce(ProductionItem item, bool isQueued)
    {
        sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
        if (!Engine.StrategicMap.Players[playerNumber].IsBusy)
        {
            ProductionTokenEvent tokenEvent = CreateProductionTokenEvent();
            tokenEvent.Command = (int)ProductionCommand.Add;
            tokenEvent.Queue = isQueued;
            tokenEvent.Item = item.Copy<ProductionItem>(Engine);
            sbyte playerNumberForEvent = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            Engine.StrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(playerNumberForEvent)).AddEvent(tokenEvent);
            // { Original returns False after successfully queueing production. }
            return false;
        }
        else
        {
            return true;
        }
    }

    // Structur.PAS:741
    public Verdict RetryProductionExecution()
    {
        bool canRetry = Queue.Count != 0 && Status == ProductionControlStatus.Waiting;
        if (canRetry)
        {
            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            canRetry = !Engine.StrategicMap.Players[playerNumber].IsBusy;
        }
        if (canRetry)
        {
            Verdict verdict = CanExecuteProduction(Queue[0]);
            if (verdict.IsAllowed)
            {
                ProductionTokenEvent tokenEvent = CreateProductionTokenEvent();
                tokenEvent.Command = (int)ProductionCommand.Retry;
                sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
                Engine.StrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(playerNumber)).AddEvent(tokenEvent);
            }

            return verdict;
        }
        else
        {
            return new Verdict.Refused();
        }
    }

    // Structur.PAS:760
    public bool SetLoopQueueTo(bool isLooped)
    {
        bool canChange = isLooped != LoopQueue;
        if (canChange)
        {
            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            canChange = !Engine.StrategicMap.Players[playerNumber].IsBusy;
        }
        if (canChange)
        {
            ProductionTokenEvent tokenEvent = CreateProductionTokenEvent();
            tokenEvent.Command = (int)ProductionCommand.SetLoop;
            tokenEvent.Index = isLooped ? 1 : 0;

            sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
            Engine.StrategicMap.TokenManager.GetTokenControl(PlayerId.FromOriginal(playerNumber)).AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Structur.PAS:793
    public void ProductionDone()
    {
        using HeldLock update = BeginUpdate();
        if (LoopQueue && LoopableProduction(Queue[0]))
        {
            int count = Queue.Count;
            Queue.MoveChild(0, target: count - 1);
        }
        else
        {
            Queue.GetItemOrNull(0)?.Dispose();
        }

        if (Queue.Count != 0)
        {
            bool started = ExecuteProduction(Queue[0]);
            if (!started && !GateSwitches.EmulateOriginalBugs)
            {
                Settings.Clear();
            }
        }
        else
        {
            if (!GateSwitches.EmulateOriginalBugs)
            {
                Settings.Clear();
            }

            Status = ProductionControlStatus.Idle;
        }
    }

    private readonly record struct ResearchProduction(int ProductionIndex, int Priority);

    // Structur.PAS:890. The place of the production to research, and null when there is none.
    public int? FindOptimalResearchProduction(CombatPredictor? predictor, int gold)
    {
        sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(GetPlayer());
        Player? player = Engine.StrategicMap.Players[playerNumber];
        Unit unit = new(null)
        {
            Holder = CreationHolder()
        };
        List<ResearchProduction> productions = [];
        for (int productionIndex = UnitProductions.Count - 1; productionIndex >= 0; productionIndex--)
        {
            if (!UnitProductions[productionIndex].Researched)
            {
                bool isIncluded = UnitResearchGold(productionIndex) <= gold;
                int priority;
                if (predictor is not null)
                {
                    UnitProduction? unitProduction = UnitProductions[productionIndex];
                    unit.SetUnitResource(Engine.GamePack.UnitResources.GetUnitResourceOrNull(unitProduction.UnitIndex));
                    priority = predictor.Usefullness(unit);
                    // { Original replaces the affordability check here. }
                    isIncluded = (priority & 0b1000_0000_0000_0000_0000_0000) != 0;
                }
                else
                {
                    priority = RosterTables.GetUnitIndexAIPriority(UnitProductions[productionIndex].UnitIndex, player: player.PlayerIndex, relation: 0, engine: Engine) ?? RosterTables.NoPriority;
                }

                if (isIncluded)
                {
                    productions.Add(new ResearchProduction(productionIndex, Priority: priority));
                }
            }
        }

        int? production = null;
        if (productions.Count != 0)
        {
            productions.SortDelphiDescending(key: candidate => candidate.Priority);
            int minimum = Round(productions[0].Priority * 0.8);
            int below = productions.FindIndex(minimum, match: static (floor, candidate) => candidate.Priority < floor);
            int candidateIndex = below < 0 ? productions.Count - 1 : below - 1;

            candidateIndex = Engine.StrategicMap.Random(2) == 1 ? 0 : Engine.StrategicMap.Random(candidateIndex + 1);

            production = productions[candidateIndex].ProductionIndex;
        }
        unit.Dispose();
        return production;
    }

    private static readonly string s_actionAlreadyQueuedText = "Action already queued";
}

public enum ProductionControlStatus : byte
{
    Idle = 0, Waiting = 1, Producing = 2
}
