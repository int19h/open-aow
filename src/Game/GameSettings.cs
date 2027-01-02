// Translated from AoWReg.pas.
using System.Globalization;
using Aow.Rtl;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiConversions;
using static Aow.Rtl.DelphiStrings;

namespace Aow.Game;

// { ot=1 }
// inherited TRegistry fields
public sealed partial class GameSettings : DelphiRegistry
{
    private const int DefaultDisplayWidth = 640;
    private const int DefaultDisplayHeight = 480;
    private const int DefaultSoundQuality = UI.Dialogs.SoundDialog.HighSoundQuality;
    private const int DefaultAudioVolume = 50;
    private const int PasswordCharacterOffset = 5;

    // AoWReg.pas:128
    public void AssociateMapFiles(string executable)
        /* TODO: Implement Registry.RootKey in the platform or editor service. */
        => throw new NotImplementedException();

    // AoWReg.pas:141
    public void Int32(string key, string name, ref int value, ReadWriteMode mode)
    {
        if (OpenKey($"\\Software\\Triumph Studios\\Age of Wonders\\{key}", create: true))
        {
            switch (mode)
            {
                case ReadWriteMode.Read:
                    if (ValueExists(name))
                    {
                        value = ReadInteger(name);
                    }

                    break;
                case ReadWriteMode.Write:
                    WriteInteger(name, value);
                    break;
                default:
                    break;
            }

            CloseKey();
        }
    }

    // AoWReg.pas:153
    public void Boolean(string key, string name, ref bool value, ReadWriteMode mode)
    {
        if (OpenKey($"\\Software\\Triumph Studios\\Age of Wonders\\{key}", create: true))
        {
            switch (mode)
            {
                case ReadWriteMode.Read:
                    if (ValueExists(name))
                    {
                        value = ReadBool(name);
                    }

                    break;
                case ReadWriteMode.Write:
                    WriteBool(name, value);
                    break;
                default:
                    break;
            }

            CloseKey();
        }
    }

    // AoWReg.pas:165
    public void String(string key, string name, ref string value, ReadWriteMode mode)
    {
        if (OpenKey($"\\Software\\Triumph Studios\\Age of Wonders\\{key}", create: true))
        {
            switch (mode)
            {
                case ReadWriteMode.Read:
                    if (ValueExists(name))
                    {
                        value = ReadString(name);
                    }

                    break;
                case ReadWriteMode.Write:
                    WriteString(name, value);
                    break;
                default:
                    break;
            }

            CloseKey();
        }
    }

    // AoWReg.pas:177
    public void Bytes(string key, string name, Span<byte> buffer, int byteCount, ReadWriteMode mode)
    {
        if (OpenKey($"\\Software\\Triumph Studios\\Age of Wonders\\{key}", create: true))
        {
            switch (mode)
            {
                case ReadWriteMode.Read:
                    if (ValueExists(name))
                    {
                        _ = ReadBinaryData(name, buffer: buffer, byteCount: byteCount);
                    }

                    break;
                case ReadWriteMode.Write:
                    WriteBinaryData(name, buffer: buffer, byteCount: byteCount);
                    break;
                default:
                    break;
            }

            CloseKey();
        }
    }

    // AoWReg.pas:227
    public void Rectangle(string key, string name, ref Rect rectangle, ReadWriteMode mode)
    {
        if (OpenKey($"\\Software\\Triumph Studios\\Age of Wonders\\{key}", create: true))
        {
            string text;
            switch (mode)
            {
                case ReadWriteMode.Read:
                    if (ValueExists(name))
                    {
                        text = ReadString(name);
                        rectangle = StringToRectangle(text);
                    }

                    break;
                case ReadWriteMode.Write:
                    text = RectangleToString(rectangle);
                    WriteString(name, text);
                    break;
                default:
                    break;
            }

            CloseKey();
        }
    }

    // AoWReg.pas:250
    public Rect ReadRectangle(int index)
    {
        Rect result;
        if (index >= 0)
        {
            result = default;
            Rectangle("General\\rectangles", name: index.ToString(CultureInfo.InvariantCulture), rectangle: ref result, mode: ReadWriteMode.Read);
        }
        else
        {
            result = default;
        }

        return result;
    }

    // AoWReg.pas:260
    public void WriteRectangle(int index, Rect rectangle)
    {
        if (index >= 0)
        {
            Rectangle("General\\rectangles", name: index.ToString(CultureInfo.InvariantCulture), rectangle: ref rectangle, mode: ReadWriteMode.Write);
        }
    }

