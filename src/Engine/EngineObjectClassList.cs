// Translated from Engine.pas.
using Aow.Rtl;

namespace Aow.Engine;

// a TList of class references
public class EngineObjectClassList : DelphiList<EngineClass>
{
    // Engine.pas:8296
    protected internal EngineClass? GetEngineClass(int index) => this[index];

    public sealed class ClassesAccessor(EngineObjectClassList target)
    {
        public EngineClass? this[int index] => target.GetEngineClass(index);
    }

    public ClassesAccessor EngineClasses => new(this);
}
