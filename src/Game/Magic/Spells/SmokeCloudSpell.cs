// Translated from GlobalTargetSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class SmokeCloudSpell : GlobalTargetSpell
{
    // GlobalTargetSpells.pas:2325
    public SmokeCloudSpell(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.SmokeCloud)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.SmokeCloudText);
        BaseManaCost = 5;
        SpellLevel = 3;
        MagicSphere = MagicSphere.Fire;
    }

    // GlobalTargetSpells.pas:2373
    public override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        // SmokeCloudSpell.TargetSelected constructs the GlobalTargetSpellTokenEvent this spell executes.
        GlobalTargetSpellTokenEvent targetEvent = (GlobalTargetSpellTokenEvent)tokenEvent;
        Troop sourceLocal = targetEvent.Source;
        _ = Engine.StrategicMap.ValidateObservation(sourceLocal.Player, targetEvent.Location.X, targetEvent.Location.Y, targetEvent.Location.MapLevel, radius: 2);
        StrategicMap strategicMap = Engine.StrategicMap;
        if (targetEvent.Source.Player == strategicMap.SeatedPlayer || strategicMap.Watching(targetEvent.Location.X, targetEvent.Location.Y, mapLevel: targetEvent.Location.MapLevel, radius: 2))
        {
            _ = Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(targetEvent.EventSpellId))].CastSounds.Play(0);
        }

        EngineResource? resource = ((CustomNode)(object)Engine.GamePack.MapObjectResourceList).FindChild<EngineResource>(SmokeCloud.Resource.ClassId);
        if (resource is not null)
        {
            SmokeCloud cloud = resource.CreateResourceUser<SmokeCloud>();
            cloud.Player = source.Player;
            cloud.TurnsRemaining = SmokeCloud.SpellTurnsRemaining;
            cloud.Enchantment.PlayerIndex = source.Player;
            cloud.Enchantment.EnchantmentManaUpkeep = ManaUpkeep;
            cloud.Drifting = false;
            if (!Engine.StrategicMap.PlaceHex(cloud, targetEvent.Location.X, targetEvent.Location.Y, mapLevel: targetEvent.Location.MapLevel))
            {
                cloud.Dispose();
            }

            Engine.GamePack.SpellControl[SpellId].CastingDone(source, mana: targetEvent.EventMana);
        }

        return false;
    }

    // GlobalTargetSpells.pas:2343
    public override void SetupTargetSelection(Troop source, TargetSelectionControl targetSelection)
    {
        TargetSelectionControl target = targetSelection;
        base.SetupTargetSelection(source, targetSelection: target);
        target.HexNumbers.Clear();
        for (int i = 0, last = HexGeometry.RadiusToHexNumber(4) - 1; i <= last; i++)
        {
            target.HexNumbers.Add(0);
        }
    }

    // GlobalTargetSpells.pas:2356
    public override bool TargetSelected(Troop source, int x, int y, int mapLevel)
    {
        GlobalTargetSpellTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
        tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
        tokenEvent.SetLocation(x.TruncateToSByte(), y.TruncateToSByte(), layer: mapLevel.TruncateToSByte());
        TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(source.Player);
        tokenControl.AddEvent(tokenEvent);
        return true;
    }
}
