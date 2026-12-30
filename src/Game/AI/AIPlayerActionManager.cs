// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;

namespace Aow.Game.AI;

// registered classes
public sealed class AIPlayerActionManager(CustomNode? owner) : EngineObject(owner)
{
    private readonly List<AIPlayerActionClass> _registeredClasses = [];

    // AI.pas:48
    public int Count => _registeredClasses.Count;

    // AI.pas:53
    // Only classes are registered, so every slot below the count holds one.
    public AIPlayerActionClass this[int index] => _registeredClasses[index];

    // AI.pas:63
    public void RegisterClasses(ReadOnlySpan<AIPlayerActionClass> classes)
    {
        foreach (AIPlayerActionClass actionClass in classes)
        {
            if (_registeredClasses.IndexOf(actionClass) != -1)
            {
                throw new InvalidOperationException("AIPlayerAction already Registered");
            }

            _registeredClasses.Add(actionClass);
        }

        _registeredClasses.SortDelphi(CompareAIPlayerActionClasses);
    }

    private static int CompareAIPlayerActionClasses(AIPlayerActionClass? firstClass, AIPlayerActionClass? secondClass) => secondClass!.Priority - firstClass!.Priority;
}
