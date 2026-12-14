using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// Text as the value of an event, whose payload is <c>Y</c> or nothing in both versions, or of an ordinance, which takes
/// no payload. Programs write one all the same (<c>1 MARR Civil</c>), and the source keeps it as the event's value, so a
/// conversion to 7.0 makes it a <c>NOTE</c>, which both have.
/// </summary>
internal static class EventTextRows
{
    private const string Yes = "Y";

    // The 7.0 structure types with the payload Y|<NULL> in payloads.tsv.
    private static readonly string[] Events =
    [
        "ADOP", "ANUL", "BAPM", "BARM", "BASM", "BIRT", "BLES", "BURI", "CHR", "CHRA", "CONF", "CREM", "DEAT", "DIV", "DIVF", "EMIG",
        "ENGA", "FAM-CENS", "FCOM", "GRAD", "IMMI", "INDI-CENS", "MARB", "MARC", "MARL", "MARR", "MARS", "NATU", "ORDN", "PROB", "RETI", "WILL",
    ];

    private static readonly string[] Ordinances = ["BAPL", "CONL", "ENDL", "INIL", "SLGC", "SLGS"];

    /// <summary>Returns the structure type ids of the events and ordinances.</summary>
    public static string[] TypeIds() => [.. Events, .. Ordinances];

    /// <summary>
    /// Returns whether <paramref name="node"/> is an ordinance with text, which <see cref="TextToNote"/> takes away in a
    /// conversion to <paramref name="target"/>, so that the payload does not make the structure an extension.
    /// </summary>
    public static bool IsOrdinanceWithText(ChildRule rule, GedcomStructure node, GedcomSpecVersion target) =>
        target == GedcomSpecVersion.Gedcom70 && !node.ValueIsPointer && !string.IsNullOrEmpty(node.Value) && Array.IndexOf(Ordinances, rule.TypeId) >= 0;

    /// <summary>
    /// Moves the value of an event or ordinance into a new <c>NOTE</c> after its other substructures, reported with
    /// <see cref="GedcomDiagnosticCode.ValueRewritten"/> at the event. An event keeps <c>Y</c>, and <c>y</c> becomes it, as
    /// the words of an enumeration do in any case. Any other value is text, <c>N</c> too: neither version gives it a
    /// meaning, and to write it as the 7.0 <c>NO</c>, which says that the event never happened, would be a guess.
    /// </summary>
    public static void TextToNote(ConversionScope scope, GedcomStructure node)
    {
        if (string.IsNullOrEmpty(node.Value))
        {
            return;
        }

        if (Array.IndexOf(Events, scope.TypeId) >= 0 && string.Equals(node.Value.Trim(), Yes, StringComparison.OrdinalIgnoreCase))
        {
            if (node.Value == Yes)
            {
                return;
            }

            node.Value = Yes;
        }
        else
        {
            node.Children.Add(new GedcomStructure { Tag = "NOTE", Value = node.Value });
            node.Value = null;
        }

        scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
    }
}
