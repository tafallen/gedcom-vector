using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The structures that 7.0 gives a required <c>TYPE</c> and 5.5.1 does not: a generic event, a fact and an identity
/// number. A conversion to 7.0 adds the <c>TYPE</c> where there is none.
/// </summary>
internal static class RequiredTypeRows
{
    private const string TypeTag = "TYPE";
    private const string Yes = "Y";
    private const string IdentityNumber = "IDNO";

    // The 7.0 structure types whose TYPE is {1:1} in cardinalities.tsv.
    private static readonly string[] Events = ["INDI-EVEN", "FAM-EVEN"];
    private static readonly string[] Facts = ["INDI-FACT", "FAM-FACT"];

    /// <summary>Returns the structure type ids served.</summary>
    public static string[] TypeIds() => [.. Events, .. Facts, IdentityNumber];

    /// <summary>
    /// Adds a <c>TYPE</c> as the first substructure of <paramref name="node"/> when it has none, or gives text to one that
    /// has none, reported with <see cref="GedcomDiagnosticCode.TypeAdded"/> at the structure. An <c>EVEN</c> whose text is
    /// one line other than <c>Y</c> gives that text, trimmed, to the <c>TYPE</c> and keeps none, as 5.5.1 programs write the
    /// kind of event there (<c>1 EVEN Census</c>); else the <c>TYPE</c> is <c>Event</c>, <c>Fact</c> or <c>Identifier</c>.
    /// </summary>
    public static void AddType(ConversionScope scope, GedcomStructure node)
    {
        var type = node.Children.Find(static c => c.Tag == TypeTag);
        if (type is not null && !string.IsNullOrWhiteSpace(type.Value))
        {
            return;
        }

        string text;
        if (Array.IndexOf(Events, scope.TypeId) >= 0)
        {
            var value = node.ValueIsPointer ? null : node.Value?.Trim();
            if (!string.IsNullOrEmpty(value) && !string.Equals(value, Yes, StringComparison.OrdinalIgnoreCase) && value.IndexOfAny(['\n', '\r']) < 0)
            {
                text = value;
                node.Value = null;
            }
            else
            {
                text = "Event";
            }
        }
        else
        {
            text = Array.IndexOf(Facts, scope.TypeId) >= 0 ? "Fact" : "Identifier";
        }

        if (type is null)
        {
            node.Children.Insert(0, new GedcomStructure { Tag = TypeTag, Value = text });
        }
        else
        {
            type.Value = text;
        }

        scope.Report(GedcomDiagnosticCode.TypeAdded, ConversionAction.Transformed);
    }
}
