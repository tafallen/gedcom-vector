using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The conversion rows of the identifiers (Rulings 4 and 5). 5.5.1 <c>AFN</c>, <c>RFN</c> and <c>RIN</c> become 7.0
/// <c>EXID</c> with a <c>TYPE</c> naming them, and back. Every other 7.0 <c>EXID</c> and every <c>UID</c> becomes
/// <c>_EXID</c> and <c>_UID</c> in 5.5.1, whatever the <see cref="DowngradeStrategy"/>. <c>REFN</c> needs no row.
/// </summary>
internal static class IdentifierRows
{
    // The 7.0 spec's registry of EXID types (not in the vendored tables) names no URI for these three, so these are
    // Ruling 5's.
    private const string AfnType = "https://gedcom.io/terms/v7/AFN";
    private const string RfnType = "https://gedcom.io/terms/v7/RFN";
    private const string RinType = "https://gedcom.io/terms/v7/RIN";

    /// <summary>5.5.1 <c>AFN</c> to 7.0 <c>EXID</c> with <c>TYPE</c> <c>https://gedcom.io/terms/v7/AFN</c>.</summary>
    public static void AfnToExid(ConversionScope scope, GedcomStructure node) => ToExid(scope, node, AfnType);

    /// <summary>5.5.1 <c>RFN</c> to 7.0 <c>EXID</c> with <c>TYPE</c> <c>https://gedcom.io/terms/v7/RFN</c>.</summary>
    public static void RfnToExid(ConversionScope scope, GedcomStructure node) => ToExid(scope, node, RfnType);

    /// <summary>
    /// 5.5.1 <c>RIN</c> to 7.0 <c>EXID</c> with <c>TYPE</c> <c>https://gedcom.io/terms/v7/RIN</c>. A <c>RIN</c> of the
    /// 5.5.1 submission record is left to the <see cref="LossSweep"/>: 7.0 has no such record.
    /// </summary>
    public static void RinToExid(ConversionScope scope, GedcomStructure node)
    {
        if (scope.Parent?.Tag == "SUBN")
        {
            return;
        }

        ToExid(scope, node, RinType);
    }

    /// <summary>
    /// 7.0 <c>EXID</c> to 5.5.1: with a <c>TYPE</c> naming <c>AFN</c>, <c>RFN</c> or <c>RIN</c> and a record that has
    /// that tag in 5.5.1 (and does not hold one yet), it becomes that tag, reported with
    /// <see cref="GedcomDiagnosticCode.IdentifierConverted"/>. Any other becomes <c>_EXID</c> with its <c>TYPE</c>,
    /// reported with <see cref="GedcomDiagnosticCode.KeptAsExtension"/>.
    /// </summary>
    public static void ExidTo551(ConversionScope scope, GedcomStructure node)
    {
        var tag = TagOfType(TypeOf(node));
        if (tag is not null && node.Value is not null && scope.Parent is { } parent && Allows551(parent.Tag, tag) && !HasChild(parent, tag))
        {
            node.Tag = tag;
            node.Children.RemoveAll(static c => c.Tag == "TYPE" && c.ChildCount == 0);
            scope.Report(GedcomDiagnosticCode.IdentifierConverted, ConversionAction.Transformed);
            return;
        }

        KeepAsExtension(scope, node);
    }

    /// <summary>7.0 <c>UID</c> to 5.5.1 <c>_UID</c>, the common 5.5.1 practice.</summary>
    public static void UidTo551(ConversionScope scope, GedcomStructure node) => KeepAsExtension(scope, node);

    private static void ToExid(ConversionScope scope, GedcomStructure node, string type)
    {
        node.Tag = "EXID";
        node.Children.Insert(0, new GedcomStructure { Tag = "TYPE", Value = type });
        scope.Report(GedcomDiagnosticCode.IdentifierConverted, ConversionAction.Transformed);
    }

    private static void KeepAsExtension(ConversionScope scope, GedcomStructure node)
    {
        scope.Report(GedcomDiagnosticCode.KeptAsExtension, ConversionAction.KeptAsExtension);
        node.Tag = "_" + node.Tag;
    }

    private static string? TypeOf(GedcomStructure node)
    {
        foreach (var child in node.ChildSpan)
        {
            if (child.Tag == "TYPE")
            {
                return child.Value;
            }
        }

        return null;
    }

    private static string? TagOfType(string? type) => type switch
    {
        AfnType => "AFN",
        RfnType => "RFN",
        RinType => "RIN",
        _ => null,
    };

    // The 5.5.1 records that have the tag (RecordMaps): AFN on INDI; RFN on INDI and SUBM; RIN on every record kind but
    // the header-level ones. The 7.0 SNOTE becomes a 5.5.1 NOTE record, and children are converted first.
    private static bool Allows551(string recordTag, string tag) => tag switch
    {
        "AFN" => recordTag == "INDI",
        "RFN" => recordTag is "INDI" or "SUBM",
        _ => recordTag is "INDI" or "FAM" or "SOUR" or "REPO" or "OBJE" or "SUBM" or "SNOTE" or "NOTE",
    };

    private static bool HasChild(GedcomStructure parent, string tag)
    {
        foreach (var child in parent.ChildSpan)
        {
            if (child.Tag == tag)
            {
                return true;
            }
        }

        return false;
    }
}
