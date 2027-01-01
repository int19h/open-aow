using Aow.Formats.Json;
using Aow.Formats.Schema;
using Aow.Formats.Tree;

namespace Aow.Formats.Original;

/// <summary>
/// The document of one object image under a named class, and the image of one such document, over
/// the same two backends the file profiles use. Tests call it. It is not part of the public
/// format API.
/// </summary>
internal static class PilotImage
{
    public static JsonObject Decode(byte[] image, string className, string engine = "game")
    {
        FormatSchema schema = FormatSchema.Current;
        SchemaClass schemaClass = schema.Get(className);
        return DocumentBackend.Write(ImageTree.Read(image, schemaClass, schema, engine), schemaClass, schema, engine);
    }

    public static byte[] Encode(JsonObject jsonObject, string className, string engine = "game")
    {
        FormatSchema schema = FormatSchema.Current;
        SchemaClass schemaClass = schema.Get(className);
        // The class of an object belongs to its holder, and the caller names the class.
        JsonObject body = new() { Span = jsonObject.Span };
        body.Members.AddRange(jsonObject.Members.Where(static member => member.Name != "$class"));
        return ImageTree.Write(DocumentBackend.Read(body, schemaClass, schema, engine), schemaClass, schema, engine);
    }
}
