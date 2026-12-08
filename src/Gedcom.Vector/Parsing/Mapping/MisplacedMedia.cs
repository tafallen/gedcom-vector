using Gedcom.Vector.Conversion;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The children of one structure that stand at the wrong level and are read as part of a sibling, by their index among
/// the children; -1 for none (see <see cref="StructureMap{T}.MoveMisplaced"/>).
/// </summary>
internal readonly record struct MisplacedChildren(int First, int Second)
{
    /// <summary>Gets the value for a structure with no such child, which is nearly every structure.</summary>
    public static MisplacedChildren None => new(-1, -1);

    /// <summary>Gets a value indicating whether there is at least one.</summary>
    public bool Any => First >= 0 || Second >= 0;

    /// <summary>Returns whether the child at <paramref name="index"/> is one of them.</summary>
    public bool Contains(int index) => index == First || index == Second;
}

/// <summary>
/// The <c>FORM</c> and <c>TITL</c> that GEDCOM 5.5 and version 1.x of this library wrote beside the <c>FILE</c> of an
/// <c>OBJE</c>, where 5.5.1 and 7.0 put them under it. They are moved on read only: no rule declares them, so the writer
/// and the spec coverage tests never see them.
/// </summary>
/// <remarks>
/// A value moves only when nothing has to be guessed and nothing is lost: the <c>OBJE</c> has exactly one <c>FILE</c>,
/// which has no such line of its own (not even an empty one), the sibling is the only one with its tag, and the file can
/// hold all of it. <c>FORM</c> and <c>TITL</c> are judged separately. Any other sibling stays an extension.
/// </remarks>
internal static class MisplacedMedia
{
    /// <summary>Finds the <c>FORM</c> (first) and <c>TITL</c> (second) of an <c>OBJE</c> record that belong to its file.</summary>
    public static MisplacedChildren FindInRecord(GedcomStructure record, GedcomVersions versions) => Find(record, versions, withTitle: true);

    /// <summary>
    /// Finds the <c>FORM</c> of a 5.5.1 embedded link that belongs to its file. The link's <c>TITL</c> is its own, and a
    /// 7.0 link has no <c>FILE</c>.
    /// </summary>
    public static MisplacedChildren FindInLink(GedcomStructure link, GedcomVersions versions) =>
        versions == GedcomVersions.V551 ? Find(link, versions, withTitle: false) : MisplacedChildren.None;

    /// <summary>
    /// Reads the <paramref name="misplaced"/> children of <paramref name="owner"/> into <paramref name="file"/>, as its own
    /// lines are read. In 7.0 a format word becomes its media type (<see cref="MediaTypeTable.To70"/>): version 1.x wrote
    /// 5.5.1 words such as <c>jpg</c> in its 7.0 files too.
    /// </summary>
    public static void MapInto(MultimediaFile file, GedcomStructure owner, MisplacedChildren misplaced, MapContext context)
    {
        var children = owner.ChildSpan;
        if (misplaced.First >= 0)
        {
            NoteCitationMediaMaps.MapFileFormat(file, children[misplaced.First], new MapScope(context, misplaced.First, "FORM"));
            if (context.Versions == GedcomVersions.V70)
            {
                file.Format = MediaTypeTable.To70(file.Format) ?? file.Format;
            }
        }

        if (misplaced.Second >= 0 && context.Leaf(children[misplaced.Second], file, new MapScope(context, misplaced.Second, "TITL")))
        {
            file.Title = children[misplaced.Second].Value ?? "";
        }
    }

    /// <summary>
    /// Moves the misplaced lines of <paramref name="node"/>, a structure of type <paramref name="typeId"/>, under its
    /// <c>FILE</c>, and raises <see cref="GedcomDiagnosticCode.MisplacedMediaValue"/> for each. For the converter, whose raw
    /// trees are its own: an extension of the source document is then converted like the same line read from a file.
    /// A <c>FORM</c> moves when either version can hold it, as the rows and the target's rules then treat it like one that
    /// was under the file all along.
    /// </summary>
    /// <param name="node">The raw structure; it is changed.</param>
    /// <param name="typeId">Its structure type id; only an <c>OBJE</c> record or link is looked at.</param>
    /// <param name="source">The version the tree is written in.</param>
    /// <param name="path">The tags from the level-0 record to <paramref name="node"/>.</param>
    /// <param name="recordXref">The enclosing record's xref, filtered for diagnostics.</param>
    /// <param name="diagnostics">Receives the diagnostics.</param>
    public static void MoveRaw(GedcomStructure node, string typeId, GedcomVersions source, List<string> path, string? recordXref, DiagnosticBag diagnostics)
    {
        var misplaced = typeId switch
        {
            "record-OBJE" => Find(node, GedcomVersions.Both, withTitle: true),
            "OBJE" when source == GedcomVersions.V551 => Find(node, GedcomVersions.Both, withTitle: false),
            _ => MisplacedChildren.None,
        };
        if (misplaced.Any)
        {
            MoveUnderFile(node, misplaced, path, recordXref, diagnostics);
        }
    }

    // Apart from MoveRaw, which runs for every structure of a conversion: the lambda below captures, and a captured local
    // of MoveRaw would allocate on every call.
    private static void MoveUnderFile(GedcomStructure node, MisplacedChildren misplaced, List<string> path, string? recordXref, DiagnosticBag diagnostics)
    {
        var children = node.Children;
        var file = children.Find(static c => c.Tag == "FILE")!;
        var moved = children.Where((_, i) => misplaced.Contains(i)).ToArray();
        foreach (var child in moved)
        {
            children.Remove(child);
            file.Children.Add(child);
            diagnostics.Add(GedcomDiagnosticCode.MisplacedMediaValue, child.SourceLine, recordXref, string.Join('.', path) + "." + child.Tag, child.Tag);
        }
    }

    // holders: the versions of which one must be able to hold a FORM's substructures. A FORM that moves has at most one
    // MEDI or TYPE, so Both accepts exactly what either version does.
    // One pass over the children, without allocating: an ordinary OBJE pays only for comparing its few tags.
    private static MisplacedChildren Find(GedcomStructure owner, GedcomVersions holders, bool withTitle)
    {
        var children = owner.ChildSpan;
        GedcomStructure? file = null;
        var (form, forms, title, titles) = (-1, 0, -1, 0);
        for (var i = 0; i < children.Length; i++)
        {
            switch (children[i].Tag)
            {
                case "FILE" when file is not null:
                    return MisplacedChildren.None;
                case "FILE":
                    file = children[i];
                    break;
                case "FORM":
                    form = i;
                    forms++;
                    break;
                case "TITL" when withTitle:
                    title = i;
                    titles++;
                    break;
            }
        }

        // A FILE with a pointer or an xref is itself kept as an extension, so there is no file to fill.
        if (file is null || (forms != 1 && titles != 1) || file.ValueIsPointer || file.Xref is not null)
        {
            return MisplacedChildren.None;
        }

        return new MisplacedChildren(
            forms == 1 && Lacks(file, "FORM") && IsText(children[form]) && NoteCitationMediaMaps.FileHoldsFormat(children[form], holders) ? form : -1,
            titles == 1 && Lacks(file, "TITL") && IsText(children[title]) && children[title].ChildCount == 0 ? title : -1);
    }

    private static bool IsText(GedcomStructure child) => !child.ValueIsPointer && child.Xref is null;

    private static bool Lacks(GedcomStructure file, string tag)
    {
        foreach (var child in file.ChildSpan)
        {
            if (string.Equals(child.Tag, tag, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
