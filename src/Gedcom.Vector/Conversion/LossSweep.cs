using System.Runtime.InteropServices;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The last step of a conversion before mapping: walks the converted trees with the target version's rules and handles
/// every structure the target cannot hold there (a standard tag with no rule, or a payload of the wrong pointer shape)
/// by the <see cref="DowngradeStrategy"/>: dropped with <see cref="GedcomDiagnosticCode.NotInTargetVersion"/>, or kept
/// as <c>_</c> plus its tag with <see cref="GedcomDiagnosticCode.KeptAsExtension"/>. A structure the source version
/// already held as an extension (<see cref="ConversionSession.IsSourceExtension"/>) is first converted by its rows where
/// the target version defines it, and is kept as <c>_</c> plus its tag elsewhere, whatever the strategy: the change of
/// version is no reason to drop it. It is kept so too when the target allows one and the source's own rules gave the
/// parent one already. The subtree of a structure kept or dropped is not walked, and neither is that of an
/// extension (a tag starting with <c>_</c>), of a tagless placeholder, or of a structure below
/// <see cref="MapContext.MaxModelledLevel"/> that the mapping keeps as an extension (not the parts of a scalar at that
/// level): each stays as written.
/// </summary>
internal static class LossSweep
{
    public static void Run(ConversionSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var versions = GedcomVersionConverter.ToVersions(session.Target);
        var path = new List<string>(16);
        var ancestors = new List<GedcomStructure>(16);
        List<GedcomStructure>? dropped = null;
        if (HasSourceExtension(session, CollectionsMarshal.AsSpan(session.Records)))
        {
            ConvertSourceExtensions(session, session.Records, "", versions, ancestors, path, null);
        }

        // By index: converting a structure can add a record, which comes before the trailer and so after this one.
        for (var i = 0; i < session.Records.Count; i++)
        {
            var record = session.Records[i];
            if (Visit(session, record, "", versions, ancestors, path, DiagnosticArguments.SafeXref(record.Xref)))
            {
                (dropped ??= []).Add(record);
            }
        }

        RemoveAll(session.Records, dropped);
    }

    // Returns true when the node is to be dropped from its parent.
    private static bool Visit(
        ConversionSession session,
        GedcomStructure node,
        string parentTypeId,
        GedcomVersions versions,
        List<GedcomStructure> ancestors,
        List<string> path,
        string? recordXref)
    {
        if (node.Tag.Length == 0 || node.Tag[0] == '_' || IsTooDeep(parentTypeId, path) || session.IsSourceExtension(node))
        {
            return false;
        }

        path.Add(node.Tag);
        try
        {
            if (!MappingRegistry.Covers(parentTypeId, node.Tag, versions, out var rule)
                || StructureMap.IsWrongShape(rule.Pointer, node)
                || IsUnderPlainParent(parentTypeId, versions, ancestors))
            {
                return Lose(session, node, path, recordXref);
            }

            if (node.ChildCount == 0)
            {
                return false;
            }

            ancestors.Add(node);
            if (HasSourceExtension(session, node.ChildSpan))
            {
                ConvertSourceExtensions(session, node.Children, rule.TypeId, versions, ancestors, path, recordXref);
            }

            List<GedcomStructure>? dropped = null;
            foreach (var child in node.ChildSpan)
            {
                if (Visit(session, child, rule.TypeId, versions, ancestors, path, recordXref))
                {
                    (dropped ??= []).Add(child);
                }
            }

            ancestors.RemoveAt(ancestors.Count - 1);
            if (dropped is not null)
            {
                RemoveAll(node.Children, dropped);
            }

            return false;
        }
        finally
        {
            path.RemoveAt(path.Count - 1);
        }
    }

    // Whether the target is 5.5.1 and has nothing under the last of the ancestors at its place, though the rules, which know a structure by
    // its type and not its place, have: the PLAC of an ordinance and of a source's events, any exact date but that of a
    // CHAN and the header's, and the OBJE that is a link to a record.
    private static bool IsUnderPlainParent(string parentTypeId, GedcomVersions versions, List<GedcomStructure> ancestors)
    {
        if (versions != GedcomVersions.V551 || ancestors.Count < 2)
        {
            return false;
        }

        var parent = ancestors[^1];
        var tag = ancestors[^2].Tag;
        return parentTypeId switch
        {
            "PLAC" => tag is "BAPL" or "CONL" or "ENDL" or "SLGC" or "SLGS" || (tag == "EVEN" && ancestors.Count > 2 && ancestors[^3].Tag == "DATA"),
            "DATE-exact" => tag is "STAT" or "DATA",
            "OBJE" => parent.ValueIsPointer,
            _ => false,
        };
    }

    // The path holds a node's ancestors, so its length is the node's level. The parts of a scalar at the deepest modelled
    // level (a DATE's TIME) are read with it, so they are swept as anywhere.
    private static bool IsTooDeep(string parentTypeId, List<string> path) =>
        path.Count > MapContext.MaxModelledLevel && MappingRegistry.MapsChildrenAsElements(parentTypeId);

