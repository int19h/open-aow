// Translated from AoWE.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Commands;

public class ArmyDefaultMoveTokenEvent(CustomNode? owner) : MoveArmyTokenEvent(owner)
{
    public new const int ClassId = 135_428;
}
