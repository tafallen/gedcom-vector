using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// Converts a <see cref="GedcomDocument"/> between GEDCOM 5.5.1 and 7.0. The document is written in its own version and
/// read back as raw structures; each structure the source version models is rewritten in the target's form, what the
/// target cannot hold is dropped or kept as an extension (<see cref="DowngradeStrategy"/>) and reported, and the result
/// is mapped into a new document with the target version's rules. The source document is not changed.
/// A structure the source version does not define where it stands, or whose payload is of the wrong kind there, such as a
/// 5.5.1 <c>ALIA</c> with a name, is converted as any other where the target version defines it. Elsewhere its tag gains
/// a leading underscore, whatever the strategy, and it is reported with
/// <see cref="GedcomDiagnosticCode.KeptAsExtension"/>; its value and substructures stay as written. A structure whose
/// tag already starts with an underscore is not changed, and neither is one whose tag would not be a valid extension tag.
/// A record with a value where the versions give it none, such as <c>0 @S1@ SOUR text</c>, is converted as that record,
/// with the value as a <c>NOTE</c> (<see cref="GedcomDiagnosticCode.ValueRewritten"/>).
/// Conversion to 7.0 also renames the xrefs that 7.0 does not allow, such as <c>@i-1@</c>, with every pointer to them
/// (<see cref="GedcomDiagnosticCode.XrefRenamed"/>); all other xrefs stay the same. Text that only looks like such a
/// pointer, under a tag that takes none, stays the same text.
/// A structure below level 100, which the model holds as an extension, is not converted: it is copied as written, with
/// its substructures (pointers in it are still renamed), and reported once with
/// <see cref="GedcomDiagnosticCode.NestingTooDeep"/>, wherever the conversion places it.
/// </summary>
public static class GedcomVersionConverter
{
    // The 5.5.1 own-version text is folded with CONC (the raw reader joins it again): an unfolded line longer than the
    // reader's line limit would be truncated. 7.0 is never folded.
    private const int FoldLength551 = 255;

    // The own-version read keeps every line whole: a 7.0 value is never folded, so one line can be as long as the value.
    // It is a limit only; the line reader's buffer grows to it as lines need.
    private const int RawReadMaxLineLength = int.MaxValue / 2;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Converts <paramref name="document"/> to <paramref name="target"/>; converting to its own version copies it.</summary>
    /// <param name="document">The document; it is not changed.</param>
    /// <param name="target">The version to convert to.</param>
    /// <param name="strategy">What to do with structures the target version cannot hold.</param>
    /// <returns>
    /// A new document in <paramref name="target"/> and the report of what changed. Diagnostics the conversion raises
    /// (its own-version write and read of the source, and the mapping of the result) are in the report's
    /// <see cref="ConversionReport.Diagnostics"/>; the new document's own diagnostics list is empty.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    /// <exception cref="ArgumentException">The <see cref="GedcomDocument.SourceVersion"/> of <paramref name="document"/> is not a defined version.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="target"/> or <paramref name="strategy"/> is not a member of its enumeration.
    /// </exception>
    /// <exception cref="InvalidOperationException">A structure of the document cannot be written as GEDCOM text, a model element built in code is nested below level 100, or a list of the document has a null entry (lists of strings may have them).</exception>
    public static ConversionResult Convert(GedcomDocument document, GedcomSpecVersion target, DowngradeStrategy strategy = DowngradeStrategy.ReportAndDrop)
    {
        ArgumentNullException.ThrowIfNull(document);
        GedcomSpecVersionCheck.ThrowIfUndefinedSource(document, nameof(document));
        GedcomSpecVersionCheck.ThrowIfUndefined(target, nameof(target));

        if (strategy is not (DowngradeStrategy.ReportAndDrop or DowngradeStrategy.ReportAndKeepAsExtension))
        {
            throw new ArgumentOutOfRangeException(nameof(strategy), strategy, "Unknown downgrade strategy.");
        }

        var source = document.SourceVersion;
        var report = new ConversionReport(source, target);
        var records = ReadRawRecords(document, source, target, report);
        RestoreCharacterSet(document, records);
        var session = new ConversionSession(records, source, target, strategy, report);
        session.Xrefs = source != target && target == GedcomSpecVersion.Gedcom70 ? XrefRows.Find(session) : null;
        ApplyRows(session);
        if (source != target)
        {
            LossSweep.Run(session);
            session.RemoveUntrueEntries();
            session.Xrefs?.Run();
        }

        return new ConversionResult(Map(records, target, report, session.TooDeep), report);
    }

