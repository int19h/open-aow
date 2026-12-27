// Translated from Engine.pas.
using Aow.Rtl;

namespace Aow.Engine.Nodes;

// The child slots of a TENode or a TEChangeNotifyNode, in stored order. An empty slot holds null,
// and the slot index is the stored slot. The storage and the sorts are the TList ones, so the
// order of equal keys stays as the original keeps it. A slot past Count holds null.
public sealed class EngineObjectList : DelphiList<EngineObject>;
