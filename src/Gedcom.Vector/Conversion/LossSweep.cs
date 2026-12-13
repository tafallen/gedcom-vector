using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The last step of a conversion before mapping: walks the converted trees with the target version's rules and handles
/// every structure the target cannot hold there (a standard tag with no rule, or a payload of the wrong pointer shape)
/// by the <see cref="DowngradeStrategy"/>: dropped with <see cref="GedcomDiagnosticCode.NotInTargetVersion"/>, or kept
/// as <c>_</c> plus its tag with <see cref="GedcomDiagnosticCode.KeptAsExtension"/>. Such a structure's subtree is not
/// walked, and neither is an extension's (a tag starting with <c>_</c>), a tagless placeholder's, that of a structure
/// the source version already held as an extension (<see cref="ConversionSession.IsSourceExtension"/>), or that of a
/// structure below <see cref="MapContext.MaxModelledLevel"/> that the mapping keeps as an extension (not the parts of a
/// scalar at that level): each stays as written and is not reported.
/// </summary>
internal static class LossSweep
{
    public static void Run(ConversionSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var versions = session.Target == GedcomSpecVersion.Gedcom70 ? GedcomVersions.V70 : GedcomVersions.V551;
        var path = new List<string>(16);
        List<GedcomStructure>? dropped = null;
        foreach (var record in session.Records)
        {
            if (Visit(session, record, "", versions, path, DiagnosticArguments.SafeXref(record.Xref)))
            {
                (dropped ??= []).Add(record);
            }
        }

        RemoveAll(session.Records, dropped);
    }

    // Returns true when the node is to be dropped from its parent.
    private static bool Visit(ConversionSession session, GedcomStructure node, string parentTypeId, GedcomVersions versions, List<string> path, string? recordXref)
    {
        // The path holds the node's ancestors, so its length is the node's level. The parts of a scalar at the deepest
        // modelled level (a DATE's TIME) are read with it, so they are swept as anywhere.
        if (node.Tag.Length == 0
            || node.Tag[0] == '_'
            || (path.Count > MapContext.MaxModelledLevel && MappingRegistry.MapsChildrenAsElements(parentTypeId)))
        {
            return false;
        }

        if (session.IsSourceExtension(node))
        {
            // The mapping will read the target's own tags, so text there must not be written as a pointer.
            if (session.Xrefs is { } xrefs && MappingRegistry.Covers(parentTypeId, node.Tag, versions, out var own) && StructureMap.IsWrongShape(own.Pointer, node))
            {
                xrefs.TakeAsTargetText(node);
            }

            return false;
        }

        path.Add(node.Tag);
        try
        {
            if (!MappingRegistry.Covers(parentTypeId, node.Tag, versions, out var rule) || StructureMap.IsWrongShape(rule.Pointer, node))
            {
                return Lose(session, node, path, recordXref);
            }

            List<GedcomStructure>? dropped = null;
            foreach (var child in node.ChildSpan)
            {
                if (Visit(session, child, rule.TypeId, versions, path, recordXref))
                {
                    (dropped ??= []).Add(child);
                }
            }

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

    private static bool Lose(ConversionSession session, GedcomStructure node, List<string> path, string? recordXref)
    {
        var tagPath = ConversionSession.PathOf(path);
        if (session.Strategy == DowngradeStrategy.ReportAndKeepAsExtension)
        {
            session.AddEntry(recordXref, tagPath, GedcomDiagnosticCode.KeptAsExtension, ConversionAction.KeptAsExtension, node.Tag, []);
            node.Tag = "_" + node.Tag;
            return false;
        }

        session.AddEntry(recordXref, tagPath, GedcomDiagnosticCode.NotInTargetVersion, ConversionAction.Dropped, node.Tag, []);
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
