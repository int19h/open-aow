using Aow.Graphics;
// Translated from AoWE.pas.

namespace Aow.Game.Events;

public readonly record struct ShowMessageInfo
{
    public string Text { get => field ?? ""; init; }

    public Color Color { get; init; }
}
