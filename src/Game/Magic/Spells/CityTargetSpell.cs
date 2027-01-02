// Translated from CitySpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Rtl;
using static Aow.Rtl.DelphiFormat;

namespace Aow.Game.Magic.Spells;

// source unit ID. city target modes
public class CityTargetSpell : Spell
{
    public CityTargetModes CityTargetMode { get; protected init; }

    // CitySpells.pas:209
    public CityTargetSpell(CustomNode? owner, EngineObject holder, SpellId spellId) : base(owner, holder: holder, spellId: spellId) => SpellType = SpellType.Global;

    // CitySpells.pas:377
    public override bool Activate(Troop source)
    {
        if (CanActivate(source).IsAllowed)
        {
            SetupTargetSelection(source, Engine.StrategicMap.TargetSelection);
            Engine.StrategicMap.TargetSelection.Activate();
            return true;
        }
        else
        {
            return false;
        }
    }

    // CitySpells.pas:288
    public virtual void TargetSelection_Changed(object? sender, TargetSelectionChangedEventArgs e)
    {
        TargetSelectionControl targetSelection = (TargetSelectionControl)sender!;
        // The control names the caster until the event that ends the choice is over. The spell outlives the world and
        // keeps no unit of it.
        if (targetSelection.Source is Troop { IsInPlay: true } source)
        {
            switch (e.Change)
            {
                case TargetSelectionChange.Deactivated:
                    targetSelection.Changed -= TargetSelection_Changed;
                    targetSelection.Deactivate();
                    break;
                case TargetSelectionChange.Selected:
                    if (ValidateTarget(targetSelection, checked((sbyte)targetSelection.Target.X), checked((sbyte)targetSelection.Target.Y), mapLevel: checked((sbyte)targetSelection.Target.MapLevel)))
                    {
                        if (TargetSelected(source, checked((sbyte)targetSelection.Target.X), checked((sbyte)targetSelection.Target.Y), mapLevel: checked((sbyte)targetSelection.Target.MapLevel)))
                        {
                            targetSelection.Changed -= TargetSelection_Changed;
                            targetSelection.Deactivate();
                        }
                    }

                    break;
                case TargetSelectionChange.None:
                case TargetSelectionChange.Activated:
                default:
                    break;
            }
        }
        else
        {
            targetSelection.Changed -= TargetSelection_Changed;
            targetSelection.Deactivate();
        }
    }

    // CitySpells.pas:215
    public virtual void PlayDefaultCityEffects(Troop source, City targetCity)
    {
        bool playSound = false;
        int hexLevel = targetCity.HexLevel;
        MapLevel level = Engine.StrategicMap.MapContainer[hexLevel];
        int hexY = targetCity.HexY;
        int hexX = targetCity.HexX;
        HexNumberWalkData walk = new(hexX, hexY, radius: 0);
        while (walk.HexNumber < targetCity.Resource.TerrainList.Count)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height && targetCity.Resource.TerrainList.Used[walk.HexNumber])
            {
                StrategicMap strategicMap = Engine.StrategicMap;
                bool isVisible = source.Player == strategicMap.SeatedPlayer;
                if (!isVisible)
                {
                    int targetCityHexLevel = targetCity.HexLevel;
                    isVisible = strategicMap.TerrainVisible(walk.X.TruncateToSByte(), walk.Y.TruncateToSByte(), mapLevel: targetCityHexLevel, radius: 0);
                }

                if (isVisible)
                {
                    // { Original passes the city layer before the radius. }
                    ImageSequenceAnimation animation = new(null) { Holder = CreationHolder() };
                    animation.SetImageSequence(Engine.GamePack.SpellControl[SpellId].CastImages.ImageSequences[0]);
                    animation.FrameCounter = PresentationRandom.Draw(5);
                    animation.AnimationLevel = 27;
                    int targetCityHexLevel = targetCity.HexLevel;
                    _ = Engine.StrategicMap.PlaceHex(animation, walk.X, walk.Y, mapLevel: targetCityHexLevel);
                    StrategicMap engineStrategicMap = Engine.StrategicMap;
                    bool isWatched = source.Player == engineStrategicMap.SeatedPlayer;
                    if (!isWatched)
                    {
                        isWatched = engineStrategicMap.WatchingTerrain(walk.X.TruncateToSByte(), walk.Y.TruncateToSByte(), mapLevel: targetCityHexLevel, radius: 0);
                    }

                    if (isWatched)
                    {
                        playSound = true;
                    }
                }
            }

