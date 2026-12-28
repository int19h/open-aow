// Translated from CitySpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Audio;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;

using Aow.Game.Events;

using Aow.Game.Magic.Abilities;

using Aow.Game.Session;
using Aow.Game.Units;

using Aow.Game.World.Structures;
using static Aow.Rtl.DelphiFormat;

namespace Aow.Game.Magic.Spells;

public class AnimateRuins : CityTargetSpell
{
    // CitySpells.pas:915
    public AnimateRuins(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.AnimateRuins)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_animateRuinsText);
        CityTargetMode = CityTargetModes.Enemy | CityTargetModes.Razed;
    }

    // CitySpells.pas:938
    protected override bool ExecuteTokenEvent(CityTargetSpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        City targetCity;
        if (executeCount == 0)
        {
            targetCity = tokenEvent.GetSelectedCity();
            LocationTextEventLog log = new(null, holder: CreationHolder()) { Player = source.Player };
            string animateRuins = AbilityRules.TranslateResourceString(GetEngine(), text: s_animateRuinsText);
            log.Text = Format(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.CastFormat), args: [animateRuins]);
            log.SetLocation(level: targetCity.HexLevel, y: targetCity.HexY, x: targetCity.HexX);
            EventLog.DistributeLocationEventLog(y: targetCity.HexY, mapLevel: targetCity.HexLevel, x: targetCity.HexX, log: log, player: source.Player, execute: false);
            PlayDefaultCityEffects(source, targetCity);
            _ = targetCity.ValidateObservation(source.Player);
            // The city resources of the game all have image sequences.
            if (targetCity.Resource.ImageSequenceList!.GetImageSequence(20) is not null)
            {
                ImageSequenceAnimation animation = new(null, show: ShowAnimation) { Holder = CreationHolder() };
                animation.SetImageSequence(targetCity.Resource.ImageSequenceList.ImageSequences[20]);
                animation.SetPixelXOffset(animation.PixelXOffset - 16);
                animation.SetPixelYOffset(animation.PixelYOffset - 16);
                int hexLevel2 = targetCity.HexLevel;
                int hexY2 = targetCity.HexY;
                int targetCityHexX = targetCity.HexX;
                _ = GetEngine().StrategicMap.PlaceHex(animation, targetCityHexX, hexY2, mapLevel: hexLevel2);
            }

            return true;
        }
        else
        {
            if (executeCount == 50)
            {
                targetCity = tokenEvent.GetSelectedCity();
                targetCity.SetRace(RaceNumber.ToOriginal(GetEngine().StrategicMap.Players.GetPlayers(source.Player).PlayerRace));
                targetCity.SetRazed(false);
                int citySize = targetCity.Size;
                int count = GetEngine().StrategicMap.Random(citySize * 2) + 1;
                for (int i = 0; i <= count; i++)
                {
                    Unit unit = new(null) { Holder = CreationHolder() };
                    int random = GetEngine().StrategicMap.Random(2);
                    unit.SetUnitResource(GetEngine().GamePack.UnitResources.GetUnitResource(UndeadUnitResourceIds[random]));
                    int hexLevel = targetCity.HexLevel;
                    int hexY = targetCity.HexY;
                    _ = unit.Place(targetCity.HexX, hexY, mapLevel: hexLevel, source.Player, mode: UnitPlaceModes.ScanArea);
                    unit.EndCreationHold();
                }

                CastingDone(source, mana: tokenEvent.EventMana);
                return false;
            }
            else
            {
                return true;
            }
        }
    }

    // CitySpells.pas:924
    public override bool ValidTargetCity(Troop source, City targetCity)
    {
        bool result = base.ValidTargetCity(source, targetCity);
        return result && targetCity.GetRazed();
    }

    // CitySpells.pas:930
    public void ShowAnimation(Animation animation, int x, int y, in LockedSurface lockedSurface)
    {
        // The spell builds an image sequence. Another animation fails. Null stays null.
        ImageSequenceAnimation imageSequenceAnimation = (ImageSequenceAnimation)animation;
        // The spell sets the sequence before it places the animation.
        if (imageSequenceAnimation.ImageSequence!.GetUnloopedFrameIndex(imageSequenceAnimation.FrameCounter) == 0 && GetEngine().AnimationDetail != 0)
        {
            // The sample is presentation: it comes from the sound generator (issue 417).
            int random = SoundRandom.Pick(2);
            _ = AudioPlayback.PlaySample(AbilityRules.ExplosionSfx[random]);
        }
    }

    private static readonly string s_animateRuinsText = "Animate Ruins";

    private static ReadOnlySpan<int> UndeadUnitResourceIds => [198, 201];
}
