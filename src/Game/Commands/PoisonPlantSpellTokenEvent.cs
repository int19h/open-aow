// Translated from PoisonP.pas.
using Aow.Engine.Nodes;

using Aow.Game.Draw.Animations;

using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;

using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

using Aow.Game.World.Terrain;

namespace Aow.Game.Commands;

public class PoisonPlantSpellTokenEvent(CustomNode? owner) : GlobalTargetSpellTokenEvent(owner)
{

    // PoisonP.pas:303
    public new const int ClassId = 135_941;

    // PoisonP.pas:361
    public override bool Process(Troop source, int executeCount)
    {
        _ = base.Process(source, executeCount);
        CreatePoisonPlant(source);
        _ = Engine.StrategicMap.ValidateTerrainObservation(source.Player, Location.X, Location.Y, mapLevel: Location.MapLevel, radius: 1);
        Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastingDone(source, mana: EventMana);
        return false;
    }

    // PoisonP.pas:308
    public void CreatePoisonPlant(Troop source)
    {
        MapLevel level = Engine.StrategicMap.MapContainer.MapLevels[Location.MapLevel];
        HexNumberWalkData walk = new(Location.X, Location.Y, radius: 0);
        // The pack of the game holds this resource.
        PoisonPlant.Resource resource = Engine.GamePack.MapObjectResourceList.FindChild<PoisonPlant.Resource>(PoisonPlant.Resource.ClassId)!;
        while (walk.Radius <= 1)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                MapField mapField = level.GetField(walk.X, walk.Y);
                if (Engine.GamePack.SpellControl.GetSpell<GlobalTargetSpell>(SpellId.PoisonPlants).ValidTargetMapField(mapField) && mapField.FindArmyHexSprite() is null)
                {
                    mapField.RestoreTerrain();
                    PoisonPlant plant = resource.CreateResourceUser<PoisonPlant>();
                    plant.DaysRemaining = CountDomain.FitSignedDuration(3 + ((Engine.StrategicMap.Random(11) - 5) / 5));
                    plant.CasterPlayer = source.Player;
                    plant.OriginalOverlay = mapField.OverlayType;
                    Engine.StrategicMap.ClearTerrain(walk.X, walk.Y, mapLevel: Location.MapLevel, radius: 0, terrainType: null);
                    if (Engine.StrategicMap.PlaceHex(plant, walk.X, walk.Y, mapLevel: Location.MapLevel))
                    {
                        plant.PlantStatus = PoisonPlantStatuses.Summoning;
                        ImageSequenceAnimation animation = new(null, show: plant.ShowSummonAnimation, newFrame: plant.NewFrameSummonAnimation) { Holder = CreationHolder() };
                        animation.SetImageSequence(Engine.GamePack.SpellControl[SpellId.PoisonPlants].CastImages.ImageSequences[0]);
                        animation.FrameCounter = -Engine.StrategicMap.Random(15);
                        animation.AnimationLevel = MapObject.ForegroundSpriteLevel;
                        _ = Engine.StrategicMap.PlaceHex(animation, walk.X, walk.Y, mapLevel: Location.MapLevel);
                        TwinkleAnimation twinkle = new(null) { Holder = CreationHolder() };
                        twinkle.Setup(Engine.GamePack.SpellControl[SpellId.BirdsView].CastImages.ImageSequences[0], mode: TwinkleModes.None, count: 2, radius: 6, duration: Math.Abs(animation.FrameCounter + 5), startDelay: Math.Abs(animation.FrameCounter + 5) / 2);
                        _ = Engine.StrategicMap.PlaceHex(twinkle, walk.X, walk.Y, mapLevel: Location.MapLevel);
                    }
                    else
                    {
                        plant.Dispose();
                    }
                }
            }

            walk.Advance();
        }
    }
}
