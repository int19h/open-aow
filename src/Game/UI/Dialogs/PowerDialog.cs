// Translated from AoWPowerDlg.pas.
using System.Globalization;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl;
using static Aow.Rtl.DelphiRounding;
namespace Aow.Game.UI.Dialogs;

// all fields are form components, power allocation slider
public sealed partial class PowerDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Label NetManaLabel { get; private set; } = null!;
    public Label ResearchLeftLabel { get; private set; } = null!;
    public Label SpellNameLabel { get; private set; } = null!;
    public Label PowerLabel { get; private set; } = null!;
    public Label ManaLabel { get; private set; } = null!;
    public Label ResearchLabel { get; private set; } = null!;
    public HorizontalScrollBar PowerSlider { get; private set; } = null!;

    // AoWPowerDlg.pas:70
    public void Execute()
    {
        Window.Visible = true;
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        PlayerMagicControl control = strategicMap.Players[strategicMap.SeatedPlayer].MagicControl;
        PowerSlider.Position = control.ResearchPercentage;
        int netPower = control.GetNetPower();
        PowerLabel.Text = netPower.ToString(CultureInfo.InvariantCulture);
        UpdatePower();
    }

    // AoWPowerDlg.pas:80
    public void UpdatePower()
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        int manaPower = strategicMap.Players[strategicMap.SeatedPlayer].MagicControl.GetNetPower();
        int pointsLeft = strategicMap.Players[strategicMap.SeatedPlayer].MagicControl.ResearchPointsLeft;
        int upkeep = strategicMap.Players[strategicMap.SeatedPlayer].MagicControl.GetManaUpkeep();
        SpellId? spellId = strategicMap.Players[strategicMap.SeatedPlayer].MagicControl.ResearchSpellId;
        int researchPower = Round((double)(PowerSlider.Position * manaPower) / Percent.Whole);
        manaPower -= researchPower;
        if (spellId is SpellId researchSpellId)
        {
            StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
            int turns = engineStrategicMap.Players[engineStrategicMap.SeatedPlayer].MagicControl.ResearchTurns(researchPower, points: pointsLeft);
            Spell? spell = UI.Engine.GamePack.SpellControl[researchSpellId];
            SpellNameLabel.Text = spell.SpellName;
            string formatTurnsString = FormatTurnsString(UI.Engine, turns: turns);
            ResearchLeftLabel.Text = formatTurnsString;
        }
        else
        {
            string none = UI.Engine.TranslateResourceString(GameText.NoneText);
            SpellNameLabel.Text = none;
            ResearchLeftLabel.Text = "-";
        }

        NetManaLabel.Text = $"{manaPower.ToString(CultureInfo.InvariantCulture)}-{upkeep.ToString(CultureInfo.InvariantCulture)}={(manaPower - upkeep).ToString(CultureInfo.InvariantCulture)}";
        ManaLabel.Text = manaPower.ToString(CultureInfo.InvariantCulture);
        ResearchLabel.Text = researchPower.ToString(CultureInfo.InvariantCulture);
        Window.IsDrawn = false;
    }

    // AoWPowerDlg.pas:61
    public void CancelBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    // AoWPowerDlg.pas:67
    public void PowerSliderChange() => UpdatePower();

    // AoWPowerDlg.pas:108
    public void SetBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap.Players[strategicMap.SeatedPlayer].MagicControl.ChangePowerSettings(PowerSlider.Position))
        {
            Window.Visible = false;
        }
    }

    // AoWPowerDlg.pas:115
    public void PAManaDraw(Image sender, LockedSurface lockedSurface)
    {
        int x = sender.Window.AbsoluteLeft;
        int y = sender.Window.AbsoluteTop;
        int intensity = Round((double)((Percent.Whole - PowerSlider.Position) * FullPowerIntensity) / Percent.Whole);
        ImageDraw.Required(UI.Graphics.MiscArt, index: 7).ShowBlended(sender.WinLeft + x, sender.WinTop + y, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[intensity]);
    }

    // AoWPowerDlg.pas:128
    public void PAResDraw(Image sender, LockedSurface lockedSurface)
    {
        int x = sender.Window.AbsoluteLeft;
        int y = sender.Window.AbsoluteTop;
        int intensity = Round((double)(PowerSlider.Position * FullPowerIntensity) / Percent.Whole);
        ImageDraw.Required(UI.Graphics.MiscArt, index: 8).ShowBlended(sender.WinLeft + x, sender.WinTop + y, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[intensity]);
    }

    // AoWPowerDlg.pas:141
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    private static readonly string s_turnFormat = "%s turn";

    /// <summary>The intensity of the light on the symbol of a side that gets all the power.</summary>
    private const int FullPowerIntensity = 50;

    private static string FormatTurnsString(GameEngine engine, int turns)
    {
        if (turns == 1)
        {
            string oneTurnFormat = engine.TranslateResourceString(s_turnFormat);
            FormatArg oneTurnArgument = (FormatArg)Cp1252.Byte('1');
            return AbilityRules.Format(oneTurnFormat, arguments: new ReadOnlySpan<FormatArg>(ref oneTurnArgument));
        }
        string manyTurnsFormat = engine.TranslateResourceString(GameText.TurnsFormat);
        FormatArg turnsArgument = (FormatArg)turns.ToString(CultureInfo.InvariantCulture);
        return AbilityRules.Format(manyTurnsFormat, arguments: new ReadOnlySpan<FormatArg>(ref turnsArgument));
    }
}
