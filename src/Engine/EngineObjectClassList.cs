// Translated from Engine.pas.
using Aow.Rtl;

namespace Aow.Engine;

// a TList of class references
public class EngineObjectClassList : DelphiList<EngineClass>
{
    public sealed class ClassesAccessor(EngineObjectClassList target)
    {
        public EngineClass? this[int index] => target[index];
    }

    public ClassesAccessor EngineClasses => new(this);
}
