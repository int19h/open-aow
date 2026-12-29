// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Commands;

public class CheatTokenEvent(CustomNode? owner) : TokenEvent(owner)
{
    public new const int ClassId = 131_829;

    public PlayerId? Player { get; set; } = PlayerId.Independent;
    public int CheatId { get; set; }

    // MoveT.PAS:3460
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Player = persister.OptionalPlayer(name: "Player", value: Player, width: IdWidth.UnsignedByte, fallback: 0);
        CheatId = persister.Int32("CheatId", value: CheatId);
    }

    // MoveT.PAS:3467
    public override ExecuteResult Execute(TokenExecutor executor)
    {
        _ = base.Execute(executor);
        switch (CheatId)
        {
            case 0:
                {
                    for (int playerNumber = 1, last = Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
                    {
                        StrategicMap strategicMap = Engine.StrategicMap;
                        Player player = strategicMap.Players.GetPlayers(playerNumber);
                        strategicMap.Players.GetPlayers(playerNumber).SetGems(player.Gems + 1_000);
                    }
                }

                break;
            case 1:
                {
                    for (int playerNumber = 1, last = Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
                    {
                        StrategicMap engineStrategicMap = Engine.StrategicMap;
                        Player player = engineStrategicMap.Players.GetPlayers(playerNumber);
                        engineStrategicMap.Players.GetPlayers(playerNumber).MagicControl.SetMana(player.MagicControl.Mana + 1_000);
                    }
                }

                break;
            case 2:
                Engine.StrategicMap.SetExplorationEnabled(!Engine.StrategicMap.ExplorationEnabled);
                if (Engine.StrategicMap.ExplorationEnabled)
                {
                    string explorationEnabled = AbilityRules.TranslateResourceString(Engine, text: s_explorationEnabledText);
                    Engine.StrategicMap.ShowMessage(explorationEnabled);
                }
                else
                {
                    string explorationDisabled = AbilityRules.TranslateResourceString(Engine, text: s_explorationDisabledText);
                    Engine.StrategicMap.ShowMessage(explorationDisabled);
                }

                break;
            case 3:
                Engine.StrategicMap.SetFogEnabled(!Engine.StrategicMap.FogEnabled);
                if (Engine.StrategicMap.FogEnabled)
                {
                    string fogEnabled = AbilityRules.TranslateResourceString(Engine, text: s_fogEnabledText);
                    Engine.StrategicMap.ShowMessage(fogEnabled);
                }
                else
                {
                    string fogDisabled = AbilityRules.TranslateResourceString(Engine, text: s_fogDisabledText);
                    Engine.StrategicMap.ShowMessage(fogDisabled);
                }

                break;
            case 4:
                bool wasCheatEnabled = Engine.StrategicMap.Players.GetPlayers(Player).MagicControl.CanCheat;
                Engine.StrategicMap.Players.GetPlayers(Player).MagicControl.CheatEnabled = !wasCheatEnabled;
                if (Engine.StrategicMap.Players.GetPlayers(Player).MagicControl.CanCheat)
                {
                    string spellCheatEnabled = AbilityRules.TranslateResourceString(Engine, text: s_spellCheatEnabledText);
                    Engine.StrategicMap.ShowMessage(spellCheatEnabled);
                }
                else
                {
                    string spellCheatDisabled = AbilityRules.TranslateResourceString(Engine, text: s_spellCheatDisabledText);
                    Engine.StrategicMap.ShowMessage(spellCheatDisabled);
                }

                {
                    StrategicMap skipStrategicMap = Engine.StrategicMap;
                    foreach (Player? player in skipStrategicMap.Players.Skip(1))
                    {
                        bool isCheatEnabled = skipStrategicMap.Players.GetPlayers(Player).MagicControl.CanCheat;
                        player.MagicControl.CheatEnabled = isCheatEnabled;
                    }
                }

                break;
            case 5:
                Engine.StrategicMap.PlayerControl.GameOver(Player, status: GameOverStatus.Won);
                break;
            case 6:
                Engine.StrategicMap.UnlimitedMoves = !Engine.StrategicMap.UnlimitedMoves;
                if (Engine.StrategicMap.UnlimitedMoves)
                {
                    string freeMovementEnabled = AbilityRules.TranslateResourceString(Engine, text: s_freeMovementEnabledText);
                    Engine.StrategicMap.ShowMessage(freeMovementEnabled);
                }
                else
                {
                    string freeMovementDisabled = AbilityRules.TranslateResourceString(Engine, text: s_freeMovementDisabledText);
                    Engine.StrategicMap.ShowMessage(freeMovementDisabled);
                }

                break;
            case 7:
                {
                    for (int i = Engine.StrategicMap.Players.GetPlayers(0).Structures.Count - 1; i >= 0; i--)
                    {
                        StrategicMap getStructureStrategicMap = Engine.StrategicMap;
                        if (getStructureStrategicMap.Players.GetPlayers(0).Structures.GetStructure(i).EngineClass.ClassId == World.Structures.City.ClassId)
                        {
                            getStructureStrategicMap.Players.GetPlayers(0).Structures.GetStructure(i).SetPlayer(Player);
                        }
                    }
                }

                break;
            case 8:
                Engine.StrategicMap.PlayerControl.GameOver(Player, status: GameOverStatus.Lost);
                break;
            case 9:
                {
                    foreach (Player? player in Engine.StrategicMap.Players.Skip(1))
                    {
                        player.MagicControl.Spells.Clear();
                        GamePack gamePack = Engine.GamePack;
                        foreach (CatalogSlot<Spell?> spellRow in CatalogSequence.Forward(gamePack.SpellControl.RegisteredSpells))
                        {
                            SpellId spellId = SpellId.FromInt32(spellRow.Slot);
                            if (gamePack.SpellControl.FindSpell(spellId) is not null)
                            {
                                player.MagicControl.Spells.Add(spellId);
                            }
                        }
                    }
                }

                break;
            default:
                break;
        }

        _ = AudioPlayback.PlaySample("SFX\\ATTACK\\MAGICB01.WAV");
        return ExecuteResult.Done;
    }

    private static readonly string s_explorationEnabledText = "Exploration Enabled";
    private static readonly string s_explorationDisabledText = "Exploration Disabled";
    private static readonly string s_fogEnabledText = "Fog Enabled";
    private static readonly string s_fogDisabledText = "Fog Disabled";
    private static readonly string s_spellCheatEnabledText = "All spells enabled";
    private static readonly string s_spellCheatDisabledText = "All spells disabled";
    private static readonly string s_freeMovementEnabledText = "Free movement enabled";
    private static readonly string s_freeMovementDisabledText = "Free movement disabled";
}
