// Translated from GlobalEnchantmentSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Audio;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;

using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class FireMastery : GlobalEnchantmentSpell
{
    // GlobalEnchantmentSpells.pas:1733
    public FireMastery(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.FireMastery)
    {
        SpellType = SpellType.Global;
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.FireMasteryText);
        BaseManaCost = 1;
        SpellLevel = 4;
        MagicSphere = MagicSphere.Fire;
        CastDuration = 40;
        AIBasePriority = 1_000;
    }

    // GlobalEnchantmentSpells.pas:1792
    public override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        if (executeCount == 0)
        {
            MapCoordinate location = source.Location;
            int x = location.X;
            int y = location.Y;
            int mapLevel = location.MapLevel;
            SpellTargets.NotifySpellSphere(source.Player, sphere: MagicSphere.Fire, engine: Engine);
            _ = Engine.StrategicMap.ValidateObservation(source.Player, x, y, mapLevel, radius: 0);
            StrategicMap strategicMap = Engine.StrategicMap;
            Animation animation = new(null, show: ShowAnimation)
            {
                Holder = CreationHolder(),
                AnimationLevel = 27
,
                AnimationMap = strategicMap,
                Tag = strategicMap.ViewWidth.TruncateToUInt16() | (strategicMap.ViewHeight << 16)
            };
            animation.Activate();

            _ = CastSounds.Play(0);
            CastingDone(source, mana: tokenEvent.EventMana);
        }
        if (executeCount == 20)
        {
            _ = base.ExecuteTokenEvent(tokenEvent, source, executeCount: 0);
            return false;
        }
        else
        {
            return true;
        }
    }

    // GlobalEnchantmentSpells.pas:1746
    public override GlobalEnchantment CreateEnchantment() => new FireMasteryEnchantment(null, holder: CreationHolder());

    public void ShowAnimation(Animation animation, int pixelXSurface, int pixelYSurface, in LockedSurface surface)
    {
        int chance = Engine.AnimationDetail switch { 0 => 2, 2 => 5, _ => 3 };
        StrategicMap? map = Engine.StrategicMap;
        MapLevel level = map.MapContainer[map.ViewMapLevel];
        int maxX = map.ViewHexX + map.ViewWidthHex - 1, maxY = map.ViewHexY + map.ViewHeightHex - 1;
        for (int x = map.ViewHexX; x <= maxX; x++)
        {
            (int pixelX, int pixelY) = HexGeometry.HexToPixel(x, map.ViewHexY);
            pixelX = pixelX - pixelXSurface + 16;
            pixelY = pixelY - pixelYSurface + 16;
            for (int y = map.ViewHexY; y <= maxY; y++, pixelY += 32)
            {
                MapField field = level.GetField(x, y);
                if (field.TerrainNumber is (sbyte)TerrainType.Earth or (sbyte)TerrainType.Rock or (sbyte)TerrainType.Border || map.SeatedPlayer is null || (map.ExplorationEnabled && !field.GetExplored(map.SeatedPlayer)))
                {
                    continue;
                }

                PresentationRandom.Seed = field.HexX + (field.HexY * 8) + (field.FogCount * 65_536);
                if (PresentationRandom.Draw(100) >= chance)
                {
                    continue;
                }

                int delay = PresentationRandom.Draw(40);
                _ = CastImages.Show(0, pixelX, pixelY, frame: animation.FrameCounter - delay, lockedSurface: surface);
                if (animation.FrameCounter == delay && Engine.AnimationDetail != 0)
                {
                    _ = AudioPlayback.PlaySample(AbilityRules.ExplosionSfx[x % 2]);
                }
            }
        }
        if (animation.FrameCounter == 90)
        {
            animation.Dispose();
        }
    }
}
