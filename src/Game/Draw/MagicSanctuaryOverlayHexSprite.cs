// Translated from MagicSanctuary.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Draw.Images;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Draw;

// Structure. FadeEndFrame
public sealed class MagicSanctuaryOverlayHexSprite(CustomNode? owner) : SingleHexSprite(owner)
{

    // The structure that makes the overlay sets it.
    public MagicSanctuary Structure { get; init; } = null!;

    private int? _fadeEndFrame;

    // MagicSanctuary.pas:75. The overlay draws two sprite levels above the sanctuary.
    public override int GetShowPriority() => Structure.GetShowPriority() + (MapObject.OverlayLevelRaise << MapObject.ShowPriorityLevelShift);

    // MagicSanctuary.pas:78
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Structure.StoredHexX, Structure.StoredHexY);
        pixelXSurface = pixelX - pixelXSurface;
        pixelYSurface = pixelY - pixelYSurface;
        // The resource of every structure has its images.
        ImageSequence? sequence = ((MapObject)Structure).Resource.ImageSequenceList!.ItemOrNull(19);
        if (sequence is not null)
        {
            int blend = 50;
            GameEngine engine = Engine;
            if (_fadeEndFrame is { } end && end > engine.StrategicMap.Frame)
            {
                int framesLeft = end - engine.StrategicMap.Frame;
                if (framesLeft <= 20)
                {
                    blend += (10 - Math.Abs(framesLeft - 10)) * 3;
                }
                else
                {
                    _fadeEndFrame = null;
                }
            }
            else
            {
                _fadeEndFrame = null;
            }

            int frameIndex = sequence.GetFrameIndex(0, offset: 0);
            ImageDraw.Required(sequence.ImageLibrary, index: frameIndex).ShowBlended(pixelXSurface + sequence.OffsetX, pixelYSurface + sequence.OffsetY, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[blend]);
        }
    }

    // MagicSanctuary.pas:105
    public void FadeUp() => _fadeEndFrame = Engine.StrategicMap.Frame + 20;
}