    // The document's own-version text, read back without mapping: every level-0 record is kept with its raw tree.
    // The text is not the caller's, so its xrefs are not checked: 5.5.1 allows them, and writing a 7.0 copy reports them.
    // The extension URIs of a 7.0 document are read only for a copy: they go with the SCHMA, which 5.5.1 does not have and
    // the loss sweep reports.
    private static List<GedcomStructure> ReadRawRecords(GedcomDocument document, GedcomSpecVersion source, GedcomSpecVersion target, ConversionReport report)
    {
        var text = GedcomDocumentWriter.WriteToString(
            document,
            new GedcomWriteOptions { TargetVersion = source, LineEnding = GedcomLineEnding.Lf, MaxLineLength = source == GedcomSpecVersion.Gedcom551 ? FoldLength551 : 0 },
            out _,
            checkXrefs: false,
            report.DiagnosticBag);

        GedcomReadResult read;
        using (var stream = new MemoryStream(Utf8.GetBytes(text), writable: false))
        {
            var options = new GedcomReadOptions { MapModel = false, MaxLineLength = RawReadMaxLineLength, ResolveExtensionUris = target == GedcomSpecVersion.Gedcom70, PointersByForm = true };
            read = GedcomDocumentReader.Read(stream, options, report.DiagnosticBag);
        }

        var kept = read.Document.ExtensionRecords;
        var records = new List<GedcomStructure>(kept.Count + 4);
        foreach (var record in kept)
        {
            records.Add(record.Structure);
        }

        return records;
    }

    // The own-version text is UTF-8, so its 5.5.1 CHAR names UTF-8 whatever the source declares (the write's 4001 is left
    // out of the report). The rows must see what the source declares: a standard character set is implied by 7.0 and
    // removed silently, any other is lost and reported, and a copy keeps it. So the source's CHAR payload, and its VERS,
    // are put back on the raw header.
    private static void RestoreCharacterSet(GedcomDocument document, List<GedcomStructure> records)
    {
        var header = document.Header;
        if (document.SourceVersion != GedcomSpecVersion.Gedcom551 || header.CharacterSet is not { } declared)
        {
            return;
        }

        var head = records.Find(static r => r.Tag == "HEAD");
        var characterSet = head?.Children.Find(static c => c.Tag == "CHAR");
        if (characterSet is null || characterSet.Value == declared)
        {
            return;
        }

        characterSet.Value = declared;
        if (header.CharacterSetVersion is { } version && !characterSet.Children.Exists(static c => c.Tag == "VERS"))
        {
            characterSet.Children.Add(new GedcomStructure { Tag = "VERS", Value = version });
        }
    }

    // Visits every structure the source version's rules know and applies its rows for the target: a before-children row
    // first, then (unless that row removed the structure) the children, then an after-children row.
    internal static void ApplyRows(ConversionSession session)
    {
        var versions = ToVersions(session.Source);
        var path = new List<string>(16);
        var ancestors = new List<GedcomStructure>(16);

        // A snapshot: records a row adds are already in the target's form.
        foreach (var record in session.Records.ToArray())
        {
            Visit(session, record, ancestors, "", versions, path, DiagnosticArguments.SafeXref(record.Xref));
        }

        session.ApplyEdits(session.Records, 0);
    }

    private static void Visit(
        ConversionSession session,
        GedcomStructure node,
        List<GedcomStructure> ancestors,
        string parentTypeId,
        GedcomVersions versions,
        List<string> path,
        string? recordXref)
    {
        // A structure below the deepest modelled level is held by the source document as an extension, and is reported
        // here, since the conversion may move it higher. The path holds the node's ancestors, so its length is the level.
        // The parts of a scalar at the deepest level (a DATE's TIME) are read with it, so they are converted as anywhere.
        if (path.Count > MapContext.MaxModelledLevel && MappingRegistry.MapsChildrenAsElements(parentTypeId))
        {
            path.Add(node.Tag);
            session.MarkTooDeep(node, ConversionSession.PathOf(path), recordXref);
            path.RemoveAt(path.Count - 1);
            return;
        }

        // A structure the source rules do not model (an extension, an unknown tag or a wrong-shape payload) is not
        // walked into. The loss sweep, which knows its place in the result, converts it there or makes it an extension.
        // Text that is only shaped like a pointer, and that 7.0 would not read as one, is converted as any other text.
        var covered = MappingRegistry.Covers(parentTypeId, node.Tag, versions, out var rule);
        if (covered && ancestors.Count == 0 && session.Source != session.Target && RecordTextRule.Applies(rule!, node, ToVersions(session.Target)))
        {
            var text = RecordTextRule.Take(node);
            ConvertStructure(session, node, ancestors, parentTypeId, rule!, versions, path, recordXref);
            RecordTextRule.AddNote(session, node, text, recordXref);
            return;
        }

        if (covered && session.Xrefs is { } xrefs && StructureMap.IsWrongShape(rule!.Pointer, node))
        {
            xrefs.TakeAsText(node);
        }

        if (!covered || (StructureMap.IsWrongShape(rule!.Pointer, node) && !EventTextRows.IsOrdinanceWithText(rule, node, session.Target)))
        {
            session.MarkSourceExtension(node);
            return;
        }

        ConvertStructure(session, node, ancestors, parentTypeId, rule, versions, path, recordXref);
    }

