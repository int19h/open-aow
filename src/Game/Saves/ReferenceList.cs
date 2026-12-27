using Aow.Formats;
using Aow.Formats.Json;

namespace Aow.Game.Saves;

/// <summary>A list member whose items name identities of a domain.</summary>
public sealed class ReferenceList(string member, ReferenceDomain domain) : ContentRule
{
    private string? _className;

    public override IEnumerable<string> Members => [member];

    public override void Attach(string persistedName) => _className = persistedName;

    public override IEnumerable<FormatDiagnostic> Check(ContentScope scope, JsonObject value, DocumentNodePath path)
    {
        if (value[member] is not JsonArray items)
        {
            yield break;
        }

        for (int i = 0; i < items.Items.Count; i++)
        {
            if (Reference.NumberOf(_className, member, value: items.Items[i]) is { } target && !scope.Identities(domain).Contains(target))
            {
                yield return Reference.Dangling(scope, target, value: items.Items[i], at: path.Member(member).Item(i), domain);
            }
        }
    }
}
