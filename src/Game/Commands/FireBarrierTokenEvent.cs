// Translated from GlobalTargetSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;

using Aow.Game.World.Map;
using Aow.Game.World.Movement;

using Aow.Game.World.Terrain;

namespace Aow.Game.Commands;

public class FireBarrierTokenEvent(CustomNode? owner) : GlobalTargetSpellTokenEvent(owner)
{
    public new const int ClassId = 135_940;

    // GlobalTargetSpells.pas:873
    public override bool Process(Troop source, int executeCount)
    {
        _ = base.Process(source, executeCount);
        CreateFireBarrier();
        GamePack gamePack = Engine.GamePack;
        gamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastingDone(source, mana: EventMana);
        return false;
    }

    // GlobalTargetSpells.pas:842
    public void CreateFireBarrier()
    {
        Engine.Random.Seed = Engine.StrategicMap.Random(16777215);
        MapLevel level = Engine.StrategicMap.MapContainer.MapLevels[Location.MapLevel];
        HexNumberWalkData walk = new(Location.X, Location.Y, radius: 0);
        while (walk.Radius <= 1)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                MapField mapField = level.Field[walk.X, walk.Y];
                GamePack gamePack = Engine.GamePack;
                if (((GlobalTargetSpell)(object)gamePack.SpellControl[SpellId.FireBarrier]).ValidTargetMapField(mapField) && mapField.FindArmyHexSprite() is null)
                {
                    Fire? fire = gamePack.FireControl.PlaceFire(walk.X, walk.Y, mapLevel: Location.MapLevel, fireType: FireType.Large);
                    if (fire is not null)
                    {
                        fire.SetupExplosion(PresentationRandom.Draw(35));
                        fire.TurnsLeft = 3;
                        fire.Player = Source.Player;
                    }
                }
            }

            walk.Advance();
        }
    }
}
