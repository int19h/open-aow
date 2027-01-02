// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiPaths;

namespace Aow.Game.Commands;

// save filename
public class SaveGameTokenEvent(CustomNode? owner) : TokenEvent(owner)
{
    public new const int ClassId = 135_444;

    public string FileName { get; set; } = "";

    /// <summary>The player picks the place of this save after the write (deviations.md section 382).</summary>
    internal bool IsOutgoing => OutgoingSave.Is(Engine, path: FileName);

    /// <summary>The file is complete. The stream of the game does not have this.</summary>
    internal bool IsWritten { get; private set; }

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
            // The player picks the place of an outgoing save after this, and reads then that the game is saved.
            bool isOutgoing = IsOutgoing;
            if (executor.ExecuteCount == 0 && !isOutgoing)
            {
                string fileName = ExtractFileName(FileName);
                string message = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: s_savingGameFormat), arguments: [fileName]);
                Engine.StrategicMap.ShowMessage(message);
                return ExecuteResult.Retry;
            }
            else
            {
                if (!isOutgoing)
                {
                    string fileName = ExtractFileName(FileName);
                    string message = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: GameText.GameSavedFormat), arguments: [fileName]);
                    Engine.StrategicMap.ShowMessage(message);
                }

                StrategicMap map = Engine.StrategicMap;
                bool isModified = map.Status.Contains(HexSpriteMapStatuses.Modified);
                try
                {
                    Engine.StrategicMap.DisableTurnTimer();
                    if (Engine.Campaign is not null)
                    {
                        Engine.SaveCampaign(FileName);
                        if (!isOutgoing)
                        {
                            // The test above found the campaign.
                            Engine.Campaign.FileName = FileName;
                        }
                    }
                    else
                    {
                        Engine.SaveHsm(FileName, progress: null, profile: GameProfile.WorldMap);
                        if (!isOutgoing)
                        {
                            Engine.StrategicMap.FileName = FileName;
                        }
                    }

                    IsWritten = true;
                    if (isOutgoing)
                    {
                        // Each write clears the mark. This game is not saved until the player has the file.
                        map.RestoreModified(isModified);
                    }
                }
                catch (Exception error)
                {
                    HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                    string errorMessage = AbilityRules.Format(AbilityRules.TranslateResourceString(Engine, text: ErrorSavingFormat), arguments: [PlayerFiles.HostName(FileName)]);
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

    internal static string ErrorSavingFormat { get; } = "Error saving: %s";
}