    // AoWReg.pas:280
    public string ReadString(int index)
    {
        string result = "";
        if (index >= 0)
        {
            String("General\\strings", index.ToString(CultureInfo.InvariantCulture), ref result, mode: ReadWriteMode.Read);
        }
        else
        {
            result = "";
        }

        return result;
    }

    // AoWReg.pas:287
    public void WriteString(int index, string value)
    {
        if (index >= 0)
        {
            String("General\\strings", index.ToString(CultureInfo.InvariantCulture), ref value, mode: ReadWriteMode.Write);
        }
    }

    // AoWReg.pas:307
    public bool Developer => false;

    // AoWReg.pas:329
    public bool ReadSkipIntro()
    {
        bool result = false;
        Boolean("General", name: "Skip Intro", value: ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:335
    public void WriteSkipIntro(bool enabled) => Boolean("General", name: "Skip Intro", value: ref enabled, mode: ReadWriteMode.Write);

    // AoWReg.pas:340
    public int ReadDisplayMode()
    {
        int result = 1;
        Int32("Video", "Display Mode", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:346
    public void WriteDisplayMode(int displayMode) => Int32("Video", "Display Mode", ref displayMode, mode: ReadWriteMode.Write);

    // AoWReg.pas:351
    public int ReadDisplayWidth()
    {
        int result = DefaultDisplayWidth;
        Int32("Video", "Display Width", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:357
    public void WriteDisplayWidth(int width) => Int32("Video", "Display Width", ref width, mode: ReadWriteMode.Write);

    // AoWReg.pas:362
    public int ReadDisplayHeight()
    {
        int result = DefaultDisplayHeight;
        Int32("Video", "Display Height", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:368
    public void WriteDisplayHeight(int height) => Int32("Video", "Display Height", ref height, mode: ReadWriteMode.Write);

    /// <summary>The stored whole scale, or null when an old settings file has only a display size.</summary>
    public int? ReadDisplayScale()
    {
        int? result = null;
        if (OpenKey(@"\Software\Triumph Studios\Age of Wonders\Video", create: true))
        {
            if (ValueExists("Scale"))
            {
                result = ReadInteger("Scale");
            }

            CloseKey();
        }

        return result;
    }

    public void WriteDisplayScale(int scale) => Int32("Video", "Scale", ref scale, mode: ReadWriteMode.Write);

    // AoWReg.pas:384
    public bool ReadAllowResolutionSwitches()
    {
        bool result = true;
        Boolean("Video", name: "Allow Resolution Switches", value: ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:390
    /// <summary>The title sizing choice, falling back to the original switch when the new key is absent.</summary>
    public bool ReadLargeTitleScreen()
    {
        bool result = ReadAllowResolutionSwitches();
        Boolean("Video", name: "Large Title Screen", value: ref result, mode: ReadWriteMode.Read);
        return result;
    }

    public void WriteLargeTitleScreen(bool enabled) => Boolean("Video", name: "Large Title Screen", value: ref enabled, mode: ReadWriteMode.Write);

    // AoWReg.pas:395
    public bool ReadDebugMode()
    {
        bool result = false;
        Boolean("General", name: "Debug Mode", value: ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:401
    public void WriteDebugMode(bool enabled) => Boolean("General", name: "Debug Mode", value: ref enabled, mode: ReadWriteMode.Write);

    // AoWReg.pas:428
    public void WriteLanguage(Language language) => WriteLanguage((int)language, tag: "");

    /// <summary>Saves the language for the next start of the game. The running game keeps its language.</summary>
    /// <param name="tag">The name of the language, such as <c>de</c> or <c>pt-BR</c>.</param>
    public void WriteLanguageTag(string tag)
    {
        LocalizationRuntime.KeepRunningLanguage();
        WriteLanguage(LocalizationLanguage.FromTag(tag), tag);
    }

    private void WriteLanguage(int languageOrdinal, string tag)
    {
        Int32("General", "Language", ref languageOrdinal, mode: ReadWriteMode.Write);
        String("General", name: "Language Tag", value: ref tag, mode: ReadWriteMode.Write);
    }

    /// <summary>The saved language. A settings file of the original has only the number.</summary>
    public string ReadLanguageTag()
    {
        string tag = "";
        String("General", name: "Language Tag", value: ref tag, mode: ReadWriteMode.Read);
        int languageOrdinal = 0;
        Int32("General", "Language", ref languageOrdinal, mode: ReadWriteMode.Read);
        return LocalizationLanguage.IsTag(tag) ? tag : LocalizationLanguage.Tag(languageOrdinal);
    }

    // AoWReg.pas:436
    public int ReadSoundQuality()
    {
        int result = DefaultSoundQuality;
        Int32("Sound", "Sound Quality", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:442
    public void WriteSoundQuality(int quality) => Int32("Sound", "Sound Quality", ref quality, mode: ReadWriteMode.Write);

    // AoWReg.pas:447
    public int ReadMusicVolume()
    {
        int result = DefaultAudioVolume;
        Int32("Sound", "Music Volume", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:453
    public void WriteMusicVolume(int volume) => Int32("Sound", "Music Volume", ref volume, mode: ReadWriteMode.Write);

    // AoWReg.pas:458
    public int ReadSfxVolume()
    {
        int result = DefaultAudioVolume;
        Int32("Sound", "SFX Volume", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:464
    public void WriteSfxVolume(int volume) => Int32("Sound", "SFX Volume", ref volume, mode: ReadWriteMode.Write);

    // AoWReg.pas:469
    public Rect ReadMainWindowPosition()
    {
        Rect result = default;
        Rectangle("Workspace", name: "Main Window Position", rectangle: ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:475
    public void WriteMainWindowPosition(Rect rectangle) => Rectangle("Workspace", name: "Main Window Position", ref rectangle, mode: ReadWriteMode.Write);

    // AoWReg.pas:480
    public WindowState ReadMainWindowState()
    {
        int windowStateOrdinal = 0;
        Int32("Workspace", "Main Window State", ref windowStateOrdinal, mode: ReadWriteMode.Read);
        return (WindowState)windowStateOrdinal;
    }

    // AoWReg.pas:489
    public void WriteMainWindowState(WindowState windowState)
    {
        int windowStateOrdinal = (int)windowState;
        Int32("Workspace", "Main Window State", ref windowStateOrdinal, mode: ReadWriteMode.Write);
    }

    // AoWReg.pas:519
    public bool ReadSfxEnabled()
    {
        bool result = true;
        Boolean("Sound", name: "Sound Effects Enabled", value: ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:525
    public void WriteSfxEnabled(bool enabled) => Boolean("Sound", name: "Sound Effects Enabled", value: ref enabled, mode: ReadWriteMode.Write);

    // AoWReg.pas:530
    public bool ReadMusicEnabled()
    {
        bool result = true;
        Boolean("Sound", name: "Music Enabled", value: ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:536
    public void WriteMusicEnabled(bool enabled) => Boolean("Sound", name: "Music Enabled", value: ref enabled, mode: ReadWriteMode.Write);

    // AoWReg.pas:541
    public bool ReadUseDirectSound()
    {
        bool result = false;
        Boolean("Sound", name: "Use DirectSound", value: ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:547
    public void WriteUseDirectSound(bool enabled) => Boolean("Sound", name: "Use DirectSound", value: ref enabled, mode: ReadWriteMode.Write);

    // AoWReg.pas:552
    public DetailLevel ReadDetailLevel()
    {
        int detailLevelOrdinal = (int)DetailLevel.High;
        Int32("Workspace", "Detail Level", ref detailLevelOrdinal, mode: ReadWriteMode.Read);
        return (DetailLevel)detailLevelOrdinal;
    }

    // AoWReg.pas:561
    public void WriteDetailLevel(DetailLevel detailLevel)
    {
        int detailLevelOrdinal = (int)detailLevel;
        Int32("Workspace", "Detail Level", ref detailLevelOrdinal, mode: ReadWriteMode.Write);
    }

    // AoWReg.pas:569
    public string ReadStartupDirectory()
    {
        string result = "";
        String("General", "Startup Directory", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:575
    public void WriteStartupDirectory(string directory) => String("General", "Startup Directory", ref directory, mode: ReadWriteMode.Write);

    // AoWReg.pas:580
    public bool ReadLogTokenEvents()
    {
        bool result = false;
        Boolean("General", name: "Log Token Events", value: ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:586
    public void WriteLogTokenEvents(bool enabled) => Boolean("General", name: "Log Token Events", value: ref enabled, mode: ReadWriteMode.Write);

    // AoWReg.pas:591
    public bool ReadAutoSave()
    {
        bool result = true;
        Boolean("General", name: "Auto Save", value: ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:597
    public void WriteAutoSave(bool enabled) => Boolean("General", name: "Auto Save", value: ref enabled, mode: ReadWriteMode.Write);

    // AoWReg.pas:602
    public bool ReadAutoDebugSave()
    {
        bool result = false;
        Boolean("General", name: "Auto Debug Save", value: ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:608
    public void WriteAutoDebugSave(bool enabled) => Boolean("General", name: "Auto Debug Save", value: ref enabled, mode: ReadWriteMode.Write);

    // AoWReg.pas:646
    public CombatResolveMode ReadCombatResolveMode()
    {
        CombatResolveMode result = CombatResolveMode.Choose;
        Bytes("General", name: "Combat Resolve Mode", buffer: Rtl.Bytes.Of(ref result), byteCount: 1, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:652
    public void WriteCombatResolveMode(CombatResolveMode combatResolveMode) => Bytes("General", name: "Combat Resolve Mode", buffer: Rtl.Bytes.Of(ref combatResolveMode), byteCount: 1, mode: ReadWriteMode.Write);

    // AoWReg.pas:657
    public MovementSpeed ReadMovementSpeed()
    {
        MovementSpeed result = MovementSpeed.Normal;
        Bytes("General", name: "Movement Speed", buffer: Rtl.Bytes.Of(ref result), byteCount: 1, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:663
    public void WriteMovementSpeed(MovementSpeed movementSpeed) => Bytes("General", name: "Movement Speed", buffer: Rtl.Bytes.Of(ref movementSpeed), byteCount: 1, mode: ReadWriteMode.Write);

    // AoWReg.pas:668
    public string ReadLocalEmailAddress()
    {
        string result = "";
        String("Email", "Local Email Address", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:674
    public void WriteLocalEmailAddress(string address) => String("Email", "Local Email address", ref address, mode: ReadWriteMode.Write);

    // AoWReg.pas:679
    public string ReadSmtpServer()
    {
        string result = "";
        String("Email", "SMTP Server", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:685
    public void WriteSmtpServer(string server) => String("Email", "SMTP Server", ref server, mode: ReadWriteMode.Write);

    // AoWReg.pas:690
    public string ReadPop3Server()
    {
        string result = "";
        String("Email", "POP3 Server", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:696
    public void WritePop3Server(string server) => String("Email", "POP3 Server", ref server, mode: ReadWriteMode.Write);

    // AoWReg.pas:710
    public string ReadPop3UserName()
    {
        string result = "";
        String("Email", "POP3 UserName", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:716
    public void WritePop3UserName(string userName) => String("Email", "POP3 UserName", ref userName, mode: ReadWriteMode.Write);

    // AoWReg.pas:721
    public string ReadPop3Password()
    {
        string result = "";
        String("Email", "POP3 Password", ref result, mode: ReadWriteMode.Read);
        result = TransformPassword(result);
        return result;
    }

    // AoWReg.pas:728
    public void WritePop3Password(string password)
    {
        password = TransformPassword(password);
        String("Email", "POP3 Password", ref password, mode: ReadWriteMode.Write);
    }

    // AoWReg.pas:734
    public string ReadAttachmentDirectory()
    {
        string result = "";
        String("Email", "Attachment Directory", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:740
    public void WriteAttachmentDirectory(string directory)
    {
        if (directory.Length > 0 && directory[^1] != '\\')
        {
            directory += "\\";
        }

        String("Email", "Attachment Directory", ref directory, mode: ReadWriteMode.Write);
    }

    // AoWReg.pas:747
    public int ReadCheckEmailFrequency()
    {
        int result = 1;
        Int32("Email", "Check Email Frequency", ref result, mode: ReadWriteMode.Read);
        return result;
    }

    // AoWReg.pas:753
    public void WriteCheckEmailFrequency(int frequency) => Int32("Email", "Check Email Frequency", ref frequency, mode: ReadWriteMode.Write);

    // AoWReg.pas:758
    public int ReadEmailGamesCrc()
    {
        string serialNumber = "";
        String("General", "Serial number", ref serialNumber, mode: ReadWriteMode.Read);
        try
        {
            int dashPosition = Pos("-", haystack: serialNumber);
            // { Original tests against -1 although Pos returns 0 when absent. }
            if (dashPosition != -1)
            {
                serialNumber = Copy(serialNumber, index: dashPosition + 1, count: serialNumber.Length - dashPosition);
                dashPosition = Pos("-", haystack: serialNumber);
                if (dashPosition != -1)
                {
                    serialNumber = Copy(serialNumber, index: 1, count: dashPosition - 1);
                    if (!IsEmpty(serialNumber))
                    {
                        return HexToInt(serialNumber);
                    }
                }
            }
        }
        catch
        {
            return 0;
        }

        return 0;
    }

    // AoWReg.pas:783
    public void WriteEmailGamesCrc(int checksum)
    {
        string serialNumber = $"4G5F6JHH-{unchecked((uint)checksum).ToString("X8", provider: CultureInfo.InvariantCulture)}-6AG66554-98LK0FG3";
        String("General", "Serial number", ref serialNumber, mode: ReadWriteMode.Write);
    }

    // AoWReg.pas:791
    public void RegisterDPlayLobbyServer()
        /* TODO: Implement Registry.RootKey in the platform or editor service. */
        => throw new NotImplementedException();

    // Automatic and English retain the shipped forcing behavior.
    public Language ReadLanguage() => (Language)LocalizationLanguage.FromTag(ReadLanguageTag());

    private static Rect StringToRectangle(string rectangleText)
    {
        Rect result = default;
        int commaPosition = Pos(",", haystack: rectangleText);
        int partIndex = 0;
        while (!IsEmpty(rectangleText) && partIndex != 4)
        {
            string text;
            if (commaPosition != 0)
            {
                text = Copy(rectangleText, index: 1, count: commaPosition - 1);
                rectangleText = Delete(rectangleText, index: 1, count: commaPosition);
            }
            else
            {
                text = rectangleText;
                rectangleText = "";
            }
            int partValue = (!IsEmpty(text)) ? StrToInt(text) : 0;
            switch (partIndex)
            {
                case 0:
                    result.Left = partValue;
                    break;
                case 1:
                    result.Top = partValue;
                    break;
                case 2:
                    result.Right = partValue;
                    break;
                case 3:
                    result.Bottom = partValue;
                    break;
                default:
                    break;
            }
            commaPosition = Pos(",", haystack: rectangleText);
            partIndex++;
        }
        return result;
    }

    private static string RectangleToString(Rect rectangle)
    {
        return string.Concat(new string[7]
        {
            rectangle.Left.ToString(CultureInfo.InvariantCulture),
            ",",
            rectangle.Top.ToString(CultureInfo.InvariantCulture),
            ",",
            rectangle.Right.ToString(CultureInfo.InvariantCulture),
            ",",
            rectangle.Bottom.ToString(CultureInfo.InvariantCulture)
        });
    }

    private static string TransformPassword(string password)
    {
        string text = "";
        for (int characterNumber = 1; characterNumber <= password.Length; characterNumber++)
        {
            text += Cp1252.Text((byte)((password.Length + characterNumber + PasswordCharacterOffset).TruncateToByte() ^ Cp1252.Byte(password[characterNumber - 1])));
        }
        return text;
    }

    private static int HexToInt(string hexText)
    {
        int result = 0;
        int digitCount = hexText.Length;
        if (digitCount > 8)
        {
            digitCount = 8;
        }
        for (int digitIndex = 0; digitIndex <= digitCount - 1; digitIndex++)
        {
            int character = Cp1252.Byte(hexText[digitCount - digitIndex - 1]);
            int digitValue = (character is not (>= '0' and <= '9')) ? ((character is not (>= 'A' and <= 'F')) ? (character is >= 'a' and <= 'f' ? (character - 'a' + 10) : 0) : (character - 'A' + 10)) : (character - '0');
            result |= digitValue << (digitIndex * 4);
        }
        return result;
    }

    public enum ReadWriteMode : byte
    {
        Read = 0, Write = 1
    }

    public enum CombatResolveMode : byte
    {
        Choose = 0, AlwaysFastBattle = 1, AlwaysTacticalBattle = 2
    }

    public enum MovementSpeed : byte
    {
        Normal = 0, Fast = 1, Turbo = 2
    }

    public enum Language : byte
    {
        Auto = 0, English = 1, German = 2, French = 3, Spanish = 4, Italian = 5
    }
}
