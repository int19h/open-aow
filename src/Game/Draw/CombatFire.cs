// Translated from CombatFire.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.Host;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Draw;

public sealed class CombatFire(CustomNode? owner) : SingleHexSprite(owner), ITurnCycle
{
    // CombatFire.pas:80
    public new const int ClassId = 2_229_578;

    private int _xShift;
    private int _yShift;
    private CombatPlayerId _player;
    private bool _firstTurn;

    // CombatFire.pas:119
    public void StartCombatTurnAfterChildren()
    {
        if (!Engine.CombatMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            NewTurn();
        }
    }

    // A unit with fire protection pays the smaller penalty. Either penalty saturates at the stored move cost.
    private const int ProtectedMovePenalty = 10;
    private const int OpenMovePenalty = 20;

    // CombatFire.pas:114
    public override int Level => MapObject.ForegroundSpriteLevel;

    // CombatFire.pas:117. The same foreground band as the other battle effects.
    public override int GetShowPriority() => MapObject.ForegroundSpriteLevel << MapObject.ShowPriorityLevelShift;

    // CombatFire.pas:146
    public override HexSpriteMoveOnResult CanMoveOn(in HexSpriteMoveOnInfo info, HexSpriteMoveOnResult moveResult)
    {
        if (info.HexNumber == 0)
        {
            // A negative cost is impassable (docs/specs/deviations.md section 44). The penalty is not added to it.
            if (moveResult.Code < 0)
            {
                return moveResult;
            }

            int penalty = ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.GetAbilityEnabled(AbilityId.FireImmunity)
                ? 0
                : ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.GetAbilityEnabled(AbilityId.FireProtection) ? ProtectedMovePenalty : OpenMovePenalty;

            return moveResult with { Code = moveResult.Code > sbyte.MaxValue - penalty ? sbyte.MaxValue : moveResult.Code + penalty };
        }

        return moveResult;
    }

    // CombatFire.pas:89
    public override void Activate()
    {
        base.Activate();
        _xShift = PresentationRandom.Draw(10) + 11;
        _yShift = PresentationRandom.Draw(10) + 11;
        _player = Engine.CombatMap.CurrentCombatPlayer;
        _firstTurn = true;
    }

    // CombatFire.pas:98
    public void NewTurn()
    {
        if (_firstTurn)
        {
            _firstTurn = false;
        }
        else
        {
            GameEngine engine = Engine;
            CombatMap combatMap = engine.CombatMap;
            if (combatMap.CurrentCombatPlayer == _player)
            {
                int fireHexY = HexY;
                int fireHexX = HexX;
                combatMap.MapContainer[0].GetField(fireHexX, fireHexY).Visit<ICombatStrikeTarget>(static (target, visit) => target.TakeFireDamage(visit));
                for (int hexNumber = 1; hexNumber <= HexGeometry.NeighborCount; hexNumber++)
                {
                    int centerHexY = HexY;
                    (int neighborHexX, int neighborHexY) = HexGeometry.CenterHexNumberToHex(HexX, centerHexY, hexNumber: hexNumber);
                    if (neighborHexX > 0 && neighborHexY > 0)
                    {
                        EffectPaths.CreateFire(50, neighborHexX, neighborHexY, engine: engine);
                    }
                }

                Dispose();
            }
        }
    }

    // CombatFire.pas:126
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        int surfaceX = TacticalArithmetic.Subtract(pixelX, right: pixelXSurface, procedure: "TCombatFire.Show");
        pixelXSurface = surfaceX;
        int surfaceY = TacticalArithmetic.Subtract(pixelY, right: pixelYSurface, procedure: "TCombatFire.Show");
        pixelYSurface = surfaceY;
        GameEngine engine = Engine;
        ImageSequence? sequence = engine.GamePack.ImageSequences.ItemOrNull(60);
        if (sequence is not null)
        {
            do
            {
                int imageIndex = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                if (imageIndex != -1)
                {
                    int sequenceY = TacticalArithmetic.Add(pixelYSurface, right: sequence.OffsetY, procedure: "TCombatFire.Show");
                    int imageY = TacticalArithmetic.Add(sequenceY, right: _yShift, procedure: "TCombatFire.Show");
                    int sequenceX = TacticalArithmetic.Add(pixelXSurface, right: sequence.OffsetX, procedure: "TCombatFire.Show");
                    int imageX = TacticalArithmetic.Add(sequenceX, right: _xShift, procedure: "TCombatFire.Show");
                    ImageDraw.Required(sequence.ImageLibrary, index: imageIndex).Show(imageX, imageY, lockedSurface);
                }

                sequence = sequence.Next;
            }
            while (sequence is not null);
        }
    }
}
