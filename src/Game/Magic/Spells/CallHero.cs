// Translated from GlobalSpells.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Magic.Spells;

// inherited name, spell ID, mana, sphere, level, type, sounds, images
public class CallHero : Spell
{
    // GlobalSpells.pas:1184
    public CallHero(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.CallHero)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_callHeroText);
        SpellType = SpellType.Global;
        BaseManaCost = 0;
        SpellLevel = 2;
        MagicSphere = MagicSphere.Cosmos;
    }

    // GlobalSpells.pas:1250
    public override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        _ = base.ExecuteTokenEvent(tokenEvent, source, executeCount);
        MapCoordinate location = source.GetLocation();
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        // The last free hex can go between the activation and the arrival.
        if (ListCallable(source) is not { } callable)
        {
            HeroArrival.ShowNoRoom(this, source);
            return false;
        }

        Hero? hero = FindCallHero(source, callable: callable);
        if (hero is not null)
        {
            if (hero.Owner is null)
            {
                hero.SetHitPoints((sbyte)hero.GetHits());
            }

            ArmyHexSprite armyHexSprite = HeroArrival.Place(hero, source);
            StrategicMap strategicMap = GetEngine().StrategicMap;
            bool showSource = strategicMap.SeatedPlayer == source.Player || strategicMap.VisibleForPlayer(x, y, mapLevel, player: strategicMap.SeatedPlayer);
            StrategicMap engineStrategicMap = GetEngine().StrategicMap;
            bool isTargetVisible = engineStrategicMap.SeatedPlayer == source.Player;
            if (!isTargetVisible)
            {
                int hexLevel = armyHexSprite.HexLevel;
                int hexY = armyHexSprite.HexY;
                int hexX = armyHexSprite.HexX;
                isTargetVisible = engineStrategicMap.VisibleForPlayer(hexX, hexY, hexLevel, player: engineStrategicMap.SeatedPlayer);
            }

            bool showTarget = isTargetVisible;
            ImageSequenceAnimation animation;
            if (showSource)
            {
                GamePack gamePack = GetEngine().GamePack;
                if (gamePack.SpellControl[SpellId].CastImages.GetImageSequence(0) is not null)
                {
                    animation = new ImageSequenceAnimation(null) { Holder = CreationHolder() };
                    animation.SetImageSequence(gamePack.SpellControl[SpellId].CastImages.GetImageSequence(0));
                    _ = GetEngine().StrategicMap.PlaceHex(animation, x, y, mapLevel: mapLevel);
                }
            }

            if (showTarget)
            {
                GamePack engineGamePack = GetEngine().GamePack;
                if (engineGamePack.SpellControl[SpellId].CastImages.GetImageSequence(0) is not null)
                {
                    animation = new ImageSequenceAnimation(null) { Holder = CreationHolder() };
                    animation.SetImageSequence(engineGamePack.SpellControl[SpellId].CastImages.GetImageSequence(0));
                    int hexLevel = armyHexSprite.HexLevel;
                    int hexY = armyHexSprite.HexY;
                    int hexX = armyHexSprite.HexX;
                    _ = GetEngine().StrategicMap.PlaceHex(animation, hexX, hexY, mapLevel: hexLevel);
                }
            }

            StrategicMap centerViewToStrategicMap = GetEngine().StrategicMap;
            if (centerViewToStrategicMap.SeatedPlayer == source.Player)
            {
                int hexLevel = armyHexSprite.HexLevel;
                int hexY = armyHexSprite.HexY;
                int hexX = armyHexSprite.HexX;
                centerViewToStrategicMap.CenterViewTo(hexX, hexY, hexLevel);
            }
            else
            {
                int hexLevel = armyHexSprite.HexLevel;
                int hexY = armyHexSprite.HexY;
                int hexX = armyHexSprite.HexX;
                _ = GetEngine().StrategicMap.ValidateObservation(source.Player, hexX, hexY, hexLevel, radius: 0);
            }

            StrategicMap watchingStrategicMap = GetEngine().StrategicMap;
            bool isWatched = watchingStrategicMap.SeatedPlayer == source.Player || watchingStrategicMap.Watching(x, y, mapLevel: mapLevel, radius: 0);
            if (!isWatched)
            {
                int hexLevel = armyHexSprite.HexLevel;
                int hexY = armyHexSprite.HexY;
                int hexX = armyHexSprite.HexX;
                isWatched = watchingStrategicMap.Watching(hexX, hexY, mapLevel: hexLevel, radius: 0);
            }

            if (isWatched)
            {
                _ = GetEngine().GamePack.SpellControl[SpellId].CastSounds.Play(0);
            }
        }
        else
        {
            if (GetEngine().StrategicMap.SeatedPlayer == source.Player)
            {
                string noHeroAnsweredYourCall = AbilityRules.TranslateResourceString(GetEngine(), text: s_noHeroAnsweredYourCallText);
                GetEngine().StrategicMap.ShowMessage(noHeroAnsweredYourCall);
                _ = GetEngine().GamePack.SpellControl[SpellId].CastSounds.Play(0);
            }
        }

        GetEngine().GamePack.SpellControl[SpellId].CastingDone(source, mana: tokenEvent.EventMana);
        return false;
    }

    // The original starts the spell without a hex that can take the hero (deviations.md section 140).
    public override Verdict CanActivate(Troop source)
        => base.CanActivate(source) is { IsAllowed: false } refusal ? refusal : HeroArrival.Allows(this, heroes: ListCallable(source));

    // The heroes that can come: those on the map, and without one of them those that wait off the map. Null when
    // there are heroes and no hex takes one of them.
    private List<Hero>? ListCallable(Troop source)
    {
        List<Hero>? onMap = HeroArrival.ListWithRoom(this, source, isWanted: IsCallableOnMap);
        if (onMap is { Count: > 0 })
        {
            return onMap;
        }

        List<Hero>? offMap = HeroArrival.ListWithRoom(this, source, isWanted: IsCallableOffMap);
        return offMap is { Count: 0 } ? onMap : offMap;
    }

    // The test of the owner says that the army is there.
    private static bool IsCallableOnMap(Hero hero)
        => hero.Player == PlayerId.Independent && hero.Owner is Army && hero.ArmyOwner!.Location.IsPlaced;

    private static bool IsCallableOffMap(Hero hero)
        => !hero.UnitStatus.Contains(UnitStatuses.Killed) && PlayerIdExtensions.ToOriginal(hero.Player) <= 0 && hero.Owner is null;

    // GlobalSpells.pas:1195
    public override bool Activate(Troop source)
    {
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

    // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
    private readonly record struct CalledHero(Hero Hero, int Weight)
    {
        public bool Equals(CalledHero other)
            => throw new NotSupportedException("CalledHero does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("CalledHero does not support identity hashing on the game thread (issue 417).");
    }

    // GlobalSpells.pas:1212
    private Hero? FindCallHero(Troop source, List<Hero> callable)
    {
        List<CalledHero> heroes = [.. callable.Select(hero => new CalledHero(hero, Weight: hero.OfferToJoin(source.Player) ? 10 : 1))];
        Hero? result;
        if (heroes.Count != 0)
        {
            GetEngine().Random.Seed = GetEngine().StrategicMap.Random(16777215);
            int index = heroes.PickWeightedIndex(weight: calledHero => calledHero.Weight, bonus: 0, generator: GetEngine().Random);
            result = heroes[index].Hero;
        }
        else
        {
            result = null;
        }
        return result;
    }

    private static readonly string s_callHeroText = "Call Hero";
    private static readonly string s_noHeroAnsweredYourCallText = "No hero answered your call";
}
