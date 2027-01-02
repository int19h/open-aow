// Translated from GlobalTargetSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class FreezeWater : GlobalTargetSpell
{
    public override SpellPurpose Purpose => SpellPurpose.Bridge;

    // GlobalTargetSpells.pas:710
    public FreezeWater(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.FreezeWater)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_freezeWaterText);
        BaseManaCost = 5;
        SpellLevel = 3;
        MagicSphere = MagicSphere.Water;
    }

    // GlobalTargetSpells.pas:811
    public override void SetupTargetSelection(Troop source, TargetSelectionControl targetSelection)
    {
        TargetSelectionControl target = targetSelection;
        base.SetupTargetSelection(source, targetSelection: target);
        target.HexNumbers.Clear();
        for (int i = 0, last = HexGeometry.RadiusToHexNumber(2) - 1; i <= last; i++)
        {
            target.HexNumbers.Add(0);
        }
    }

    // GlobalTargetSpells.pas:823
    public override bool TargetSelected(Troop source, int x, int y, int mapLevel)
    {
        FreezeWaterTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
        tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
        tokenEvent.SetLocation(x.TruncateToSByte(), y.TruncateToSByte(), layer: mapLevel.TruncateToSByte());
        TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(source.Player);
        tokenControl.AddEvent(tokenEvent);
        return true;
    }

    public override bool ValidTargetMapField(MapField field)
    {
        if (!base.ValidTargetMapField(field))
        {
            return false;
        }

        sbyte terrainNumber = field.TerrainNumber;
        return (terrainNumber is (sbyte)TerrainType.Water or (sbyte)TerrainType.UndergroundWater) && field.FindNoneTransparentHexSprite(typeof(Structure)) is null && field.FindArmyHexSprite() is null;
    }

    public override bool ValidTargetSelectionMapField(MapField field)
    {
        if (!base.ValidTargetSelectionMapField(field))
        {
            return false;
        }

        sbyte terrainNumber = field.TerrainNumber;
        if ((terrainNumber is not (sbyte)TerrainType.Water and not (sbyte)TerrainType.UndergroundWater) || field.FindNoneTransparentHexSprite(typeof(Structure)) is not null)
        {
            return false;
        }

        ArmyHexSprite? armyHexSprite = field.FindArmyHexSprite();
        return armyHexSprite is null || !armyHexSprite.VisibleForSeatedPlayer();
    }

    private static readonly string s_freezeWaterText = "Freeze Water";
}
