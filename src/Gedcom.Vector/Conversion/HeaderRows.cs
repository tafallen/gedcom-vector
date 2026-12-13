using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The conversion rows of the header, the submitter and the 5.5.1 submission. The header <c>FILE</c> and <c>SUBN</c>,
/// the <c>SUBN</c> record and the 7.0 <c>SCHMA</c> need no row: the <see cref="LossSweep"/> drops or keeps them.
/// </summary>
internal static class HeaderRows
{
    private const string LineageLinked = "LINEAGE-LINKED";
    private const string Utf8 = "UTF-8";

    /// <summary>
    /// 5.5.1 <c>HEAD.CHAR</c> to 7.0: 7.0 is UTF-8 only, so a standard 5.5.1 character set (<c>UTF-8</c>,
    /// <c>UNICODE</c>, <c>ANSEL</c>, <c>ASCII</c>) with at most its <c>VERS</c>, and nothing under that, is removed with no entry. Any other is
    /// left to the <see cref="LossSweep"/>, which reports it.
    /// </summary>
    public static void RemoveCharacterSet(ConversionScope scope, GedcomStructure node)
    {
        if (IsStandardCharacterSet(node.Value) && HasOnlyLeafChildren(node, "VERS"))
        {
            scope.Remove();
        }
    }

    /// <summary>
    /// 5.5.1 <c>HEAD.GEDC.FORM</c> to 7.0: 7.0 is lineage-linked only, so <c>LINEAGE-LINKED</c> (any case) with no
    /// substructures is removed with no entry. Any other form is left to the <see cref="LossSweep"/>, which reports it.
    /// </summary>
    public static void RemoveLineageLinkedForm(ConversionScope scope, GedcomStructure node)
    {
        if (string.Equals(node.Value, LineageLinked, StringComparison.OrdinalIgnoreCase) && node.ChildCount == 0)
        {
            scope.Remove();
        }
    }

    /// <summary>
    /// 7.0 <c>HEAD.GEDC</c> to 5.5.1: 5.5.1 requires <c>GEDC.FORM</c>, so <c>FORM LINEAGE-LINKED</c> is added after
    /// <c>VERS</c> when the <c>GEDC</c> has no <c>FORM</c>. Not reported: it names the form the 7.0 document already has.
    /// </summary>
    public static void AddLineageLinkedForm(ConversionScope scope, GedcomStructure node)
    {
        var children = node.Children;
        var at = children.Count;
        for (var i = 0; i < children.Count; i++)
        {
            if (children[i].Tag == "FORM")
            {
                return;
            }

            if (children[i].Tag == "VERS")
            {
                at = i + 1;
            }
        }

        children.Insert(at, new GedcomStructure { Tag = "FORM", Value = LineageLinked });
    }

    /// <summary>
    /// 7.0 <c>HEAD</c> to 5.5.1, which requires <c>CHAR</c>: <c>CHAR UTF-8</c> is added after <c>GEDC</c> when the header
    /// has none. Not reported: it names the encoding the 7.0 document already has (7.0 is UTF-8 only). A <c>CHAR</c> the
    /// 7.0 header holds anyway (an extension there) is kept as written instead.
    /// </summary>
    public static void AddCharacterSet(ConversionScope scope, GedcomStructure node)
    {
        var children = node.Children;
        var at = children.Count;
        for (var i = 0; i < children.Count; i++)
        {
            if (children[i].Tag == "CHAR")
            {
                return;
            }

            if (children[i].Tag == "GEDC")
            {
                at = i + 1;
            }
        }

        children.Insert(at, new GedcomStructure { Tag = "CHAR", Value = Utf8 });
    }

    /// <summary>
    /// <c>HEAD.LANG</c> and <c>SUBM.LANG</c> between the 5.5.1 language names and the 7.0 BCP 47 tags (Ruling 14),
    /// through <see cref="LanguageTable"/>. A 7.0 tag with no exact name takes the nearest 5.5.1 name (approximate, one way). A rewritten value is reported with
    /// <see cref="GedcomDiagnosticCode.ValueRewritten"/>; a value outside the table is lost by the strategy: dropped with
    /// <see cref="GedcomDiagnosticCode.ValueNotConvertible"/>, or kept as <c>_LANG</c> with
    /// <see cref="GedcomDiagnosticCode.KeptAsExtension"/>.
    /// </summary>
    public static void ConvertLanguage(ConversionScope scope, GedcomStructure node)
    {
        var converted = scope.Target == GedcomSpecVersion.Gedcom70
            ? LanguageTable.TryToBcp47(node.Value, out var value)
            : LanguageTable.TryTo551(node.Value, out value);
        if (converted)
        {
            if (!string.Equals(node.Value, value, StringComparison.Ordinal))
            {
                node.Value = value;
                scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
            }

            return;
        }

        // A 7.0 tag with no exact 5.5.1 name takes the nearest name: approximate, reported with the original primary tag.
        if (scope.Target == GedcomSpecVersion.Gedcom551 && LanguageTable.TryToNearest551(node.Value, out var nearest, out var primary))
        {
            node.Value = nearest;
            scope.ReportNoted(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed, "the language tag " + primary + " has no exact 5.5.1 name; the nearest was used");
            return;
        }

        scope.Lose(node, GedcomDiagnosticCode.ValueNotConvertible);
    }

    /// <summary>
    /// 7.0 <c>HEAD</c> to 5.5.1, which requires <c>HEAD.SUBM</c> (Ruling 9). A header without one points to the first
    /// submitter record, reported at <c>HEAD.SUBM</c> with <see cref="GedcomDiagnosticCode.HeaderValueRewritten"/>; with
    /// no submitter record, a new <c>@U&lt;n&gt;@ SUBM</c> with <c>NAME Unknown</c> is added and pointed to, reported once,
    /// at the new record, with <see cref="GedcomDiagnosticCode.RecordCreated"/>.
    /// </summary>
    public static void EnsureSubmitter(ConversionScope scope, GedcomStructure node)
    {
        foreach (var child in node.ChildSpan)
        {
            if (child.Tag == "SUBM")
            {
                return;
            }
        }

        var pointer = new GedcomStructure { Tag = "SUBM", Value = scope.FirstRecord("SUBM")?.Xref, ValueIsPointer = true };
        if (pointer.Value is not null)
        {
            scope.ReportChild(pointer, GedcomDiagnosticCode.HeaderValueRewritten, ConversionAction.Transformed);
        }
        else
        {
            pointer.Value = scope.NewXref('U');
            var submitter = new GedcomStructure { Tag = "SUBM", Xref = pointer.Value };
            submitter.Children.Add(new GedcomStructure { Tag = "NAME", Value = "Unknown" });
            scope.AddRecord(submitter);
            scope.ReportRecord(submitter, GedcomDiagnosticCode.RecordCreated, ConversionAction.Transformed);
        }

        node.Children.Add(pointer);
    }

    private static bool IsStandardCharacterSet(string? value) =>
        string.Equals(value, Utf8, StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "UNICODE", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "ANSEL", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "ASCII", StringComparison.OrdinalIgnoreCase);

    private static bool HasOnlyLeafChildren(GedcomStructure node, string tag)
    {
        foreach (var child in node.ChildSpan)
        {
            if (child.Tag != tag || child.ChildCount > 0)
            {
                return false;
            }
        }

        return true;
    }
}
