// Translated from GlobalSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

// inherited name, spell ID, mana, sphere, level, type, sounds, images
public class AnimateHero : Spell
{
    // GlobalSpells.pas:1080
    public AnimateHero(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.AnimateHero)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_animateHeroText);
        SpellType = SpellType.Global;
        BaseManaCost = 0;
        SpellLevel = 2;
        MagicSphere = MagicSphere.Cosmos;
    }

    // GlobalSpells.pas:1091
    public override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        if (executeCount == 0)
        {
            MapCoordinate location = source.GetLocation();
            int x = location.X;
            int y = location.Y;
            int mapLevel = location.MapLevel;
            _ = GetEngine().StrategicMap.ValidateObservation(source.Player, x, y, mapLevel, radius: 0);
            TwinkleAnimation animation = new(null) { Holder = CreationHolder() };
            animation.Setup(CastImages.GetImageSequence(0), mode: TwinkleModes.Rotate, count: 50, radius: 64, duration: 50, startDelay: 30);
            _ = GetEngine().StrategicMap.PlaceHex(animation, x, y, mapLevel: mapLevel);
            StrategicMap strategicMap = GetEngine().StrategicMap;
            if (source.Player == strategicMap.SeatedPlayer || strategicMap.Watching(x, y, mapLevel: mapLevel, radius: 0))
            {
                _ = CastSounds.Play(0);
            }
        }
        if (executeCount == 20)
        {
            // The last free hex can go between the activation and the arrival.
            if (HeroArrival.ListDeadWithRoom(this, source) is not { } heroes)
            {
                HeroArrival.ShowNoRoom(this, source);
                return false;
            }

            if (heroes.Count != 0)
            {
                int count = heroes.Count;
                Hero hero = heroes[GetEngine().StrategicMap.Random(count)];
                hero.Animate();
                ArmyHexSprite armyHexSprite = HeroArrival.Place(hero, source);
                LocationTextEventLog log = new(null, holder: CreationHolder())
                {
                    Player = source.Player,
                    Text = DelphiFormat.Format(AbilityRules.TranslateResourceString(GetEngine(), text: s_animatedFormat), args: [hero.HeroName]),
                };
                log.SetLocation(level: armyHexSprite.HexLevel, y: armyHexSprite.HexY, x: armyHexSprite.HexX);
                EventLog.DistributeLocationEventLog(y: armyHexSprite.HexY, mapLevel: armyHexSprite.HexLevel, x: armyHexSprite.HexX, log: log, player: source.Player, execute: false);
                if (hero.OfferToJoin(source.Player))
                {
                    HeroEmergeEventLog emergeLog = new(null, holder: CreationHolder());
                    emergeLog.Setup(hero, source.Player, mode: HeroEmergeEventLog.HeroJoinMode.Resurrected);
                    _ = emergeLog.Execute(true, trigger: ExecuteTrigger.Event, done: null);
                }
                else
                {
                    ArmyInfoEventLog infoLog = new(null, holder: CreationHolder());
                    int indexOf = armyHexSprite.Army.Units.IndexOf(hero);
                    infoLog.ArmyView.Setup(armyHexSprite.Army, selection: (1 << indexOf).TruncateToByte());
                    infoLog.Selection = 255;
                    infoLog.Player = source.Player;
                    string noJoinAnimate = AbilityRules.TranslateResourceString(GetEngine(), text: s_noJoinAnimateText);
                    infoLog.Messages.Text = noJoinAnimate;
                    infoLog.Triggers = ExecuteTriggers.Event;
                    _ = infoLog.Execute(true, trigger: ExecuteTrigger.Event, done: null);
                }
            }
            else
            {
                if (source.Player == GetEngine().StrategicMap.SeatedPlayer)
                {
                    string noHeroAnswersYourCall = AbilityRules.TranslateResourceString(GetEngine(), text: GameText.NoHeroAnswersYourCallText);
                    GetEngine().StrategicMap.ShowMessage(noHeroAnswersYourCall);
                    _ = GetEngine().GamePack.SpellControl[SpellId].CastSounds.Play(0);
                }
            }

            CastingDone(source, mana: tokenEvent.EventMana);
            return false;
        }
        else
        {
            return true;
        }
    }

    // The original starts the spell without a hex that can take the hero (deviations.md section 140).
    public override Verdict CanActivate(Troop source)
        => base.CanActivate(source) is { IsAllowed: false } refusal ? refusal : HeroArrival.Allows(this, heroes: HeroArrival.ListDeadWithRoom(this, source));

    // GlobalSpells.pas:1166
    public override bool Activate(Troop source)
    {
        _ = base.Activate(source);
        if (CanActivate(source).IsAllowed && !GetEngine().StrategicMap.Players.GetPlayers(source.Player).GetBusy())
        {
            SpellTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
            tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: GetCastingManaWithOriginalSlip());
            TokenControl tokenControl = GetEngine().StrategicMap.TokenManager.GetTokenControl(source.Player);
            tokenControl.AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    private static readonly string s_animateHeroText = "Animate Hero";
    private static readonly string s_noJoinAnimateText = "Who dares to call me! Do you really think I would serve you?!";
    private static readonly string s_animatedFormat = "%s animated";
}
