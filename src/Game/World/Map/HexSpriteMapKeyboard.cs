// Translated from AoWE.pas.
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Game.Audio;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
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
    [SuppressMessage("Style", "IDE0010:Populate switch", Justification = "A key this method does not read does nothing.")]
    public void KeyDown(in VirtualKey key, ShiftStates shift)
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
                VirtualKey translatedKey = key;
                switch (Engine.Language)
                {
                    case (byte)GameSettings.Language.French:
                        switch (key)
                        {
                            case VirtualKey.S:
                                translatedKey = VirtualKey.N;
                                break;
                            case VirtualKey.C:
                                translatedKey = VirtualKey.L;
                                break;
                            case VirtualKey.T:
                                translatedKey = VirtualKey.D;
                                break;
                            case VirtualKey.V:
                                translatedKey = VirtualKey.C;
                                break;
                            case VirtualKey.D:
                                translatedKey = VirtualKey.M;
                                break;
                            default:
                                break;
                        }

                        break;
                    case (byte)GameSettings.Language.Italian:
                        switch (key)
                        {
                            case VirtualKey.V:
                                translatedKey = VirtualKey.N;
                                break;
                            case VirtualKey.E:
                                translatedKey = VirtualKey.H;
                                break;
                            case VirtualKey.C:
                                translatedKey = VirtualKey.L;
                                break;
                            case VirtualKey.F:
                                translatedKey = VirtualKey.D;
                                break;
                            case VirtualKey.S:
                                translatedKey = VirtualKey.G;
                                break;
                            case VirtualKey.T:
                                translatedKey = VirtualKey.C;
                                break;
                            default:
                                break;
                        }

                        break;
                    case (byte)GameSettings.Language.Spanish:
                        if (key is VirtualKey.A)
                        {
                            translatedKey = VirtualKey.D;
                        }

                        break;
                    default:
                        break;
                }

                if (!shift.Contains(ShiftStates.Control))
                {
                    switch (translatedKey)
                    {
                        case VirtualKey.O:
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
                        case VirtualKey.N:
                        case VirtualKey.Oemcomma:
                            _ = Engine.StrategicMap.SelectNextArmy();
                            break;
                        case VirtualKey.P:
                        case VirtualKey.OemPeriod:
                            _ = Engine.StrategicMap.SelectPreviousArmy();
                            break;
                        case VirtualKey.H:
                            _ = Engine.StrategicMap.SelectNextHero();
                            break;
                        case VirtualKey.M:
                            Engine.StrategicMap.SelectedArmy.ExecuteMove();
                            break;
                        case VirtualKey.D:
                            Engine.StrategicMap.SelectedArmy.TurnDone();
                            break;
                        case VirtualKey.G:
                            Engine.StrategicMap.SelectedArmy.ToggleGuard();
                            break;
                        case VirtualKey.L:
                            Engine.StrategicMap.CenterOnLeader(Engine.StrategicMap.SeatedPlayer, select: true, animate: false);
                            break;
                        case VirtualKey.C:
                            if (!shift.Contains(ShiftStates.Control))
                            {
                                Engine.StrategicMap.SelectedArmy.Center();
                            }

                            break;
                        case VirtualKey.R:
                            if (Engine.Debug)
                            {
                                Engine.OutputDebugString($"Random Seed: {Engine.StrategicMap.DefendersSeed.ToString(CultureInfo.InvariantCulture)}");
                            }

                            break;
                        case VirtualKey.S:
                            if (!shift.Contains(ShiftStates.Control) && Engine.Registry.ReadDebugMode())
                            {
                                RunDefaultTest();
                            }

                            break;
                        case VirtualKey.A:
                            if (Engine.Registry.Developer && Engine.StrategicMap.Players[Engine.StrategicMap.SeatedPlayer].PlayerType != PlayerType.Human)
                            {
                                StrategicMap strategicMap = Engine.StrategicMap;
                                _ = strategicMap.AIExecutor.ActivatePlayer(strategicMap.SeatedPlayer);
                            }

                            break;
                        case VirtualKey.I:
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
                int cheatIndex = s_cheatNames.Length;
                bool isComplete = false;
                bool isPrefix = false;
                while (cheatIndex != 0 && !isComplete)
                {
                    cheatIndex -= 1;
                    string word = s_cheatNames[cheatIndex].Word;
                    isPrefix = isPrefix || CompareText(_cheatText, DelphiStrings.Copy(word, index: 1, count: _cheatText.Length)) == 0;
                    isComplete = CompareText(_cheatText, word) == 0;
                }

                if (isComplete && Engine.StrategicMap.SeatedPlayer is not null && !Engine.StrategicMap.Players[Engine.StrategicMap.SeatedPlayer].IsBusy)
                {
                    StrategicMap strategicMap = Engine.StrategicMap;
                    CheatTokenEvent cheat = new(null)
                    {
                        Holder = CreationHolder(),
                        Player = strategicMap.SeatedPlayer,
                        CheatId = s_cheatNames[cheatIndex].Code,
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
        if (key == VirtualKey.C && ((ShiftStates.Shift | ShiftStates.Control) & shift) == (ShiftStates.Shift | ShiftStates.Control) && commandLine.Length > 1 && CompareText(commandLine[1], "beatrix") == 0 && Engine.StrategicMap.ConnectionType is not PlayerConnectionType.Network and not PlayerConnectionType.Email && !Engine.Demo)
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

    private readonly record struct CheatWord(string Word, CheatCode Code);

    private static readonly ImmutableArray<CheatWord> s_cheatNames =
    [
        new("gold", Code: CheatCode.AddGems),
        new("mana", Code: CheatCode.AddMana),
        new("explore", Code: CheatCode.ToggleExploration),
        new("fog", Code: CheatCode.ToggleFog),
        new("spells", Code: CheatCode.ToggleSpellCheat),
        new("win", Code: CheatCode.Win),
        new("freemove", Code: CheatCode.ToggleFreeMovement),
        new("towns", Code: CheatCode.CaptureNeutralCities),
        new("lose", Code: CheatCode.Lose),
        new("research", Code: CheatCode.GrantAllSpells),
    ];
}

public enum HexSpriteMapKeyboardMode : byte
{
    Default = 0, Cheat = 1
}
