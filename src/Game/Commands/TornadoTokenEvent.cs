// Translated from GlobalTargetSpells.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.AI.Groups;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Rtl;
using static Aow.Rtl.DelphiFormat;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Commands;

// angle, animation, selected army identity
public class TornadoTokenEvent(CustomNode? owner) : GlobalTargetSpellTokenEvent(owner)
{

    // GlobalTargetSpells.pas:1559
    public new const int ClassId = 135_972;

    private int _angle;
    // The first run of Process creates it. The end step tests it. ShowAnimation uses ! because that
    // run stored the animation.
    private Animation? _animation = null;

    public ArmyId? ArmyId { get; set; }

    // GlobalTargetSpells.pas:1553
    public override void Dispose()
    {
        EndPicture(ref _animation);
        base.Dispose();
    }

    // GlobalTargetSpells.pas:1593
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        ArmyId = persister.Created("ArmyId", persistable: ArmyId);
    }

    // GlobalTargetSpells.pas:1660
    public override bool Process(Troop source, int executeCount)
    {
        if (executeCount == 0)
        {
            _angle = 0;
            GamePack gamePack = Engine.GamePack;
            gamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastingDone(source, mana: EventMana);
            _ = Engine.StrategicMap.ValidateObservation(source.Player, Location.X, Location.Y, Location.MapLevel, radius: 2);
            StrategicMap strategicMap = Engine.StrategicMap;
            if (source.Player == strategicMap.SeatedPlayer || strategicMap.Watching(Location.X, Location.Y, mapLevel: Location.MapLevel, radius: 2))
            {
                _ = Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastSounds.Play(0);
            }

            // The original constructs a plain animation and stores it on the event. The later warp uses an image sequence.
            StrategicMap engineStrategicMap = Engine.StrategicMap;
            _animation = new Animation(null, show: ShowAnimation)
            {
                Holder = CreationHolder(),
                AnimationLevel = MapObject.ForegroundSpriteLevel
,
                AnimationMap = engineStrategicMap,
                Tag = engineStrategicMap.ViewWidth.TruncateToUInt16() | (engineStrategicMap.ViewHeight << 16)
            };
            _animation!.Activate();
        }
        if (executeCount == 80)
        {
            MapField mapField = Engine.StrategicMap.MapContainer.GetField(Location.X, Location.Y, Location.MapLevel);
            if (ArmyId is not null && !mapField.IsMagicShieldActive())
            {
                // Validate found the army by this id, and no other event runs until this one ends.
                (ArmyHexSprite armyHexSprite, TroopSelection selection) = ArmyId.RetrieveArmyUnits()!.Value;
                bool isExposed = !(mapField.OverlayType == OverlayType.DenseVegetation || mapField.FindNoneTransparentHexSprite(typeof(Structure)) is not null);
                Troop? troopObject;
                Troop[] offered = [.. selection];
                List<Troop> survivors = [.. selection];
                for (int unitIndex = 0; unitIndex < offered.Length; unitIndex++)
                {
                    troopObject = offered[unitIndex];
                    int chance = troopObject.UnitLevel switch
                    {
                        1 => 90,
                        2 => 70,
                        3 => 50,
                        4 => 30,
                        _ => 30,
                    };
                    if (!isExposed)
                    {
                        chance /= 2;
                    }

                    if (chance < Engine.StrategicMap.Random(100))
                    {
                        _ = survivors.Remove(troopObject);
                    }
                }

                TroopSelection affected = TroopSelection.Of(selection, selected: survivors);
                Troop? transporter = armyHexSprite.Army.Transporter(TroopSelection.All(armyHexSprite.Army));
                TroopSelection selected = transporter is null ? affected : affected.Contains(transporter) ? TroopSelection.All(armyHexSprite.Army) : default;
                if (!selected.IsEmpty)
                {
                    ArmyEventLog log = new(null, holder: CreationHolder()) { Player = source.Player };
                    string tornado = AbilityRules.TranslateResourceString(Engine, text: GameText.TornadoText);
                    log.ArmyText = Format(AbilityRules.TranslateResourceString(Engine, text: GameText.CastFormat), args: [tornado]);
                    string tornadoText = AbilityRules.TranslateResourceString(Engine, text: GameText.TornadoText);
                    _ = log.ArmyMessages.Add(tornadoText);
                    log.ArmyIcon = 2;
                    log.ArmyView.Setup(armyHexSprite.Army, units: selected);
                    EventLog.DistributeLocationEventLog(y: armyHexSprite.HexY, x: armyHexSprite.HexX, log: log, player: PlayerId.FromOriginal((sbyte)PlayerIdExtensions.ToOriginal(EventPlayerIndex)), mapLevel: armyHexSprite.HexLevel, execute: true);
                    MapCoordinate location = Engine.GamePack.SpellControl.GetSpell<Tornado>(SpellId.Tornado).CalculateWarpLocation(armyHexSprite, units: selected);
                    if (location != MapCoordinate.None)
                    {
                        StrategicMap watchingStrategicMap = Engine.StrategicMap;
                        if (source.Player == watchingStrategicMap.SeatedPlayer || watchingStrategicMap.Watching(Location.X, Location.Y, mapLevel: Location.MapLevel, radius: 2))
                        {
                            _ = Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastSounds.Play(1);
                        }

                        ImageSequenceAnimation animation;
                        StrategicMap visibleForPlayerStrategicMap = Engine.StrategicMap;
                        if (visibleForPlayerStrategicMap.SeatedPlayer == source.Player || visibleForPlayerStrategicMap.VisibleForPlayer(Location.X, Location.Y, Location.MapLevel, player: visibleForPlayerStrategicMap.SeatedPlayer))
                        {
                            GamePack engineGamePack = Engine.GamePack;
                            if (engineGamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastImages.ItemOrNull(1) is not null)
                            {
                                animation = new ImageSequenceAnimation(null) { Holder = CreationHolder() };
                                animation.SetImageSequence(engineGamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastImages.ImageSequences[1]);
                                _ = Engine.StrategicMap.PlaceHex(animation, Location.X, Location.Y, mapLevel: Location.MapLevel);
                            }
                        }

                        StrategicMap seatedPlayerStrategicMap = Engine.StrategicMap;
                        if (seatedPlayerStrategicMap.SeatedPlayer == source.Player || seatedPlayerStrategicMap.VisibleForPlayer(location.X, location.Y, location.MapLevel, player: seatedPlayerStrategicMap.SeatedPlayer))
                        {
                            GamePack setImageSequenceGamePack = Engine.GamePack;
                            if (setImageSequenceGamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastImages.ItemOrNull(1) is not null)
                            {
                                animation = new ImageSequenceAnimation(null) { Holder = CreationHolder() };
                                animation.SetImageSequence(setImageSequenceGamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastImages.ImageSequences[1]);
                                _ = Engine.StrategicMap.PlaceHex(animation, location.X, location.Y, mapLevel: location.MapLevel);
                            }
                        }

                        UnitUserList movedUnits = new(null)
                        {
                            Holder = CreationHolder()
                        };
                        byte ownerPlayerNumber = (byte)PlayerIdExtensions.ToOriginal(armyHexSprite.Army.Player);
                        mapField = Engine.StrategicMap.MapContainer.GetFieldMapCoordinate(location);
                        if (!selected.IsAllOf(armyHexSprite.Army))
                        {
                            for (int unitIndex = selected.Count - 1; unitIndex >= 0; unitIndex--)
                            {
                                troopObject = selected[unitIndex];
                                _ = movedUnits.AddUnit(troopObject);
                                ArmyHexSprite? placed = troopObject.Place(location.X, location.Y, mapLevel: location.MapLevel, player: PlayerId.FromOriginal((sbyte)(byte)PlayerIdExtensions.ToOriginal(armyHexSprite.Army.Player)), mode: UnitPlaceModes.None);
                                placed?.Army.UpdateExploration();
                            }
                        }
                        else
                        {
                            _ = movedUnits.AddUnits(armyHexSprite.Army.Units);
                            _ = armyHexSprite.MoveTo(mapField, moveCost: 0);
                        }

                        if (ownerPlayerNumber == 0)
                        {
                            int unitsToIndependentRelation = UnitList.UnitsToIndependentRelation(movedUnits, defaultRelation: 5);
                            HuntAIGroup group = Engine.StrategicMap.AIGroupManager.CreateGroup<HuntAIGroup>(PlayerId.Independent, relation: unitsToIndependentRelation);
                            _ = group.AddUnits(movedUnits.Units);
                            group.Targets.Add(new HuntTarget(source));
                        }

                        movedUnits.Dispose();
                    }
                }
            }

            EndPicture(ref _animation);
            return false;
        }
        else
        {
            return true;
        }
    }

    // GlobalTargetSpells.pas:1599
    public void ShowAnimation(Animation animation, int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (strategicMap.ViewMapLevel == Location.MapLevel)
        {
            (int pixelX, int pixelY) = HexGeometry.HexToPixel(Location.X, Location.Y);
            pixelX -= pixelXSurface;
            pixelY -= pixelYSurface;
            _angle = _angle + 20 + (_animation!.FrameCounter / 5);
            PresentationRandom.Seed = strategicMap.InitialRandomSeed;
            for (int particleIndex = 0; particleIndex <= 200; particleIndex++)
            {
                int direction = PresentationRandom.Draw(EffectPaths.FullCircleDegrees);
                if (animation.FrameCounter >= particleIndex >>> 2 && animation.FrameCounter <= (particleIndex >>> 4) + 68)
                {
                    int radius = Round((double)((double)2.997 - Math.Log((double)(particleIndex * 19 * 0.005) + 1)) * 35) + 7;
                    int height = 200 - particleIndex - 16;
                    int xShift = Round((double)((double)Math.Sin((double)(_animation!.FrameCounter * 0.1) + (particleIndex * 0.02)) * (200 - particleIndex)) * 0.25) + 16;
                    double pi = Math.PI;
                    float angle = (float)((double)((direction + _angle) * pi) / 180);
                    int last = Engine.AnimationDetail == 0
                        ? 1
                        : Engine.AnimationDetail == 1 ? (200 - particleIndex) >>> 5 : (200 - particleIndex) >>> 4;

                    for (int count = last; count >= 0; count--)
                    {
                        int x = Round((double)Math.Cos(angle) * radius) + xShift;
                        int y = Round((double)((double)Math.Sin(angle) * radius) * 0.5) + height;
                        _ = Engine.GamePack.SpellControl[SpellId.Tornado].CastImages.Show(0, pixelX + x, pixelY - y, frame: 0, lockedSurface);
                        angle = (float)((double)0.035 + angle);
                    }
                }
            }
        }
    }

    // GlobalTargetSpells.pas:1562
    public override bool Validate(Hero source) => base.Validate(source) && (ArmyId is null || ArmyId.Valid());
}
