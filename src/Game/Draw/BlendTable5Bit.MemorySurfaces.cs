
namespace Aow.Game.Draw;

public sealed partial class BlendTable5Bit
{
    public override void Assign(BlendTable source)
    {
        if (source is BlendTable5Bit table)
        {
            Array.Copy(table.Table, destinationArray: Table, length: ChannelCount * ChannelCount);
        }
    }
}
