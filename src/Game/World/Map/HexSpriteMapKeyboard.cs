// Translated from AoWE.pas.
using System.Collections.Immutable;
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Game.Audio;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Rtl;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.World.Map;

// TNotifyEvent target passed directly
// cheat text, mode, lock count
public sealed class HexSpriteMapKeyboard(CustomNode? owner) : EngineObject(owner)
{
    private string _cheatText = "";

    public HexSpriteMapKeyboardMode Mode { get; private set; }
    public int LockCount { get; private set; }

    // AoWHSMap.PAS:946
    public void KeyDown(in int key, ShiftStates shift)
    {
        if (LockCount != 0)
        {
            return;
        }

        // AoWHSMap.PAS tests the key with OR between the digit bounds, which admits every key, so
        // no test remains here.
        switch (Mode)
        {
            case HexSpriteMapKeyboardMode.Default:
                int translatedKey = key;
                switch (Engine.Language)
                {
                    case (byte)GameSettings.Language.French:
                        switch (key)
                        {
                            case 83:
                                translatedKey = 78;
                                break;
                            case 67:
                                translatedKey = 76;
                                break;
                            case 84:
                                translatedKey = 68;
                                break;
                            case 86:
                                translatedKey = 67;
                                break;
                            case 68:
                                translatedKey = 77;
                                break;
                            default:
                                break;
                        }

                        break;
                    case (byte)GameSettings.Language.Italian:
                        switch (key)
                        {
                            case 86:
                                translatedKey = 78;
                                break;
                            case 69:
                                translatedKey = 72;
                                break;
                            case 67:
                                translatedKey = 76;
                                break;
                            case 70:
                                translatedKey = 68;
                                break;
                            case 83:
                                translatedKey = 71;
                                break;
                            case 84:
                                translatedKey = 67;
                                break;
                            default:
                                break;
                        }

                        break;
                    case (byte)GameSettings.Language.Spanish:
                        if (key is 65)
                        {
                            translatedKey = 68;
                        }

                        break;
                    default:
                        break;
                }

                if (!shift.Contains(ShiftStates.Control))
                {
                    switch (translatedKey)
                    {
                        case 79:
                            Engine.StrategicMap.ShowIndependentMoves = !Engine.StrategicMap.ShowIndependentMoves;
                            if (Engine.StrategicMap.ShowIndependentMoves)
                            {
                                string observeEnabled = AbilityRules.TranslateResourceString(Engine, text: s_observeEnabledText);
                                Engine.StrategicMap.ShowMessage(observeEnabled);
                            }
                            else
                            {
                                string observeDisabled = AbilityRules.TranslateResourceString(Engine, text: s_observeDisabledText);
                                Engine.StrategicMap.ShowMessage(observeDisabled);
                            }

                            break;
                        case 78:
                        case 188:
                            _ = Engine.StrategicMap.SelectNextArmy();
                            break;
                        case 80:
                        case 190:
                            _ = Engine.StrategicMap.SelectPreviousArmy();
                            break;
                        case 72:
                            _ = Engine.StrategicMap.SelectNextHero();
                            break;
                        case 77:
                            Engine.StrategicMap.SelectedArmy.ExecuteMove();
                            break;
                        case 68:
                            Engine.StrategicMap.SelectedArmy.TurnDone();
                            break;
                        case 71:
                            Engine.StrategicMap.SelectedArmy.ToggleGuard();
                            break;
                        case 76:
                            Engine.StrategicMap.CenterOnLeader(Engine.StrategicMap.SeatedPlayer, select: true, animate: false);
                            break;
                        case 67:
                            if (!shift.Contains(ShiftStates.Control))
                            {
                                Engine.StrategicMap.SelectedArmy.Center();
                            }

                            break;
                        case 82:
                            if (Engine.Debug)
                            {
                                Engine.OutputDebugString($"Random Seed: {Engine.StrategicMap.DefendersSeed.ToString(CultureInfo.InvariantCulture)}");
                            }

                            break;
                        case 83:
                            if (!shift.Contains(ShiftStates.Control) && Engine.Registry.ReadDebugMode())
                            {
                                RunDefaultTest();
                            }

                            break;
                        case 65:
                            if (Engine.Registry.Developer && Engine.StrategicMap.Players[Engine.StrategicMap.SeatedPlayer].PlayerType != PlayerType.Human)
                            {
                                StrategicMap strategicMap = Engine.StrategicMap;
                                _ = strategicMap.AIExecutor.ActivatePlayer(strategicMap.SeatedPlayer);
                            }

                            break;
                        case 73:
                            if (Engine.Debug)
                            {
                                HeapStatus heapStatus = new(unchecked((int)GC.GetTotalMemory(false)));
                                Engine.StrategicMap.ShowMessage($"Allocated Memory: {heapStatus.TotalAllocated.ToString(CultureInfo.InvariantCulture)}");
                            }

                            break;
                        default:
                            break;
                    }
                }

                // AoWHSMap.PAS:1004 called AoWHSMap.EndTurn for Ctrl+E and Ctrl+Enter.
                // The port presses the end-turn button from the map window instead.
                // A port addition the original does not have.

                break;
            case HexSpriteMapKeyboardMode.Cheat:
                _cheatText += Cp1252.Text((byte)key);
                int cheatIndex = 10;
                bool isComplete = false;
                bool isPrefix = false;
                while (cheatIndex != 0 && !isComplete)
                {
                    cheatIndex -= 1;
                    isPrefix = isPrefix || CompareText(_cheatText, DelphiStrings.Copy(s_cheatNames[cheatIndex], index: 1, count: _cheatText.Length)) == 0;
                    isComplete = CompareText(_cheatText, s_cheatNames[cheatIndex]) == 0;
                }

                if (isComplete && Engine.StrategicMap.SeatedPlayer is not null && !Engine.StrategicMap.Players[Engine.StrategicMap.SeatedPlayer].IsBusy)
                {
                    StrategicMap strategicMap = Engine.StrategicMap;
                    CheatTokenEvent cheat = new(null)
                    {
                        Holder = CreationHolder(),
                        Player = strategicMap.SeatedPlayer,
                        CheatId = cheatIndex switch
                        {
                            0 => CheatCode.AddGems,
                            1 => CheatCode.AddMana,
                            2 => CheatCode.ToggleExploration,
                            3 => CheatCode.ToggleFog,
                            4 => CheatCode.ToggleSpellCheat,
                            5 => CheatCode.Win,
                            6 => CheatCode.ToggleFreeMovement,
                            7 => CheatCode.CaptureNeutralCities,
                            8 => CheatCode.Lose,
                            9 => CheatCode.GrantAllSpells,
                            _ => throw new ArgumentOutOfRangeException(nameof(cheatIndex)),
                        },
                    };
                    TokenControl cheatControl = strategicMap.TokenManager.GetTokenControl(strategicMap.SeatedPlayer);
                    cheatControl.AddEvent(cheat);
                    _cheatText = "";
                    Mode = HexSpriteMapKeyboardMode.Default;
                }
                else
                {
                    if (!isPrefix)
                    {
                        Mode = HexSpriteMapKeyboardMode.Default;
                        _cheatText = "";
                    }
                }

                break;
            default:
                break;
        }

        string[] commandLine = Environment.GetCommandLineArgs();
        if (key == 67 && ((ShiftStates.Shift | ShiftStates.Control) & shift) == (ShiftStates.Shift | ShiftStates.Control) && commandLine.Length > 1 && CompareText(commandLine[1], "beatrix") == 0 && Engine.StrategicMap.ConnectionType is not PlayerConnectionType.Network and not PlayerConnectionType.Email && !Engine.Demo)
        {
            _ = AudioPlayback.PlaySample("SFX\\ATTACK\\MAGICB02.WAV");
            Mode = HexSpriteMapKeyboardMode.Cheat;
            _cheatText = "";
        }
    }

    // AoWHSMap.PAS:928
    public void Lock() => LockCount += 1;

    // AoWHSMap.PAS:933
    public void Unlock() => LockCount -= 1;

    // AoWHSMap.PAS:938
    public void RunDefaultTest()
    {
        string fileName = $"autosave{FileBoundary.WriteExtension(DocumentKind.Save)}";
        // { Original saves the autosave file. }
        Engine.SaveHsm($"{Engine.StartupDirectory}Save\\{fileName}", progress: null, profile: GameProfile.WorldMap);
    }

    private static readonly string s_observeEnabledText = "Observe enabled";
    private static readonly string s_observeDisabledText = "Observe disabled";
    private static readonly ImmutableArray<string> s_cheatNames = ["gold", "mana", "explore", "fog", "spells", "win", "freemove", "towns", "lose", "research"];
}

public enum HexSpriteMapKeyboardMode : byte
{
    Default = 0, Cheat = 1
}
