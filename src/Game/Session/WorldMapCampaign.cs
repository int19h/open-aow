// Translated from AoWVideoDlg.pas.
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Tree;

using Aow.Game.Magic.Abilities;

using Aow.Game.Saves;

namespace Aow.Game.Session;

// faction, state, page
public sealed class WorldMapCampaign(CustomNode? owner) : Campaign(owner)
{
    // AoWVideoDlg.pas:334
    public new const int ClassId = 2_248_704;

    public int Faction { get; private set; }

    public WorldMapCampaignState State { get; set; }
    public int Page { get; set; }

    // AoWVideoDlg.pas:337
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Faction = persister.Int32("Faction", value: Faction);
    }

    // AoWVideoDlg.pas:343
    public override CampaignScenario CreateScenario() => new WorldMapCampaignScenario(null) { Holder = CreationHolder() };

    // AoWVideoDlg.pas:353
    public override string GetAutoSaveFileName(CampaignAutoSaveType auto)
    {
        string result;
        if (auto == CampaignAutoSaveType.ScenarioFinished)
        {
            result = Engine.StrategicMap.MapName;
            if (Faction == 0)
            {
                result = $"{result}_{AbilityRules.TranslateResourceString(Engine, text: s_wonText)}";
            }
            else
            {
                // { Original uses Won for both factions. }
                result = $"{result}-{AbilityRules.TranslateResourceString(Engine, text: s_wonText)}";
            }

            // The campaign autosave takes the extension the host writes (own-formats.md 4.2).
            result += FileBoundary.WriteExtension(DocumentKind.CampaignSave);
        }
        else
        {
            return base.GetAutoSaveFileName(auto);
        }

        return result;
    }

    private static readonly string s_wonText = "Won";

    // The windows ask for the scenarios that the campaign names. A missing index is a broken campaign.
    // It is not turned into a search for scenario -1.
    internal static WorldMapCampaignScenario GetCampaignScenario(WorldMapCampaign campaign, int? index)
        => index is >= 0 and int id && campaign.Scenarios.GetScenario<WorldMapCampaignScenario>(id) is { } scenario
            ? scenario
            : throw new InvalidOperationException("The campaign has no scenario at this index.");
}