    /// <summary>
    /// Converts <paramref name="node"/> as a structure of the type <paramref name="rule"/> gives: its rows and, with the
    /// rules of <paramref name="versions"/>, the source version, its substructures. <paramref name="ancestors"/> and
    /// <paramref name="path"/> go from the level-0 record to its parent. What the rows do to its siblings waits for
    /// <see cref="ConversionSession.ApplyEdits"/>.
    /// </summary>
    internal static void ConvertStructure(
        ConversionSession session,
        GedcomStructure node,
        List<GedcomStructure> ancestors,
        string parentTypeId,
        ChildRule rule,
        GedcomVersions versions,
        List<string> path,
        string? recordXref)
    {
        var parent = ancestors.Count == 0 ? null : ancestors[^1];

        // A row converts from the other version: converting to the source's own version applies none, so it copies.
        var converting = session.Source != session.Target;
        path.Add(node.Tag);
        if (converting)
        {
            // Before the rows, so that a moved FORM is converted as the file's. A copy leaves it to the mapping below.
            MisplacedMedia.MoveRaw(node, rule.TypeId, versions, path, recordXref, session.Report.DiagnosticBag);
        }

        if (converting && ConversionTable.TryGetRow(rule.TypeId, session.Target, beforeChildren: true, out var before))
        {
            var scope = session.ScopeOf(node, parent, ancestors, rule.TypeId, parentTypeId, recordXref, path);
            before.Apply(scope, node);

            // A structure the row removed, or kept as an extension (its subtree kept as written), is not walked into.
            if (scope.Removed || node.Tag.StartsWith('_'))
            {
                path.RemoveAt(path.Count - 1);
                return;
            }
        }

        if (node.ChildCount > 0)
        {
            // A snapshot: a child's row may change the list. What it removes or adds there waits until all are visited.
            ancestors.Add(node);
            var edits = session.PendingEdits;
            foreach (var child in node.ChildSpan.ToArray())
            {
                Visit(session, child, ancestors, rule.TypeId, versions, path, recordXref);
            }

            ancestors.RemoveAt(ancestors.Count - 1);
            if (session.PendingEdits > edits)
            {
                session.ApplyEdits(node.Children, edits);
            }
        }

        if (converting && ConversionTable.TryGetRow(rule.TypeId, session.Target, beforeChildren: false, out var row))
        {
            row.Apply(session.ScopeOf(node, parent, ancestors, rule.TypeId, parentTypeId, recordXref, path), node);
        }

        path.RemoveAt(path.Count - 1);
    }

    // Maps the converted trees into a new document with the target version's rules, as the reader would. Records
    // before the first tagged record (placeholders for stray text) are kept without dispatching, as the reader does.
    // A structure the rows already reported for its depth is not reported again.
    private static GedcomDocument Map(List<GedcomStructure> records, GedcomSpecVersion target, ConversionReport report, IReadOnlySet<GedcomStructure>? tooDeep)
    {
        var result = new GedcomDocument();
        var mapper = new GedcomModelMapper(result, new MapContext(target, report.DiagnosticBag, null) { ReportedTooDeep = tooDeep });
        var headerSeen = false;
        for (var i = 0; i < records.Count; i++)
        {
            var record = records[i];
            if (!headerSeen && record.Tag.Length == 0)
            {
                mapper.KeepRecord(record, i);
                continue;
            }

            headerSeen = true;
            mapper.MapRecord(record, i);
        }

        mapper.Complete();
        result.SourceVersion = target;
        return result;
    }

    internal static GedcomVersions ToVersions(GedcomSpecVersion version) =>
        version == GedcomSpecVersion.Gedcom70 ? GedcomVersions.V70 : GedcomVersions.V551;
}
