// Translated from Engine.pas.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Game;
using Aow.Rtl;

namespace Aow.Engine.Storage;

// Visits every string of an object tree through TranslateString and TranslateStrings. Nothing
// is read or written. The visit is MainPersist, and the persister is not loading, so the visit
// clears nothing.
public class TranslateVisit(GameEngine engine)
{
    // Answers true to go on after the failure.
    public delegate bool TranslateErrorHandler(string message);

    private TranslateErrorHandler? _onError;

    public GameEngine Engine { get; } = engine;

    public void SetErrorHandler(TranslateErrorHandler handler) => _onError = handler;

    // Engine.pas:10865
    // A failure reports "Error reading object" and rethrows unless the handler continues.
    public virtual void Object(EngineObject engineObject, int id)
    {
        try
        {
            engineObject.MainPersist(new TranslatePersister(this, node: engineObject));
        }
        catch
        {
            bool canContinue = false;
            if (_onError is not null)
            {
                int classId = engineObject.EngineClass.ClassId;
                canContinue = _onError($"Error reading object (cid:{classId.ToString(CultureInfo.InvariantCulture)})");
            }

            if (!canContinue)
            {
                throw;
            }
        }
    }

    // Engine.pas:10887
    public virtual void Children(CustomNode node, int id)
    {
        for (int i = 0, last = node.Count - 1; i <= last; i++)
        {
            EngineObject? child = node.GetChildOrNull(i);
            if (child is not null && child.Owner == node && !child.GetControlStyle().Contains(EngineServices.Shared) && child.GetControlStyle().Contains(EngineServices.Stored))
            {
                Object(child, id: i);
            }
        }
    }

    // Engine.pas:10901
    // The member of the holder is the place of the text in a translation.
    public virtual void TranslateStrings(EngineObject holder, string member, DelphiStringCollection lines)
    {
    }

    /// <summary>
    /// Whether the objects take this for the translate stream of the original, which visits a live
    /// object as a load does. False visits them as a save does.
    /// </summary>
    internal virtual bool TranslatesText => true;

    /// <summary>The value for a member that holds a place of the map. The base leaves every place.</summary>
    internal virtual (int X, int Y, int Level) Place(EngineObject holder, string member, (int X, int Y, int Level) place) => place;

    // Engine.pas:10905
    public virtual void TranslateString(EngineObject holder, string member, ref string value)
    {
    }
}
