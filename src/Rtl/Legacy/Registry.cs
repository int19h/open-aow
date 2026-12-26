using Aow.Rtl.Host;

namespace Aow.Rtl;

public class DelphiRegistry
{
    private readonly ISettingsStore _values = RtlHost.Settings ?? new MemorySettingsStore();
    private string _key = "";

    public bool OpenKey(string name, bool create)
    {
        _key = name;
        return true;
    }

    public void CloseKey() => _key = "";
    public bool ValueExists(string name) => _values.Read($"{_key}\\{name}") is not null;
    public int ReadInteger(string name) => (int)_values.Read($"{_key}\\{name}")!;
    public bool ReadBool(string name) => (bool)_values.Read($"{_key}\\{name}")!;
    // REGISTRY.PAS TRegistry.ReadString returns '' for a missing value (strings.md 2.2).
    public string ReadString(string name) => (string?)_values.Read($"{_key}\\{name}") ?? "";
    public void WriteInteger(string name, int value) => _values.Write($"{_key}\\{name}", value);
    public void WriteBool(string name, bool value) => _values.Write($"{_key}\\{name}", value);
    public void WriteString(string name, string value) => _values.Write($"{_key}\\{name}", value);

    public int ReadBinaryData(string name, Span<byte> buffer, int byteCount)
    {
        byte[] bytes = (byte[])_values.Read($"{_key}\\{name}")!;
        int count = Math.Min(byteCount, bytes.Length);
        bytes.AsSpan(0, length: count).CopyTo(buffer);
        return count;
    }

    public void WriteBinaryData(string name, ReadOnlySpan<byte> buffer, int byteCount) => _values.Write($"{_key}\\{name}", buffer[..byteCount].ToArray());
}
