// Translated from Arena.pas.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.Units;
using Aow.Game.World.Map;
using static Aow.Rtl.DelphiFormat;

namespace Aow.Game.World.Structures;

public partial class Arena(CustomNode? owner) : Structure(owner)
{

    // Arena.pas:95
    public new const int ClassId = 133_276;

    // Arena.pas:212
    public override ArenaTokenEvent CreateTokenEvent()
        => new(null) { Holder = CreationHolder() };

    // Arena.pas:135
    public override ExecuteResult ExecuteTokenEvent(StructureTokenEvent tokenEvent, TokenExecutor executor)
    {
        ExecuteResult result = base.ExecuteTokenEvent(tokenEvent, executor);
        if (tokenEvent.Action == 1)
        {
            // Arena.CreateTokenEvent constructs ArenaTokenEvent for Arena actions.
            ArenaTokenEvent arenaTokenEvent = (ArenaTokenEvent)tokenEvent;
            if (CanTrainUnits(PlayerId.FromOriginal((sbyte)tokenEvent.Param), unitIds: arenaTokenEvent.UnitIds).IsAllowed)
            {
                for (int i = 0, last = arenaTokenEvent.UnitIds.Count - 1; i <= last; i++)
                {
                    int unitId = arenaTokenEvent.UnitIds[i];
                    StrategicMap strategicMap = Engine.StrategicMap;
                    Troop? troop = strategicMap.UnitControl.FindUnitInPlay(unitId);
                    if (troop is not null && UnitTrainCost(troop) is { } unitTrainCost)
                    {
                        Player? player = strategicMap.Players[tokenEvent.Param];
                        strategicMap.Players[tokenEvent.Param].SetGems(player.Gems - unitTrainCost);
                        ExecuteTrainUnit(troop);
                    }
                }

                if (PlayerIdExtensions.ToOriginal(Engine.StrategicMap.SeatedPlayer) == tokenEvent.Param)
                {
                    if (arenaTokenEvent.UnitIds.Count == 1)
                    {
                        string oneUnitTrained = AbilityRules.TranslateResourceString(Engine, text: s_oneUnitTrainedText);
                        Engine.StrategicMap.ShowMessage(oneUnitTrained);
                    }
                    else
                    {
                        string message = Format(AbilityRules.TranslateResourceString(Engine, text: s_unitsTrainedFormat), args: [arenaTokenEvent.UnitIds.Count.ToString(CultureInfo.InvariantCulture)]);
                        Engine.StrategicMap.ShowMessage(message);
                    }
                }
            }
        }

        return result;
    }

    // Arena.pas:98
    public override bool CanDoubleClick() => CanEnter(Engine.StrategicMap.SeatedPlayer);

    // Arena.pas:101. A hero, a gold-rank unit and a missing troop have no training price.
    public int? UnitTrainCost(Troop? troop)
    {
        if (troop is Hero)
        {
            // { The original rejects heroes, although ExecuteTrainUnit supports them. }
            return null;
        }

        return troop is Unit unitLocal && unitLocal.GetRank() != Unit.Rank.Gold ? (unitLocal.GetNextLevelExperience() - troop.GetExperience()) * 5 : null;
    }

    // Arena.pas:116
    public void ExecuteTrainUnit(Troop troop)
    {
        if (troop is Hero)
        {
            Troop hero = troop;
            hero.SetExperience(hero.GetNextLevelExperience());
            hero.Changed();

            return;
        }

        if (troop is Unit)
        {
            Troop troopLocal = troop;
            troopLocal.SetExperience(troopLocal.GetNextLevelExperience());
            troopLocal.Changed();
        }
    }

    // Arena.pas:159
    public Verdict CanTrainUnits(PlayerId? player, List<int> unitIds)
    {
        if (unitIds.Count != 0)
        {
            int totalCost = 0;
            int index = unitIds.Count;
            bool isTrainable = true;
            while (isTrainable && index != 0)
            {
                index -= 1;
                int unitId = unitIds[index];
                Troop? troop = Engine.StrategicMap.UnitControl.FindUnitInPlay(unitId);
                if (troop is not null)
                {
                    if (UnitTrainCost(troop) is { } cost)
                    {
                        totalCost += cost;
                    }
                    else
                    {
                        isTrainable = false;
                    }
                }
                else
                {
                    isTrainable = false;
                }
            }

            return !isTrainable
                ? new Verdict.Refused(AbilityRules.TranslatePortText(PortText.CannotTrainUnit))
                : Engine.StrategicMap.Players[player].Gems >= totalCost
                    ? Verdict.Allow
                    : new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: GameText.NotEnoughGoldText));
        }
        else
        {
            return new Verdict.Refused(AbilityRules.TranslateResourceString(Engine, text: GameText.NoUnitSelectedText));
        }
    }

    // Arena.pas:194
    public Verdict TrainUnits(PlayerId? player, List<int> units)
    {
        Verdict verdict = CanTrainUnits(player, unitIds: units);
        if (!verdict.IsAllowed)
        {
            return verdict;
        }

        if (Engine.StrategicMap.Players[player].IsBusy)
        {
            return new Verdict.Refused();
        }

        ArenaTokenEvent tokenEvent = CreateTokenEvent();
        SetupTokenEvent(tokenEvent);
        tokenEvent.UnitIds.Clear();
        tokenEvent.UnitIds.AddRange(units);
        tokenEvent.Param = PlayerIdExtensions.ToOriginal(player);
        tokenEvent.Action = 1;
        TokenControl eventControl = Engine.StrategicMap.TokenManager.GetTokenControl(player);
        eventControl.AddEvent(tokenEvent);
        return verdict;
    }

    // Arena.pas:215
    public bool CanEnter(PlayerId? player)
    {
        ArmyHexSprite? armyHexSprite = Owner.FindArmyHexSprite();
        return armyHexSprite is not null && armyHexSprite.Army.Player == player;
    }

    // Arena.pas:223
    public bool Enter()
    {
        if (CanEnter(Engine.StrategicMap.SeatedPlayer))
        {
            EnterArenaEventLog log = new(null, holder: CreationHolder()) { Arena = this };
            // CanEnter has found the army.
            ArmyHexSprite armyHexSprite = Owner.FindArmyHexSprite()!;
            List<Troop> trainable = [];
            for (int unitIndex = 0, last = armyHexSprite.Army.Units.Count - 1; unitIndex <= last; unitIndex++)
            {
                Troop? troop = armyHexSprite.Army.Units[unitIndex];
                log.UnitIds.Add(troop.UnitId);
                if (UnitTrainCost(troop) is not null)
                {
                    trainable.Add(troop);
                }
            }

            log.TrainableUnits = TroopSelection.Of(armyHexSprite.Army.Units, selected: trainable);

            _ = log.Execute(true, trigger: ExecuteTrigger.User, done: null);
            return true;
        }
        else
        {
            return false;
        }
    }

    private static readonly string s_oneUnitTrainedText = "1 unit trained";
    private static readonly string s_unitsTrainedFormat = "%s units trained";

    public new class Resource : StructureResource
    {
        public Resource(CustomNode? owner) : base(owner) => CastsShadow = true;

        // Arena.pas:253
        public new const int ClassId = 133_277;

        // Arena.pas:256
        public override int ResourceUserClassId() => Arena.ClassId;

        // Arena.pas:250
        public override string ResourceEditName() => AbilityRules.TranslateResourceString(Engine, text: s_arenaText);

        private static readonly string s_arenaText = "Arena";

    }
}