            walk.Advance();
        }

        if (playSound)
        {
            _ = Engine.GamePack.SpellControl[SpellId].CastSounds.Play(0);
        }
    }

    // CitySpells.pas:323
    public virtual void SetupTargetSelection(Troop source, TargetSelectionControl targetSelection)
    {
        targetSelection.Initialize(source);
        targetSelection.TargetMode |= TargetSelectionModes.ValidateDistance | TargetSelectionModes.ExternalFloater;
        string message = Format(AbilityRules.TranslateResourceString(Engine, text: s_selectTargetCityForOnMapFormat), args: [SpellName]);
        targetSelection.Text.Text = message;
        targetSelection.Title = SpellName;
        targetSelection.CancelText = AbilityRules.TranslateResourceString(Engine, text: GameText.CancelText);
        GamePack gamePack = Engine.GamePack;
        targetSelection.SourceImage = gamePack.SpellControl[SpellId].CastImages.ImageSequences[20].GetPreviewImage();
        targetSelection.ValidTargetImage = gamePack.SpellControl[SpellId].CastImages.ImageSequences[21].GetPreviewImage();
        targetSelection.InvalidTargetImage = gamePack.SpellControl[SpellId].CastImages.ImageSequences[22].GetPreviewImage();
        MapCoordinate location = source.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        targetSelection.SourceLocation = new MapCoordinate((sbyte)x, (sbyte)y, (sbyte)mapLevel);
        targetSelection.Range = 12;
        if (targetSelection.ChangedHandlerCount > 1)
        {
            // { Original rejects two existing listeners. }
            throw new InvalidOperationException("oohps");
        }

        targetSelection.Changed += TargetSelection_Changed;
        targetSelection.SetValidateTargetHandler(ValidateTarget);
    }

    // CitySpells.pas:359
    public virtual bool TargetSelected(Troop source, int x, int y, int mapLevel)
    {
        if (Engine.StrategicMap.Players[source.Player].IsBusy)
        {
            return false;
        }

        CityTargetSpellTokenEvent tokenEvent = CreateTokenEvent();
        if (!SetupTokenEvent(tokenEvent, source, x, y, mapLevel))
        {
            return false;
        }

        Engine.StrategicMap.TokenManager.GetTokenControl(source.Player).AddEvent(tokenEvent);
        return true;
    }

    // CitySpells.pas:248
    public virtual bool ValidTargetCity(Troop source, City targetCity)
    {
        bool result = (CityTargetMode.Contains(CityTargetModes.Own) && targetCity.Player == source.Player) || (CityTargetMode.Contains(CityTargetModes.Enemy) && targetCity.Player != source.Player);
        result = result && (!targetCity.IsRazed || CityTargetMode.Contains(CityTargetModes.Razed));
        if (result && CityTargetMode.Contains(CityTargetModes.SkipSource))
        {
            MapCoordinate location = source.Location;
            int x = location.X;
            int y = location.Y;
            int mapLevel = location.MapLevel;
            City? found = Engine.StrategicMap.MapContainer.GetField(x, y, mapLevel).FindNoneTransparentHexSprite<City>();
            return targetCity != found;
        }

        return result;
    }

    internal override bool AllowsTarget(Troop source, Troop? target, MapCoordinate place) => IsInReach(source, place: place, range: MapTargetRange) && IsValidTown(source, place: place);

    private protected bool IsValidTown(Troop source, MapCoordinate place)
        => Engine.StrategicMap.MapContainer.GetField(place.X, place.Y, place.MapLevel).FindNoneTransparentHexSprite<City>() is { } city && ValidTargetCity(source, targetCity: city);

    internal override bool CastAt(Troop source, Troop? target, MapCoordinate place) => TargetSelected(source, place.X, place.Y, mapLevel: place.MapLevel);

    // CitySpells.pas:346
    public virtual CityTargetSpellTokenEvent CreateTokenEvent()
        => new(null) { Holder = CreationHolder() };

    // CityTargetSpell.CreateTokenEvent constructs CityTargetSpellTokenEvent.
    public sealed override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
        => ExecuteTokenEvent((CityTargetSpellTokenEvent)tokenEvent, source: source, executeCount: executeCount);

    protected virtual bool ExecuteTokenEvent(CityTargetSpellTokenEvent tokenEvent, Troop source, int executeCount) => false;

    // CitySpells.pas:351
    public virtual bool SetupTokenEvent(CityTargetSpellTokenEvent tokenEvent, Troop source, int x, int y, int mapLevel)
    {
        tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
        tokenEvent.SetLocation(x.TruncateToSByte(), y.TruncateToSByte(), mapLevel.TruncateToSByte());
        tokenEvent.TargetPlayer = tokenEvent.GetSelectedCity().Player;
        return true;
    }

    // CitySpells.pas:262
    public bool ValidateTarget(TargetSelectionControl targetSelection, sbyte x, sbyte y, sbyte mapLevel)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        MapLevel level = strategicMap.MapContainer[mapLevel];
        if (targetSelection.Source is Troop { IsInPlay: true } source && x >= 0 && y >= 0 && x < level.Width && y < level.Height)
        {
            MapField field = level.GetField(x, y);
            if (!strategicMap.ExplorationEnabled || field.GetExplored(source.Player))
            {
                City? targetCity = field.FindNoneTransparentHexSprite<City>();
                return targetCity is not null && ValidTargetCity(source, targetCity);
            }
        }

        return false;
    }

    private static readonly string s_selectTargetCityForOnMapFormat = "Select target city for %s on map.";
}
