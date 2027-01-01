namespace Aow.Game.Seats;

/// <summary>What the play of a seat does now. The name goes into the status file, the text to the player.</summary>
public sealed class SeatStage
{
    private SeatStage(string name, string text)
    {
        Name = name;
        Text = text;
    }

    public string Name { get; }

    public string Text { get; }

    public static SeatStage Watching { get; } = new("watching", text: SeatText.Watching);

    public static SeatStage Waiting { get; } = new("waiting", text: SeatText.Waiting);

    public static SeatStage Paused { get; } = new("paused", text: SeatText.Paused);

    public static SeatStage Running { get; } = new("running", text: SeatText.Running);

    public static SeatStage TakenOver { get; } = new("taken over", text: SeatText.TakenOver);

    public static SeatStage Over { get; } = new("over", text: SeatText.Over);

    public static SeatStage Unsupported { get; } = new("unsupported", text: SeatText.Unsupported);

    public static SeatStage Closed { get; } = new("closed", text: SeatText.Closed);

    public override string ToString() => Name;
}
