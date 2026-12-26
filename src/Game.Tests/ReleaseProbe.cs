using System.Reflection;
using Aow.Formats;
using Aow.Formats.Json;
using Aow.Formats.Original;
using Aow.Platform.Import;

namespace Aow.Game.Tests;

/// <summary>
/// Reads the installed <c>Release.hss</c> in a process that has not used a type from
/// <c>Aow.Game</c>. The method that reads names only <c>Aow.Formats</c>. The parent test host
/// has already loaded the units assembly, so it starts this process instead of reading here.
/// </summary>
internal static class ReleaseRead
{
    public static int Read(string folder)
    {
        try
        {
            EnumerationOptions anyCase = new() { MatchCasing = MatchCasing.CaseInsensitive, MatchType = MatchType.Simple };
            string? releaseDirectory = Directory.EnumerateDirectories(folder, searchPattern: "Release", enumerationOptions: anyCase).FirstOrDefault();
            string? release = releaseDirectory is null
                ? null
                : Directory.EnumerateFiles(releaseDirectory, searchPattern: "Release.hss", enumerationOptions: anyCase).FirstOrDefault();
            if (release is null)
            {
                Console.WriteLine("RELEASE_READ=fail");
                Console.WriteLine("Release.hss is absent.");
                return 1;
            }

            FileProfile profile = FileProfile.Find("scenario-set")
                ?? throw new InvalidOperationException("The scenario-set profile is missing.");
            ImportResult imported = GameFiles.Import(File.ReadAllBytes(release), profile: profile, kind: "scenario-set", fileName: "Release.hss");
            string? kind = imported.Document["$kind"] is JsonString value ? value.Value : null;
            if (kind != "scenario-set")
            {
                Console.WriteLine("RELEASE_READ=fail");
                Console.WriteLine(kind ?? "The document has no kind.");
                return 1;
            }

            Console.WriteLine("RELEASE_READ=ok");
            return 0;
        }
        catch (Exception error)
        {
            Console.WriteLine("RELEASE_READ=fail");
            Console.WriteLine(error.ToString());
            return 1;
        }
    }
}

/// <summary>The start check and the import, after <see cref="ReleaseRead"/> has read the file.</summary>
internal static class ReleaseProbe
{
    public static int Finish(string[] args)
    {
        try
        {
            string folder = args[1];
            bool canStart = GameDataImporter.CanStart(folder);
            Console.WriteLine(canStart ? "CAN_START=true" : "CAN_START=false");
            using FileStream zip = File.OpenRead(args[2]);
            GameDataImporter.Import(zip, folder: folder + ".probe-import");
            Console.WriteLine("IMPORT=ok");
            return canStart ? 0 : 1;
        }
        catch (Exception error)
        {
            Console.WriteLine("IMPORT=fail");
            Console.WriteLine(error.ToString());
            return 1;
        }
    }

    public static int InvokeFinish(string[] args)
    {
        MethodInfo finish = typeof(ReleaseProbe).GetMethod(nameof(Finish))
            ?? throw new InvalidOperationException("ReleaseProbe.Finish is missing.");
        return (int)finish.Invoke(obj: null, parameters: [args])!;
    }
}
