// Translated from FleeLoc.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl.Host;
namespace Aow.Game.World;

public class FleeLocation(CustomNode? owner) : MapObject(owner)
{

    // FleeLoc.pas:76
    public new const int ClassId = 2_229_544;

    // FleeLoc.pas:110. The exit highlight fades to this alpha.
    private const int HighlightAlpha = 50;

    // FleeLoc.pas:145. Each frame steps the highlight by this much.
    private const int HighlightAlphaStep = 5;

    // FleeLoc.pas:125. An attacker pays this to step onto the exit.
    private const int ExitMoveCost = 25;

    private bool _highlighted;
    private int _alpha;
    private int _alphaStep;

    // FleeLoc.pas:76. $68000000 packs the structure band above the hex coordinates.
    public override int GetShowPriority() => PackShowPriority(StructureSpriteLevel, row: HexY, column: HexX);

    // FleeLoc.pas:151
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        if (_alpha > 0)
        {
            (int x, int y) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
            int surfaceY = TacticalArithmetic.Subtract(y, right: pixelYSurface, procedure: "TFleeLocation.Show");
            int surfaceX = TacticalArithmetic.Subtract(x, right: pixelXSurface, procedure: "TFleeLocation.Show");
            int imageX = TacticalArithmetic.Subtract(surfaceX, right: HexGeometry.PixelOrigin, procedure: "TFleeLocation.Show");
            ImageDraw.Required(base.Resource.ImageLibrary, index: 0).ShowBlended(imageX, surfaceY, lockedSurface, table: GraphicsState.AlphaBlendTable.LookupTables[_alpha]);
        }
    }

    // The original asks for the player at the move and at the highlight, and for the side at the move cost. An ally of
    // the defender left the battle there (deviations.md section 224).
    internal static bool IsExitOf(TacticalBattleUnit unit) => GateSwitches.EmulateOriginalBugs
        ? unit.CombatPlayer != unit.Engine.CombatMap.Combat.CombatData.DefenderPlayer
        : unit.Side == CombatSideIndex.Attacker;

    // FleeLoc.pas:120
    public override HexSpriteMoveOnResult CanMoveOn(in HexSpriteMoveOnInfo info, HexSpriteMoveOnResult moveResult)
    {
        if (info.HexNumber == 0)
        {
            int cost = ((CombatMoveControl)info.Sender).UnitHexSprite.Unit.Side == CombatSideIndex.Attacker
                ? ExitMoveCost
                : ((MoveControl)info.Sender).MovePointTable.CostOf(info.MapField.TerrainNumber, overlayIndex: info.MapField.OverlayType.ToOriginal() - MovementTables.FirstOverlay);

            return new HexSpriteMoveOnResult(cost, Done: true);
        }

        return moveResult;
    }

    // FleeLoc.pas:111
    public override void Activate()
    {
        base.Activate();
        CombatMap combatMap = Engine.CombatMap;
        combatMap.FrameStarted += NewFrame;
        _highlighted = combatMap.Status.Contains(HexSpriteMapStatuses.Editting);
        _alpha = _highlighted ? HighlightAlpha : 0;

        combatMap.FleeLocations.Add(this);
    }

    // FleeLoc.pas:65
    public override void Deactivate()
    {
        FindEngine()?.CombatMapOrNull?.FrameStarted -= NewFrame;
        base.Deactivate();
    }

    // FleeLoc.pas:90
    public override bool CanSelect(int pixelX, int pixelY) => true;

    // FleeLoc.pas:79
    public override MapObjectResourceList GetResourceList(GameEngine engine) => engine.GamePack.CombatResources;

    // FleeLoc.pas:87
    public override bool CanPlace(MapContainer mapContainer, int hexX, int hexY, int hexLevel) => true;

    // FleeLoc.pas:93
    public override bool PlaceHex(MapContainer mapContainer, int hexX, int hexY, int hexLevel)
    {
        if (!EditMode)
        {
            MapField mapField = mapContainer.GetField(hexX, hexY, hexLevel);
            EngineObject? oldHex = mapField.FindOwnedChild(Hexes.BorderHex.ClassId);
            if (oldHex is not null)
            {
                oldHex.Dispose();
                _ = Engine.GamePack.CombatHexes.Place(Engine.CombatMap.MapContainer, hexX, hexY, mapLevel: 0, terrainType: TerrainType.Grass);
            }
        }

        return base.PlaceHex(mapContainer, hexX, hexY, hexLevel);
    }

    // FleeLoc.pas:132
    public void NewFrame(object? sender, EventArgs e)
    {
        bool isHighlighted = false;
        CombatMap combatMap = Engine.CombatMap;
        if (combatMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            isHighlighted = true;
        }
        else
        {
            if (combatMap.UnitSelection.TacticalBattleUnitHexSprite is not null && combatMap.UnitSelection.TacticalBattleUnitHexSprite.Unit.CombatPlayer == combatMap.SeatedCombatPlayer && IsExitOf(combatMap.UnitSelection.TacticalBattleUnitHexSprite.Unit))
            {
                isHighlighted = true;
            }
        }

        if (isHighlighted != _highlighted)
        {
            _highlighted = isHighlighted;
            _alphaStep = _highlighted ? HighlightAlphaStep : -HighlightAlphaStep;
        }
        else
        {
            if ((_alpha > 0 && _alphaStep < 0) || (_alpha < HighlightAlpha && _alphaStep > 0))
            {
                TacticalArithmetic.AddTo(ref _alpha, amount: _alphaStep, procedure: "TFleeLocation.NewFrame");
            }
        }
    }

    public new class Resource(CustomNode? owner) : MapObjectResource(owner)
    {

        // FleeLoc.pas:163
        public new const int ClassId = 2_229_545;

        // FleeLoc.pas:169
        public override int ResourceUserClassId() => FleeLocation.ClassId;

        // FleeLoc.pas:166
        public override string ResourceEditName() => "Combat Flee Location";

    }
}
