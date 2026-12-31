// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.World.Movement;

namespace Aow.Game.AI.Groups;

// inherited move control, executer and state
public class DefaultMoveExecutorControl(CustomNode? owner) : AIMoveExecutorControl(owner)
{

    // AIGroup.pas:4978
    public override void CalculateMoves()
    {
        AIMoveExecutorArmyList armies;
        AIMoveExecutorMove? move;
        AIMoveResult moveResult;
        switch (_step)
        {
            case Step.CreateMoves:
                armies = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready);
                if (armies.Count != 0)
                {
                    CreateMoveModes mode = Executor.Mode.Contains(AIMoveExecutorModes.Attack)
                        ? CreateMoveModes.Surround
                        : CreateMoveModes.None;

                    (move, moveResult) = CreateMove(armies[0], units: armies[0].AllUnits(), Executor.Destination.X, Executor.Destination.Y, Executor.Destination.MapLevel, mode);
                    if (move is not null)
                    {
                        if (!Executor.Mode.Contains(AIMoveExecutorModes.Simultaneous) || (Executor.Mode.Contains(AIMoveExecutorModes.Attack) && moveResult == AIMoveResult.AtDestination))
                        {
                            Executor.ExecuteMoves();
                        }
                    }
                    else
                    {
                        armies[0].SetStatus(armies[0].AllUnits(), status: AIMoveExecutorUnitStatus.Done);
                    }
                }
                else
                {
                    if (Executor.Moves.Count != 0)
                    {
                        Executor.ExecuteMoves();
                        Enter(Executor.Mode.Contains(AIMoveExecutorModes.Attack) ? Step.TrySurround : Step.Finish);
                    }
                }

                if (Executor.Moves.Count == 0 && armies.Count == 0)
                {
                    if (Executor.Mode.Contains(AIMoveExecutorModes.Attack))
                    {
                        Enter(Step.TrySurround);
                    }
                    else
                    {
                        Done();
                    }
                }

                break;
            case Step.TrySurround:
                int index = 0;
                bool cannotMove = true;
                armies = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Done);
                while (cannotMove && index != armies.Count)
                {
                    (_, moveResult) = CreateMove(armies[index], units: armies[index].AllUnits(), Executor.Destination.X, Executor.Destination.Y, Executor.Destination.MapLevel, mode: CreateMoveModes.DoNotQueue | CreateMoveModes.Surround);
                    cannotMove = moveResult != AIMoveResult.CanMove;

                    index += 1;
                }

                if (cannotMove)
                {
                    index = 0;
                    move = null;
                    while (move is null && index != armies.Count)
                    {
                        (move, _) = CreateMove(armies[index], units: armies[index].AllUnits(), Executor.Destination.X, Executor.Destination.Y, Executor.Destination.MapLevel, mode: CreateMoveModes.None);
                        if (move is not null)
                        {
                            Executor.ExecuteMoves();
                        }

                        index += 1;
                    }
                }

                Done();
                break;
            case Step.Finish:
                Done();
                break;
            default:
                break;
        }
    }

    private Step _step;

    private void Enter(Step step)
    {
        _step = step;
        ClearDone();
    }

    protected internal override void Restart() => Enter(Step.CreateMoves);

    private enum Step
    {
        CreateMoves,
        TrySurround,
        Finish,
    }
}
