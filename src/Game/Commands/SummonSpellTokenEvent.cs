// Translated from SummonSpells.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.AI.Groups;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Commands;

// UnitIndices
public class SummonSpellTokenEvent(CustomNode? owner) : SpellTokenEvent(owner)
{

    // SummonSpells.pas:171
    public new const int ClassId = 135_947;

    public UnitReferenceList UnitIndices { get; } = new();

    // SummonSpells.pas:176
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        persister.UnitReferenceList(name: "UnitIndices", list: UnitIndices, engine: Engine);
    }

    // SummonSpells.pas:182
    public override bool Process(Troop source, int executeCount)
    {
        _ = base.Process(source, executeCount);
        bool done = false;
        MapCoordinate location = source.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        foreach (CatalogSlot<UnitReference> unitRow in CatalogSequence.Forward(UnitIndices.Items))
        {
            Unit unit = new(null) { Holder = CreationHolder() };
            unit.SetUnitResource(unitRow.Entry.Resolve(Engine.GamePack.UnitResources).Resource);
            using (unit.PinOperation())
            {
                ArmyHexSprite? armyHexSprite = unit.Place(x, y, mapLevel: mapLevel, source.Player, mode: UnitPlaceModes.ScanArea);
                if (armyHexSprite is not null)
                {
                    int hexY = armyHexSprite.HexY;
                    int hexX = armyHexSprite.HexX;
                    if (HexGeometry.DeltaHexToRadius(x, y, hexX, hexY) <= 2)
                    {
                        if (unit.ExpandAbility(AbilityId.Summoned))
                        {
                            UnitEnchantment? enchantment = unit.GetAbilityData<UnitEnchantmentAbilityData>(AbilityId.Summoned).Enchantment;
                            enchantment.SetUpkeep(Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].ManaUpkeep);
                            enchantment.SetSource(source.Player);
                            enchantment.DispelResistance = Engine.GamePack.SpellControl.GetSpell<SummonSpell>(SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))).GetDispelResistance(unit).TruncateToSByte();
                            AIGroup? group = source.Group;
                            _ = (group?.AddUnit(unit));
                        }

                        done = true;
                    }
                    else
                    {
                        unit.RetireForLeavePlay();
                        unit.SetOwner(null);
                    }
                }
                else
                {
                    unit.RetireForLeavePlay();
                }

                unit.EndCreationHold();
            }
        }

        if (done)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            if (source.Player == strategicMap.SeatedPlayer)
            {
                strategicMap.MakeVisible(x, y, mapLevel, radius: 3);
            }

            _ = Engine.StrategicMap.ValidateObservation(source.Player, x, y, mapLevel, radius: 0);
            StrategicMap engineStrategicMap = Engine.StrategicMap;
            if (engineStrategicMap.Visible(x, y, mapLevel: mapLevel, radius: 0))
            {
                GamePack gamePack = Engine.GamePack;
                if (gamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastImages.ItemOrNull(0) is not null)
                {
                    ImageSequenceAnimation animation = new(null) { Holder = CreationHolder() };
                    animation.SetImageSequence(gamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastImages.ImageSequences[0]);
                    _ = engineStrategicMap.PlaceHex(animation, x, y, mapLevel: mapLevel);
                }

                StrategicMap watchingStrategicMap = Engine.StrategicMap;
                if (source.Player == watchingStrategicMap.SeatedPlayer || watchingStrategicMap.Watching(x, y, mapLevel: mapLevel, radius: 0))
                {
                    _ = Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastSounds.Play(0);
                }
            }

            GamePack engineGamePack = Engine.GamePack;
            engineGamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))].CastingDone(source, mana: EventMana);
        }
        else
        {
            if (source.Player == Engine.StrategicMap.SeatedPlayer)
            {
                string noSummonLocationFound = AbilityRules.TranslateResourceString(Engine, text: GameText.NoSummonLocationFoundText);
                Engine.StrategicMap.ShowMessage(noSummonLocationFound);
            }
        }

        return false;
    }
}
