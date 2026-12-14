using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// A value on a level-0 record that neither version gives one (<c>0 @S1@ SOUR text</c>). The source document holds such a
/// record as an extension record because of that value alone, so a conversion takes the value away, converts the record
/// like any other and adds the value as a <c>NOTE</c>. No row does this: rows run for structures whose payload the rules
/// allow.
/// </summary>
internal static class RecordTextRule
{
    /// <summary>
    /// Returns whether <paramref name="record"/>, a level-0 record that <paramref name="rule"/> of the source version
    /// covers, has such a value and the target version has both the record and a <c>NOTE</c> under it. The header and the
    /// trailer, which take no xref, are no records in this sense.
    /// </summary>
    public static bool Applies(ChildRule rule, GedcomStructure record, GedcomVersions target) =>
        rule.TakesXref
        && rule.Pointer == PointerShape.Empty
        && !string.IsNullOrEmpty(record.Value)
        && MappingRegistry.Covers("", record.Tag, target, out var converted)
        && converted.Pointer == PointerShape.Empty
        && MappingRegistry.Covers(converted.TypeId, "NOTE", target, out _);

    /// <summary>
    /// Takes the value off <paramref name="record"/> and returns it, with the lines that continue it. A value shaped like a
    /// pointer is text: a record is not where a pointer stands.
    /// </summary>
    public static string Take(GedcomStructure record)
    {
        XrefRows.JoinContinuations(record);
        var text = record.Value!;
        record.Value = null;
        record.ValueIsPointer = false;
        return text;
    }

    /// <summary>
    /// Adds <paramref name="text"/> as the last <c>NOTE</c> of <paramref name="record"/>, whose substructures are
    /// converted already, so it stays as it is; reported with <see cref="GedcomDiagnosticCode.ValueRewritten"/> at the record.
    /// </summary>
    public static void AddNote(ConversionSession session, GedcomStructure record, string text, string? recordXref)
    {
        record.Children.Add(new GedcomStructure { Tag = "NOTE", Value = text });
        session.AddEntry(record, recordXref, ConversionSession.PathOf([record.Tag]), GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed, record.Tag, []);
    }
}
