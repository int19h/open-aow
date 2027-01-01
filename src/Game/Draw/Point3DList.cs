namespace Aow.Game.Draw;

// FList, the owned points
public sealed class Point3DList
{
    private readonly List<Point3D?> _list;

    // aowFX.pas:93
    public Point3DList() => _list = [];

    // aowFX.pas:108
    public void Clear()
    {
        for (int i = 0, last = _list.Count - 1; i <= last; i++)
        {
            _ = GetXYZ(i);
        }

        _list.Clear();
    }

    // aowFX.pas:117
    public void Add(Point3D? xYZ) => _list.Add(xYZ);

    // aowFX.pas:122
    public void Delete(int index) => _list.RemoveAt(index);

    // aowFX.pas:128
    public Point3D? GetXYZ(int index) => index >= 0 && index < _list.Count ? _list[index] : null;

    public int Count => _list.Count;

    // A reader passes the index of a point in the list. An index outside the list still reads as null,
    // and a reader that asks for one asks GetXYZ.
    public Point3D this[int index] => GetXYZ(index)!;

    // The list has a point where a reader asks for the last one.
    public Point3D Last => this[Count - 1];
}
