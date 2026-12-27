using Aow.Formats;
using Aow.Formats.Json;
using Aow.Formats.Mapping;

namespace Aow.Game.Saves;

/// <summary>A member that names an identity of a domain. Absence is the reader default and refers to nothing.</summary>
public sealed class Reference(string member, ReferenceDomain domain) : ContentRule
{
    private string? _className;

    public override IEnumerable<string> Members => [member];

    public override void Attach(string persistedName) => _className = persistedName;

    public override IEnumerable<FormatDiagnostic> Check(ContentScope scope, JsonObject value, DocumentNodePath path)
    {
        if (NumberOf(_className, member, value: value[member]) is { } target && !scope.Identities(domain).Contains(target))
        {
            yield return Dangling(scope, target, value: value[member]!, at: path.Member(member), domain);
        }
    }

    /// <summary>The number that a value of a member of the attached class stands for.</summary>
    internal static long? NumberOf(string? className, string member, JsonValue? value)
        => DocumentNumbers.Of(GameFiles.Schema.Get(className ?? throw new InvalidOperationException($"The rule of {member} is not attached to a class.")), member, value);

    internal static FormatDiagnostic Dangling(ContentScope scope, long target, JsonValue value, DocumentNodePath at, ReferenceDomain domain)
        => scope.Context.At(Codes.Reference, message: $"The {domain.Name} {target} is absent from {scope.RootPath}.{domain.Owner}. Use an existing one.", value: value, path: at,
            rejected: target.ToString(System.Globalization.CultureInfo.InvariantCulture), constraint: $"{domain.Name} in {scope.RootPath}.{domain.Owner}");
}
