namespace Aow.ModTool;

/// <summary>A failure that the tool tells its user in one sentence.</summary>
internal sealed class ToolException(string message) : Exception(message);