    // Whether ConvertSourceExtensions has anything to do. Asked for every structure, so it makes no list of the children.
    private static bool HasSourceExtension(ConversionSession session, ReadOnlySpan<GedcomStructure> siblings)
    {
        if (session.HasSourceExtensions)
        {
            foreach (var sibling in siblings)
            {
                if (session.IsSourceExtension(sibling))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Handles the siblings that the source held as extensions, before any of them is swept: what their rows add and remove
    // is then in the list. Level-0 records have a null recordXref here, as each has its own.
    private static void ConvertSourceExtensions(
        ConversionSession session,
        List<GedcomStructure> siblings,
        string parentTypeId,
        GedcomVersions versions,
        List<GedcomStructure> ancestors,
        List<string> path,
        string? recordXref)
    {
        if (IsTooDeep(parentTypeId, path))
        {
            return;
        }

        // The tags of what the source version's rules know there, in the target's form.
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sibling in siblings)
        {
            if (!session.IsSourceExtension(sibling))
            {
                known.Add(sibling.Tag);
            }
        }

        // In 5.5.1 the TYPE of a FORM is its medium too.
        if (versions == GedcomVersions.V551 && parentTypeId == "FORM" && known.Contains("MEDI"))
        {
            known.Add("TYPE");
        }

        var edits = session.PendingEdits;
        foreach (var node in siblings.ToArray())
        {
            if (session.IsSourceExtension(node) && !StaysAsWritten(session, node, versions, isRecord: path.Count == 0))
            {
                ConvertSourceExtension(session, node, known.Contains(node.Tag), parentTypeId, versions, ancestors, path, path.Count == 0 ? DiagnosticArguments.SafeXref(node.Xref) : recordXref);
            }
        }

        session.ApplyEdits(siblings, edits);
    }

    // An extension, a placeholder for a malformed line, a structure reported as nested too deep (a row may have moved it
    // up), the HEAD or TRLR line itself, which a file must have, and a tag that an underscore does not make an extension tag.
    private static bool StaysAsWritten(ConversionSession session, GedcomStructure node, GedcomVersions versions, bool isRecord) =>
        node.Tag.Length == 0
        || node.Tag[0] == '_'
        || (isRecord && node.Tag is "HEAD" or "TRLR")
        || session.TooDeep?.Contains(node) == true
        || !GedcomLineTokenizer.IsValidTag(node.Tag)
        || (versions == GedcomVersions.V70 && node.Tag.Any(char.IsAsciiLetterLower));

    private static void ConvertSourceExtension(
        ConversionSession session,
        GedcomStructure node,
        bool parentHasOne,
        string parentTypeId,
        GedcomVersions versions,
        List<GedcomStructure> ancestors,
        List<string> path,
        string? recordXref)
    {
        var covered = MappingRegistry.Covers(parentTypeId, node.Tag, versions, out var rule) && !IsUnderPlainParent(parentTypeId, versions, ancestors);
        var isExtra = covered && parentHasOne && rule!.Single;
        if (covered && StructureMap.IsWrongShape(rule!.Pointer, node))
        {
            // The target may take text where the source has what is only shaped like a pointer.
            session.Xrefs?.TakeAsTargetText(node);
        }

        if (covered && !isExtra && (!StructureMap.IsWrongShape(rule!.Pointer, node) || EventTextRows.IsOrdinanceWithText(rule, node, session.Target)))
        {
            session.UnmarkSourceExtension(node);
            GedcomVersionConverter.ConvertStructure(session, node, ancestors, parentTypeId, rule, GedcomVersionConverter.ToVersions(session.Source), path, recordXref);
            return;
        }

        path.Add(node.Tag);
        session.AddEntry(
            node,
            recordXref,
            ConversionSession.PathOf(path),
            GedcomDiagnosticCode.KeptAsExtension,
            ConversionAction.KeptAsExtension,
            node.Tag,
            [],
            isExtra ? ConversionScope.OnlyOneAllowed : covered ? ConversionScope.ValueNotAllowed : null);
        path.RemoveAt(path.Count - 1);
        node.Tag = "_" + node.Tag;
    }

    private static bool Lose(ConversionSession session, GedcomStructure node, List<string> path, string? recordXref)
    {
        var tagPath = ConversionSession.PathOf(path);
        if (session.Strategy == DowngradeStrategy.ReportAndKeepAsExtension)
        {
            session.AddEntry(node, recordXref, tagPath, GedcomDiagnosticCode.KeptAsExtension, ConversionAction.KeptAsExtension, node.Tag, []);
            node.Tag = "_" + node.Tag;
            return false;
        }

        session.AddEntry(node, recordXref, tagPath, GedcomDiagnosticCode.NotInTargetVersion, ConversionAction.Dropped, node.Tag, []);
        session.NoteDropped(node);
        return true;
    }

    private static void RemoveAll(List<GedcomStructure> list, List<GedcomStructure>? dropped)
    {
        if (dropped is null)
        {
            return;
        }

        var drop = new HashSet<GedcomStructure>(dropped, ReferenceEqualityComparer.Instance);
        list.RemoveAll(drop.Contains);
    }
}
