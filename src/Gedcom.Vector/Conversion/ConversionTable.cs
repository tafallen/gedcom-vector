using System.Diagnostics.CodeAnalysis;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Conversion;

/// <summary>Converts one structure; see <see cref="ConversionScope"/> for what it may change.</summary>
/// <param name="scope">The structure's place in the document and the conversion's tools.</param>
/// <param name="node">The structure, a source-version structure whose substructures are already converted.</param>
internal delegate void ConversionRowAction(ConversionScope scope, GedcomStructure node);

/// <summary>One row of the conversion table: what converting a structure of one source type to one target version does.</summary>
/// <param name="Id">The row's id; its worked example in the tests carries the same id.</param>
/// <param name="SourceTypeId">The structure type id in the source version, as <c>MappingRegistry.Covers</c> gives it.</param>
/// <param name="Target">The version converted to.</param>
/// <param name="Apply">The conversion.</param>
internal sealed record ConversionRow(string Id, string SourceTypeId, GedcomSpecVersion Target, ConversionRowAction Apply);

/// <summary>
/// The conversion rows, looked up by source structure type id and target version. A structure with no row is copied
/// unchanged; the <see cref="LossSweep"/> then removes what the target version cannot hold.
/// </summary>
internal static class ConversionTable
{
    private const string Gedcom70Version = "7.0";
    private const string Gedcom551Version = "5.5.1";

    private static readonly ConversionRow[] AllRows =
    [
        new("header-version-70", "GEDC-VERS", GedcomSpecVersion.Gedcom70, static (_, node) => SetHeaderVersion(node, GedcomSpecVersion.Gedcom70)),
        new("header-version-551", "GEDC-VERS", GedcomSpecVersion.Gedcom551, static (_, node) => SetHeaderVersion(node, GedcomSpecVersion.Gedcom551)),
        new("head-char-70", "g551-CHAR", GedcomSpecVersion.Gedcom70, HeaderRows.RemoveCharacterSet),
        new("gedc-form-70", "g551-GEDC-FORM", GedcomSpecVersion.Gedcom70, HeaderRows.RemoveLineageLinkedForm),
        new("gedc-form-551", "GEDC", GedcomSpecVersion.Gedcom551, HeaderRows.AddLineageLinkedForm),
        new("head-lang-70", "HEAD-LANG", GedcomSpecVersion.Gedcom70, HeaderRows.ConvertLanguage),
        new("head-lang-551", "HEAD-LANG", GedcomSpecVersion.Gedcom551, HeaderRows.ConvertLanguage),
        new("subm-lang-70", "SUBM-LANG", GedcomSpecVersion.Gedcom70, HeaderRows.ConvertLanguage),
        new("subm-lang-551", "SUBM-LANG", GedcomSpecVersion.Gedcom551, HeaderRows.ConvertLanguage),
        new("subm-missing-551", "HEAD", GedcomSpecVersion.Gedcom551, HeaderRows.EnsureSubmitter),
        new("afn-70", "g551-AFN", GedcomSpecVersion.Gedcom70, IdentifierRows.AfnToExid),
        new("rfn-70", "g551-RFN", GedcomSpecVersion.Gedcom70, IdentifierRows.RfnToExid),
        new("rin-70", "g551-RIN", GedcomSpecVersion.Gedcom70, IdentifierRows.RinToExid),
        new("exid-551", "EXID", GedcomSpecVersion.Gedcom551, IdentifierRows.ExidTo551),
        new("uid-551", "UID", GedcomSpecVersion.Gedcom551, IdentifierRows.UidTo551),
    ];

    private static readonly Dictionary<(string SourceTypeId, GedcomSpecVersion Target), ConversionRow> ByKey = Index(AllRows);

    /// <summary>Gets every row, in declaration order.</summary>
    public static IReadOnlyList<ConversionRow> Rows => AllRows;

    /// <summary>Returns the row for a structure of type <paramref name="sourceTypeId"/> converted to <paramref name="target"/>, if any.</summary>
    public static bool TryGetRow(string sourceTypeId, GedcomSpecVersion target, [NotNullWhen(true)] out ConversionRow? row) =>
        ByKey.TryGetValue((sourceTypeId, target), out row);

    // HEAD.GEDC.VERS names the target version. A value the writer would keep for that version (any 7.x for 7.0,
    // exactly 5.5.1 for 5.5.1) is left alone, so converting to the same version changes nothing. Not reported: naming
    // the target version is the conversion itself.
    private static void SetHeaderVersion(GedcomStructure node, GedcomSpecVersion target)
    {
        var value = node.Value;
        var keep = target == GedcomSpecVersion.Gedcom70
            ? value is not null && value.StartsWith("7.", StringComparison.Ordinal)
            : value == Gedcom551Version;
        if (!keep)
        {
            node.Value = target == GedcomSpecVersion.Gedcom70 ? Gedcom70Version : Gedcom551Version;
        }
    }

    private static Dictionary<(string SourceTypeId, GedcomSpecVersion Target), ConversionRow> Index(ConversionRow[] rows)
    {
        var byKey = new Dictionary<(string SourceTypeId, GedcomSpecVersion Target), ConversionRow>();
        foreach (var row in rows)
        {
            if (!byKey.TryAdd((row.SourceTypeId, row.Target), row))
            {
                throw new InvalidOperationException("Two conversion rows serve the type id '" + row.SourceTypeId + "' for one target version.");
            }
        }

        return byKey;
    }
}
