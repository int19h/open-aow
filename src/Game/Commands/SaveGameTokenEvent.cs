// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiPaths;

namespace Aow.Game.Commands;

// save filename
public class SaveGameTokenEvent(CustomNode? owner) : TokenEvent(owner)
{
    public new const int ClassId = 135_444;

    public string FileName { get; set; } = "";

    // MoveT.PAS:1848
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        FileName = persister.String("FileName", value: FileName);
    }

    // MoveT.PAS:1854
    public override ExecuteResult Execute(TokenExecutor executor)
    {
        _ = base.Execute(executor);
        if (PlayerIdExtensions.ToOriginal(Engine.StrategicMap.SeatedPlayer) == executor.ActiveTokenControlIndex)
        {
            if (executor.ExecuteCount == 0)
            {
                string fileName = ExtractFileName(FileName);
                string message = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_savingGameFormat), arguments: [fileName]);
                Engine.StrategicMap.ShowMessage(message);
                return ExecuteResult.Retry;
            }
            else
            {
                string fileName = ExtractFileName(FileName);
                string message = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.GameSavedFormat), arguments: [fileName]);
                Engine.StrategicMap.ShowMessage(message);
                try
                {
                    Engine.StrategicMap.DisableTurnTimer();
                    if (Engine.Campaign is not null)
                    {
                        Engine.SaveCampaign(FileName);
                        // The test above found the campaign.
                        Engine.Campaign.FileName = FileName;
                    }
                    else
                    {
                        Engine.SaveHsm(FileName, progress: null, profile: GameProfile.WorldMap);
                        Engine.StrategicMap.FileName = FileName;
                    }
                }
                catch (Exception error)
                {
                    HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                    string errorMessage = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_errorSavingFormat), arguments: [PlayerFiles.HostName(FileName)]);
                    Engine.StrategicMap.ShowMessage(errorMessage);
                }
                finally
                {
                    // The original leaves the timer disabled on failure (deviations.md section 99).
                    Engine.StrategicMap.EnableTurnTimer();
                }

                return ExecuteResult.Done;
            }
        }
        else
        {
            return ExecuteResult.Done;
        }
    }

    private static readonly string s_savingGameFormat = "saving: %s";
    private static readonly string s_errorSavingFormat = "Error saving: %s";
}
