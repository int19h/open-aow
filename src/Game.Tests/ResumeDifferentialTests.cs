using Aow.Formats;
using Aow.Game.Saves;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

public sealed class ResumeDifferentialTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private const string SnapshotVariable = "AOW_RESUME817_DIFF";
    private const string SaveMarker = "RESUME_SAVE ";

    [InstalledCreateFact]
    public async Task ASnapshotDoesNotChangeTheRealSaveAfterATurn()
    {
        if (IsChild())
        {
            Play((form, rival) =>
            {
                _ = rival.WaitForRequest(form);
                if (Environment.GetEnvironmentVariable(SnapshotVariable) == "1")
                {
                    _ = ResumeSave.WriteSnapshot(form.UI.Engine);
                }
                rival.Send(form, reply: RecordedReply);
                Press(form, button: "Seat00Btn");
                for (int i = 0; i < FrameLimit && !(rival.Status.Day == 2 && rival.Status.Request is not null); i++)
                {
                    form.UI.NewTurnDialog.Window.Visible = false;
                    Run(form, count: 1);
                }
                string path = form.UI.Engine.StrategicMap.FileName;
                form.UI.Engine.SaveHsm(path, progress: null, profile: GameProfile.WorldMap);
                using Stream stream = RtlHost.Files.Open(path, mode: FileOpenMode.Read | FileOpenMode.ShareDenyWrite);
                using MemoryStream memory = new();
                stream.CopyTo(memory);
                Console.WriteLine($"{SaveMarker}{Convert.ToBase64String(memory.ToArray())}");
            });
            return;
        }

        string withSnapshot = await RunWithSnapshot(true);
        string withoutSnapshot = await RunWithSnapshot(false);
        Assert.Equal(withoutSnapshot, actual: withSnapshot);
    }

    private async Task<string> RunWithSnapshot(bool writeSnapshot)
    {
        Environment.SetEnvironmentVariable(SnapshotVariable, value: writeSnapshot ? "1" : "0");
        try
        {
            string log = await RunChild(nameof(ASnapshotDoesNotChangeTheRealSaveAfterATurn));
            string encoded = log.Split('\n').Select(static line => line.Trim()).First(line => line.StartsWith(SaveMarker, comparisonType: StringComparison.Ordinal))[SaveMarker.Length..];
            _ = Convert.FromBase64String(encoded);
            return encoded;
        }
        finally
        {
            Environment.SetEnvironmentVariable(SnapshotVariable, value: null);
        }
    }
}
