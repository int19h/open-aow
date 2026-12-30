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

public enum CheatCode
{
    AddGems = 0,
    AddMana = 1,
    ToggleExploration = 2,
    ToggleFog = 3,
    ToggleSpellCheat = 4,
    Win = 5,
    ToggleFreeMovement = 6,
    CaptureNeutralCities = 7,
    Lose = 8,
    GrantAllSpells = 9,
}

public class CheatTokenEvent(CustomNode? owner) : TokenEvent(owner)
{
    public new const int ClassId = 131_829;

    public PlayerId? Player { get; set; } = PlayerId.Independent;
    public CheatCode CheatId { get; set; }

    // MoveT.PAS:3460
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Player = persister.OptionalPlayer(name: "Player", value: Player, width: IdWidth.UnsignedByte, fallback: 0);
        CheatId = (CheatCode)persister.Int32("CheatId", value: (int)CheatId);
    }

    // MoveT.PAS:3467
    public override ExecuteResult Execute(TokenExecutor executor)
    {
        _ = base.Execute(executor);
        switch (CheatId)
        {
            case CheatCode.AddGems:
                {
                    for (int playerNumber = 1, last = Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
                    {
                        StrategicMap strategicMap = Engine.StrategicMap;
                        Player player = strategicMap.Players[playerNumber];
                        strategicMap.Players[playerNumber].SetGems(player.Gems + 1_000);
                    }
                }

                break;
            case CheatCode.AddMana:
                {
                    for (int playerNumber = 1, last = Engine.StrategicMap.Players.Count - 1; playerNumber <= last; playerNumber++)
                    {
                        StrategicMap engineStrategicMap = Engine.StrategicMap;
                        Player player = engineStrategicMap.Players[playerNumber];
                        engineStrategicMap.Players[playerNumber].MagicControl.SetMana(player.MagicControl.Mana + 1_000);
                    }
                }

                break;
            case CheatCode.ToggleExploration:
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
            case CheatCode.ToggleFog:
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
            case CheatCode.ToggleSpellCheat:
                bool wasCheatEnabled = Engine.StrategicMap.Players[Player].MagicControl.CanCheat;
                Engine.StrategicMap.Players[Player].MagicControl.CheatEnabled = !wasCheatEnabled;
                if (Engine.StrategicMap.Players[Player].MagicControl.CanCheat)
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
                        bool isCheatEnabled = skipStrategicMap.Players[Player].MagicControl.CanCheat;
                        player.MagicControl.CheatEnabled = isCheatEnabled;
                    }
                }

                break;
            case CheatCode.Win:
                Engine.StrategicMap.PlayerControl.GameOver(Player, status: GameOverStatus.Won);
                break;
            case CheatCode.ToggleFreeMovement:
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
            case CheatCode.CaptureNeutralCities:
                {
                    for (int i = Engine.StrategicMap.Players[0].Structures.Count - 1; i >= 0; i--)
                    {
                        StrategicMap getStructureStrategicMap = Engine.StrategicMap;
                        if (getStructureStrategicMap.Players[0].Structures[i].EngineClass.ClassId == World.Structures.City.ClassId)
                        {
                            getStructureStrategicMap.Players[0].Structures[i].SetPlayer(Player);
                        }
                    }
                }

                break;
            case CheatCode.Lose:
                Engine.StrategicMap.PlayerControl.GameOver(Player, status: GameOverStatus.Lost);
                break;
            case CheatCode.GrantAllSpells:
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
