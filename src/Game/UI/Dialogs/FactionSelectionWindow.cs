
using System.Diagnostics.CodeAnalysis;
using Aow.Formats;
using Aow.Game.Draw.Images;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class FactionSelectionWindow(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Panel FactionPanel { get; private set; } = null!;
    public Label TopLabel { get; private set; } = null!;
    public Panel LightPanel { get; private set; } = null!;
    public Memo LightTextMemo { get; private set; } = null!;
    public Button LightStartButton { get; private set; } = null!;
    public Button LightBackButton { get; private set; } = null!;
    public Image LightSphereImage { get; private set; } = null!;
    public Panel DarkPanel { get; private set; } = null!;
    public Button DarkStartButton { get; private set; } = null!;
    public Button DarkBackButton { get; private set; } = null!;
    public Label LightNameLabel { get; private set; } = null!;
    public Memo DarkTextMemo { get; private set; } = null!;
    public Label DarkNameLabel { get; private set; } = null!;
    public Image DarkSphereImage { get; private set; } = null!;

    /// <summary>The fade starts here and steps down until the side text is gone.</summary>
    private const int FullFade = 100;

    /// <summary>The fade loses this much on each update.</summary>
    private const int FadeStep = 6;

    /// <summary>The faction panel cell without a chosen faction.</summary>
    private const int ChoiceTexture = 0;

    /// <summary>The faction panel cell of the Keepers.</summary>
    private const int KeepersTexture = 1;

    /// <summary>The faction panel cell of the Cult of Storms.</summary>
    private const int CultOfStormsTexture = 2;

    public int Fade { get; set; }
    public int FadeImage { get; private set; }
    public int FadeDirection { get; private set; }

    public byte[] SelectionFlags { get; } = new byte[4];

    // AoWSelFactionWin.pas:63
    public void CloseSelection()
    {
        UI.Graphics.FactionWindow.ReleaseDiscardableImageData();
        UI.TitleWindow.MainWindow.Visible = false;
        UI.TitleScene.ShowScene(true);
        FactionPanel.Visible = false;
        Fade = 0;
    }

    // AoWSelFactionWin.pas:72
    public void LStartClick(int side)
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (StartCampaignJoin(UI.CampaignJoinDialog, faction: side))
        {
            UI.Graphics.FactionWindow.ReleaseDiscardableImageData();
            FactionPanel.Visible = false;
            Fade = 0;
        }
    }

    // AoWSelFactionWin.pas:82
    public void LightPnlMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (!DarkNameLabel.Visible && !LightNameLabel.Visible)
        {
            DarkNameLabel.Visible = true;
            DarkTextMemo.Visible = true;
            DarkBackButton.Visible = true;
            DarkStartButton.Visible = true;
            DarkBackButton.CaptureInput = true;
            DarkStartButton.CaptureInput = true;
            TopLabel.Visible = false;
            Fade = FullFade;
            FactionPanel.ImageLibraryIndexTexture = CultOfStormsTexture;
            FadeImage = 0;
            FadeDirection = 1;
        }
    }

    // AoWSelFactionWin.pas:100
    public void DarkPnlMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (!LightNameLabel.Visible && !DarkNameLabel.Visible)
        {
            LightNameLabel.Visible = true;
            LightTextMemo.Visible = true;
            LightBackButton.Visible = true;
            LightStartButton.Visible = true;
            LightBackButton.CaptureInput = true;
            LightStartButton.CaptureInput = true;
            TopLabel.Visible = false;
            Fade = FullFade;
            FactionPanel.ImageLibraryIndexTexture = KeepersTexture;
            FadeImage = 0;
            FadeDirection = 1;
        }
    }

    // AoWSelFactionWin.pas:118
    public void LBackClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        LightBackButton.CaptureInput = false;
        LightStartButton.CaptureInput = false;
        Fade = FullFade;
        FadeImage = 0;
        FadeDirection = 0;
    }

    // AoWSelFactionWin.pas:128
    public void DBackClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        DarkBackButton.CaptureInput = false;
        DarkStartButton.CaptureInput = false;
        Fade = FullFade;
        FadeImage = 0;
        FadeDirection = 0;
    }

    // AoWSelFactionWin.pas:138
    public void FactionPnlMouseMove(ShiftStates shift, int x, int y)
    {
        if (!LightPanel.Handled && !DarkNameLabel.Visible && !DarkPanel.Handled && !LightNameLabel.Visible)
        {
            DarkSphereImage.Visible = false;
            LightSphereImage.Visible = false;
            string chooseFaction = UI.Engine.TranslateResourceString(LobbyText.ChooseFactionText);
            TopLabel.Text = chooseFaction;
        }
    }

    // AoWSelFactionWin.pas:148
    public void LightPnlMouseMove(ShiftStates shift, int x, int y)
    {
        if (!LightNameLabel.Visible && !DarkSphereImage.Visible)
        {
            DarkSphereImage.Visible = true;
            LightSphereImage.Visible = false;
            string cultOfStorms = UI.Engine.TranslateResourceString(LobbyText.CultOfStormsText);
            TopLabel.Text = cultOfStorms;
        }
    }

    // AoWSelFactionWin.pas:158
    public void DarkPnlMouseMove(ShiftStates shift, int x, int y)
    {
        if (!DarkNameLabel.Visible && !LightSphereImage.Visible)
        {
            DarkSphereImage.Visible = false;
            LightSphereImage.Visible = true;
            string keepers = UI.Engine.TranslateResourceString(LobbyText.KeepersText);
            TopLabel.Text = keepers;
        }
    }

    // AoWSelFactionWin.pas:174
    public void FactionPnlUpdate()
    {
        if (UI.FactionSelectionWindow.Fade >= 0)
        {
            UI.FactionSelectionWindow.Fade -= FadeStep;
            if (Fade < FadeStep)
            {
                if (LightStartButton.Visible && !LightStartButton.CaptureInput)
                {
                    LightNameLabel.Visible = false;
                    LightTextMemo.Visible = false;
                    LightBackButton.Visible = false;
                    LightStartButton.Visible = false;
                    LightSphereImage.Visible = false;
                    TopLabel.Visible = true;
                    string chooseFaction = UI.Engine.TranslateResourceString(LobbyText.ChooseFactionText);
                    TopLabel.Text = chooseFaction;
                    FactionPanel.ImageLibraryIndexTexture = ChoiceTexture;
                }
                else
                {
                    if (DarkStartButton.Visible && !DarkStartButton.CaptureInput)
                    {
                        DarkNameLabel.Visible = false;
                        DarkTextMemo.Visible = false;
                        DarkBackButton.Visible = false;
                        DarkStartButton.Visible = false;
                        DarkSphereImage.Visible = false;
                        TopLabel.Visible = true;
                        string chooseFaction = UI.Engine.TranslateResourceString(LobbyText.ChooseFactionText);
                        TopLabel.Text = chooseFaction;
                        FactionPanel.ImageLibraryIndexTexture = ChoiceTexture;
                    }
                }
            }

            Rect panelRectangle = new(FactionPanel.AbsoluteLeft, FactionPanel.AbsoluteTop, FactionPanel.AbsoluteLeft + FactionPanel.WinWidth, FactionPanel.AbsoluteTop + FactionPanel.WinHeight);

            _ = UI.TitleWindow.MainWindow.AddBlitRectangle(panelRectangle, sender: null);
        }
    }

    // AoWSelFactionWin.pas:210
    [SuppressMessage("Style", "IDE0010:Populate switch", Justification = "A key this method does not read does nothing.")]
    public void FactionPnlKeyDown(in VirtualKey key, ShiftStates shift)
    {
        switch (key)
        {
            case VirtualKey.Escape:
                CloseSelection();
                break;
            default:
                break;
        }
    }

    // The campaign, the first scenario and its human leader are checked before any screen change.
    // A refusal leaves the faction choice where it was.
    private static bool StartCampaignJoin(CampaignJoinDialog dialog, int faction)
    {
        int texture = 0;
        bool isCampaignLoaded = false;
        switch (faction)
        {
            case 0:
                if (!LoadWorldCampaign(dialog.UI.WorldMap, name: "Keepers.cam"))
                {
                    return false;
                }

                texture = UIGraphics.FactionTextureBase;
                isCampaignLoaded = true;
                break;
            case 1:
                if (!LoadWorldCampaign(dialog.UI.WorldMap, name: "Storm.cam"))
                {
                    return false;
                }

                texture = UIGraphics.FactionTextureBase + 1;
                isCampaignLoaded = true;
                break;
            default:
                break;
        }

        WorldMapCampaign? campaign = dialog.UI.WorldMap.CampaignOrNull;
        if (campaign is null)
        {
            return false;
        }

        int? path = WorldMapCampaign.GetCampaignScenario(campaign, index: 0).GetPath(0);
        if (path is not { } pathId)
        {
            throw new InvalidOperationException("The first campaign scenario has no first path.");
        }

        int scenarioIndex = campaign.Scenarios.IndexOfId(pathId);
        if (scenarioIndex < 0)
        {
            throw new InvalidOperationException("The first path is not a scenario of the campaign.");
        }

        WorldMapCampaignScenario campaignScenario = WorldMapCampaign.GetCampaignScenario(index: scenarioIndex, campaign: dialog.UI.WorldMap.Campaign);
        string previewName = FileBoundary.ReadName($"{dialog.UI.Engine.StartupDirectory}Scenario\\Campaign\\{campaignScenario.FileName}");
        (StrategicMap? hexSpriteMap, FileLogRecord? openedRecord) = dialog.UI.Engine.CreatePreviewHsm<StrategicMap>(previewName, profile: GameProfile.WorldMap);
        if (hexSpriteMap is null)
        {
            dialog.UI.FileDialogWindow.PresentLoadFailure(previewName, recorded: openedRecord);
            return false;
        }

        int playerIndex = hexSpriteMap.Players.FindIndex(static player => player.PlayerType == PlayerType.Human);
        Player? humanPlayer = hexSpriteMap.Players.FindPlayer(playerIndex);
        if (humanPlayer is null)
        {
            InvalidOperationException error = new("The first campaign scenario has no human player.");
            FileLogRecord recorded = FileBoundary.RecordLoadFailure(previewName, profile: GameProfile.WorldMap, operation: "preview", error: error);
            dialog.UI.FileDialogWindow.PresentLoadFailure(previewName, recorded: recorded);
            hexSpriteMap.Dispose();
            return false;
        }

        using (hexSpriteMap)
        {
            hexSpriteMap.TranslateLeaderNames();
            dialog.Leader.Assign(humanPlayer.LeaderSetup, dialog.UI.Engine);
        }

        dialog.ResetCampaignJoin();
        dialog.Faction = faction;
        dialog.Stage = CampaignJoinStage.Introduction;
        DelphiStringList introduction = [];
        if (isCampaignLoaded)
        {
            dialog.CharacterGenerationPanel.ImageLibraryIndexTexture = texture;
            dialog.UI.Engine.GamePack.TextControl.RetrieveText(texture, text: (DelphiStringCollection)(object)introduction);
        }

        ParseFontText(introduction.Text, strings: (DelphiStringCollection)(object)dialog.ScrollText, font: dialog.UI.Fonts.Age15WhiteOnGrey, maxWidth: 300);
        return true;
    }

    // A refused campaign shows the file and leaves the installed campaign in place. The caller
    // starts nothing.
    private static bool LoadWorldCampaign(WorldMap dialog, string name)
    {
        string fileName = FileBoundary.ReadName($"{dialog.UI.Engine.StartupDirectory}Scenario\\Campaign\\{name}");
        WorldMapCampaign? before = dialog.UI.Engine.Campaign;
        FileLogRecord? recorded = null;
        try
        {
            // The report already showed the drops. A refused campaign shows this record.
            _ = DroppedObjectReport.Load(dialog.UI, fileName: fileName, load: dropped => { recorded = dialog.UI.Engine.LoadCampaign(fileName, dropped: dropped); });
        }
        catch (GameFileErrorException error)
        {
            dialog.UI.FileDialogWindow.PresentLoadFailure(fileName, recorded: error.Record);
            return false;
        }

        WorldMapCampaign? after = dialog.UI.Engine.Campaign;
        if (after is null || ReferenceEquals(after, objB: before))
        {
            dialog.UI.FileDialogWindow.PresentLoadFailure(fileName, recorded: recorded);
            return false;
        }

        return true;
    }

    private static void ParseFontText(string text, DelphiStringCollection strings, ImageLibraryFont font, int maxWidth)
    {
        int characterIndex = 1;
        int lineWidth = 0;
        string line = "";
        int wordLength;
        for (int length = text.Length; characterIndex <= length; characterIndex += wordLength)
        {
            byte lead = Cp1252.Byte(text[characterIndex - 1]);
            if (lead == Cp1252.Byte('\r') || lead == Cp1252.Byte(' '))
            {
                characterIndex++;
            }

            wordLength = 0;
            while (characterIndex + wordLength <= length)
            {
                byte character = Cp1252.Byte(text[characterIndex + wordLength - 1]);
                if (character == Cp1252.Byte('\n') || character == Cp1252.Byte('\r') || character == Cp1252.Byte(' '))
                {
                    break;
                }

                wordLength++;
            }
            string word = DelphiStrings.Copy(text, index: characterIndex, count: wordLength);
            int textWidth = font.GetTextWidth(word);
            if (lineWidth + textWidth > maxWidth && !DelphiStrings.IsEmpty(line))
            {
                _ = strings.Add(line);
                line = "";
                lineWidth = 0;
            }
            if (!DelphiStrings.IsEmpty(line))
            {
                line = $"{line} {word}";
                lineWidth = lineWidth + textWidth + font.GetTextWidth(" ");
            }
            else
            {
                line += word;
                lineWidth += textWidth;
            }
            if (characterIndex + wordLength <= length && text[characterIndex + wordLength - 1] == '\n')
            {
                _ = strings.Add(line);
                line = "";
                lineWidth = 0;
                characterIndex++;
            }
        }
        if (!DelphiStrings.IsEmpty(line))
        {
            _ = strings.Add(line);
        }
    }
}
