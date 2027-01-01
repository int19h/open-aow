using Aow.Formats.Json;
using Aow.Formats.Schema;

namespace Aow.Formats.Mapping;

/// <summary>
/// The numbers that the values of a member stand for, for a rule that looks at a document. The
/// document has names for the numbers of many members, and a rule that compares numbers sees nothing there.
/// </summary>
public static class DocumentNumbers
{
    /// <summary>The number of a value of a member, or null when the value is no number and no name of one. The reader of the document refuses such a value.</summary>
    public static long? Of(SchemaClass schemaClass, string member, JsonValue? value)
    {
        ArgumentNullException.ThrowIfNull(schemaClass);
        return value switch
        {
            JsonInteger number => number.Value,
            JsonString name => schemaClass.PropertyByName(member)?.Names?.NumberOf(name.Value),
            _ => null,
        };
    }
}
