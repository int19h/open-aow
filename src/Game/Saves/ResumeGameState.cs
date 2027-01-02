using System.Security.Cryptography;
using System.Text;
using Aow.Engine.Nodes;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Saves;

internal interface IResumeGame
{
    string GameIdentity { get; set; }
    string? ResumeFileName { get; set; }
}

internal static class ResumeGameState
{
    internal static string IdentityOf(EngineObject game)
    {
        IResumeGame resume = (IResumeGame)game;
        if (resume.GameIdentity.Length == 0)
        {
            string fileName = game switch
            {
                GameMap map => map.FileName,
                Campaign campaign => campaign.FileName,
                _ => "",
            };
            resume.GameIdentity = IdentityForFile(game, fileName);
        }
        return resume.GameIdentity;
    }

    internal static string IdentityForFile(EngineObject game, string fileName)
    {
        string baseName = Path.GetFileName(fileName.Replace('\\', '/'));
        string stable = game is StrategicMap map ? $"{baseName}\0{map.MapName}\0{map.InitialRandomSeed}" : baseName;
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(stable)));
    }

    internal static void SetIdentity(EngineObject game, string identity) => ((IResumeGame)game).GameIdentity = identity;

    internal static string? ResumeNameOf(EngineObject game) => ((IResumeGame)game).ResumeFileName;

    internal static void SetResumeName(EngineObject game, string? fileName) => ((IResumeGame)game).ResumeFileName = fileName;
}
