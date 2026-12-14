using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Conversion;

/// <summary>
/// The conversion rows of notes, sources, media and void pointers: the 5.5.1 <c>NOTE</c> record and pointer and the
/// 7.0 <c>SNOTE</c> record and pointer (Ruling 15), the inline 5.5.1 citation and the embedded 5.5.1 <c>OBJE</c>, which
/// become new records and pointers (Rulings 6, 7 and 8), the 7.0 inline <c>NOTE</c> with citations, which becomes a
/// 5.5.1 <c>NOTE</c> record and a pointer, and the 7.0 <c>@VOID@</c> pointer, which 5.5.1 cannot write
/// (Ruling 16). Downgrade does not re-inline sources or media.
/// </summary>
internal static class NoteSourceMediaRows
{
    private const string VoidPointer = "@VOID@";

    /// <summary>
    /// The shared note record between the versions: the 5.5.1 <c>NOTE</c> record becomes the 7.0 <c>SNOTE</c> record and
    /// back, reported with <see cref="GedcomDiagnosticCode.TagRenamed"/>. Its 7.0-only <c>MIME</c>, <c>LANG</c> and
    /// <c>TRAN</c> are left to the <see cref="LossSweep"/>.
    /// </summary>
    public static void RenameNote(ConversionScope scope, GedcomStructure node)
    {
        node.Tag = scope.Target == GedcomSpecVersion.Gedcom70 ? "SNOTE" : "NOTE";
        scope.Report(GedcomDiagnosticCode.TagRenamed, ConversionAction.Transformed);
    }

    /// <summary>
    /// 5.5.1 <c>NOTE</c> to 7.0: a pointer becomes an <c>SNOTE</c> pointer where 7.0 has one under the parent, reported
    /// with <see cref="GedcomDiagnosticCode.TagRenamed"/>. An inline note stays a <c>NOTE</c>.
    /// </summary>
    public static void NotePointerToShared(ConversionScope scope, GedcomStructure node)
    {
        if (node.ValueIsPointer && TargetHasPointer(scope, "SNOTE"))
        {
            node.Tag = "SNOTE";
            scope.Report(GedcomDiagnosticCode.TagRenamed, ConversionAction.Transformed);
        }
    }

    /// <summary>
    /// 7.0 <c>SNOTE</c> pointer to 5.5.1: it becomes a <c>NOTE</c> pointer where 5.5.1 has one under the parent, reported
    /// with <see cref="GedcomDiagnosticCode.TagRenamed"/>. Elsewhere (the header, whose 5.5.1 <c>NOTE</c> is text only) it
    /// is left to the <see cref="LossSweep"/>, which reports it once.
    /// </summary>
    public static void SharedPointerToNote(ConversionScope scope, GedcomStructure node)
    {
        if (TargetHasPointer(scope, "NOTE"))
        {
            node.Tag = "NOTE";
            scope.Report(GedcomDiagnosticCode.TagRenamed, ConversionAction.Transformed);
        }
    }

    /// <summary>
    /// An inline 5.5.1 citation (a <c>SOUR</c> whose payload is not a pointer) to 7.0 (Ruling 6): a new
    /// <c>@S&lt;n&gt;@ SOUR</c> record takes the description as its <c>TITL</c> and the citation's <c>TEXT</c>s as one
    /// <c>TEXT</c> (joined with a newline), and the citation points to it, keeping its other substructures. Reported with
    /// <see cref="GedcomDiagnosticCode.RecordCreated"/> at the new record. A citation under a restriction stays inline,
    /// since a 7.0 SOUR record has no <c>RESN</c> (see <see cref="CanLift"/>). Runs children first, so a nested embedded
    /// <c>OBJE</c> is already a pointer.
    /// </summary>
    public static void InlineSourceToRecord(ConversionScope scope, GedcomStructure node)
    {
        if (node.ValueIsPointer || !TargetHasPointer(scope, "SOUR") || !CanLift(scope, "record-SOUR", out var restriction))
        {
            return;
        }

        var record = new GedcomStructure { Tag = "SOUR", Xref = scope.NewXref('S') };
        AddRestriction(record, restriction);
        if (!string.IsNullOrEmpty(node.Value))
        {
            record.Children.Add(new GedcomStructure { Tag = "TITL", Value = node.Value });
        }

        var texts = node.Children.FindAll(static c => c.Tag == "TEXT");
        if (texts.Count > 0)
        {
            node.Children.RemoveAll(static c => c.Tag == "TEXT");
            record.Children.Add(JoinTexts(texts));
        }

        PointTo(scope, node, record);
    }

    /// <summary>
    /// A 7.0 inline <c>NOTE</c> to 5.5.1 when it holds content 5.5.1 allows only on a <c>NOTE</c> record (its citations,
    /// <c>SOUR</c>): a new <c>@N&lt;n&gt;@ NOTE</c> record takes the text and every substructure, and the note points to
    /// it. Reported with <see cref="GedcomDiagnosticCode.RecordCreated"/> at the new record; what the record cannot hold
    /// either (<c>MIME</c>, <c>LANG</c>, <c>TRAN</c>) is left to the <see cref="LossSweep"/>, which reports it there. A
    /// note with text only stays inline, and so does one where 5.5.1 has no note pointer (the header) or one under a
    /// restriction (a 5.5.1 NOTE record has no <c>RESN</c>; see <see cref="CanLift"/>). Runs children first, so a
    /// <c>@VOID@</c> citation is already gone.
    /// </summary>
    public static void InlineNoteToRecord(ConversionScope scope, GedcomStructure node)
    {
        if (node.ValueIsPointer
            || !node.Children.Exists(OnlyOnNoteRecord)
            || !TargetHasPointer(scope, "NOTE")
            || !CanLift(scope, "g551-record-NOTE", out var restriction))
        {
            return;
        }

        var record = new GedcomStructure { Tag = "NOTE", Xref = scope.NewXref('N'), Value = node.Value };
        AddRestriction(record, restriction);
        record.Children.AddRange(node.Children);
        node.Children.Clear();
        PointTo(scope, node, record);
    }

    /// <summary>
    /// An embedded 5.5.1 <c>OBJE</c> (no pointer payload) to 7.0 (Ruling 7): a new <c>@O&lt;n&gt;@ OBJE</c> record takes
    /// its <c>FILE</c>s with their substructures, the link's <c>TITL</c> becomes the <c>TITL</c> of each file that has
    /// none, and the link points to the record. Reported with <see cref="GedcomDiagnosticCode.RecordCreated"/> at the new
    /// record. A <c>TITL</c> that no file takes (a link with no <c>FILE</c>, or one whose every file has a title) stays on
    /// the link, which 7.0 also gives a <c>TITL</c>. A <c>NOTE</c> of the link, from GEDCOM 5.5, moves to the record, as a
    /// 7.0 link has none. The nearest restriction above the link is copied onto the record as its <c>RESN</c> (see
    /// <see cref="CanLift"/>).
    /// </summary>
    public static void EmbeddedMediaToRecord(ConversionScope scope, GedcomStructure node)
    {
        if (node.ValueIsPointer || !TargetHasPointer(scope, "OBJE") || !CanLift(scope, "record-OBJE", out var restriction))
        {
            return;
        }

        var record = new GedcomStructure { Tag = "OBJE", Xref = scope.NewXref('O') };
        AddRestriction(record, restriction);
        var files = node.Children.FindAll(static c => c.Tag == "FILE");
        if (files.Count > 0)
        {
            node.Children.RemoveAll(static c => c.Tag == "FILE");

            // A TITL with substructures stays on the link (7.0 has one there), so nothing under it is lost.
            var title = node.Children.Find(static c => c.Tag == "TITL" && c.ChildCount == 0);
            var taken = false;
            foreach (var file in files)
            {
                if (title is not null && !file.Children.Exists(static c => c.Tag == "TITL"))
                {
                    file.Children.Add(new GedcomStructure { Tag = "TITL", Value = title.Value });
                    taken = true;
                }

                record.Children.Add(file);
            }

            // A title no file took stays on the link likewise.
            if (title is not null && taken)
            {
                node.Children.Remove(title);
            }
        }

        MoveNotes(scope, node, record);
        PointTo(scope, node, record);
    }

    /// <summary>
    /// A 5.5.1 file reference to the 7.0 URL of <see cref="FilePathConversion.To70"/>, reported with
    /// <see cref="GedcomDiagnosticCode.ValueRewritten"/> when that differs.
    /// </summary>
    public static void FileTo70(ConversionScope scope, GedcomStructure node) => RewriteFile(scope, node, FilePathConversion.To70(node.Value ?? ""));

    /// <summary>
    /// The 7.0 URL of a local file to the 5.5.1 path of <see cref="FilePathConversion.To551"/>, reported with
    /// <see cref="GedcomDiagnosticCode.ValueRewritten"/> when that differs.
    /// </summary>
    public static void FileTo551(ConversionScope scope, GedcomStructure node) => RewriteFile(scope, node, FilePathConversion.To551(node.Value ?? ""));

    private static void RewriteFile(ConversionScope scope, GedcomStructure node, string value)
    {
        if (!string.Equals(node.Value ?? "", value, StringComparison.Ordinal))
        {
            node.Value = value;
            scope.Report(GedcomDiagnosticCode.ValueRewritten, ConversionAction.Transformed);
        }
    }

    /// <summary>
    /// A 7.0 <c>@VOID@</c> pointer to 5.5.1 (Ruling 16): dropped with its substructures and reported with
    /// <see cref="GedcomDiagnosticCode.VoidPointerDropped"/>, whatever the <see cref="DowngradeStrategy"/>. Runs before
    /// the children, so nothing under the pointer is converted or reported.
    /// </summary>
    public static void DropVoidPointer(ConversionScope scope, GedcomStructure node)
    {
        if (node.ValueIsPointer && node.Value == VoidPointer)
        {
            scope.Report(GedcomDiagnosticCode.VoidPointerDropped, ConversionAction.Dropped);
            scope.Remove();
        }
    }

    /// <summary>Returns every 7.0 structure type id whose payload is a pointer, where 7.0 allows <c>@VOID@</c>.</summary>
    public static string[] VoidPointerTypeIds()
    {
        var typeIds = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var map in MappingRegistry.Maps)
        {
            foreach (var rule in map.Rules)
            {
                if (rule.Pointer == PointerShape.Required && (rule.Versions & GedcomVersions.V70) != 0)
                {
                    typeIds.Add(rule.TypeId);
                }
            }
        }

        return [.. typeIds];
    }

    private static void MoveNotes(ConversionScope scope, GedcomStructure link, GedcomStructure record)
    {
        var notes = link.Children.FindAll(static c => c.Tag == "NOTE");
        if (notes.Count == 0)
        {
            return;
        }

        link.Children.RemoveAll(static c => c.Tag == "NOTE");
        foreach (var note in notes)
        {
            if (note.ValueIsPointer)
            {
                scope.ReportChild(note, GedcomDiagnosticCode.TagRenamed, ConversionAction.Transformed);
                note.Tag = "SNOTE";
            }

            record.Children.Add(note);
        }
    }

    // Whether the target version's rules have a pointer-carrying tag under the parent. The parent's type id is mostly the
    // source's: a record whose type id differs between the versions (the 5.5.1 NOTE record and the 7.0 SNOTE record) is
    // looked up under the other version's id, its rule's PairedTypeId. Any other parent whose id differs between the
    // versions has no note, citation or media link in the target: the 5.5.1 name ROMN and FONE (g551-ROMN, g551-FONE)
    // carry NOTE and SOUR, but the 7.0 NAME-TRAN they become holds neither (nor does PLAC-TRAN). Such a structure is a
    // genuine loss: it is not converted (no record is created for a citation that is then dropped) and the LossSweep
    // reports it once, whether or not a later row renames the parent to TRAN.
    private static bool TargetHasPointer(ConversionScope scope, string tag)
    {
        var versions = TargetVersions(scope);
        var parentTypeId = TargetRecordTypeId(scope.ParentTypeId, versions) ?? scope.ParentTypeId;
        return MappingRegistry.Covers(parentTypeId, tag, versions, out var rule)
            && rule.Pointer is PointerShape.Required or PointerShape.Optional or PointerShape.PointerOrEmpty;
    }

    private static GedcomVersions TargetVersions(ConversionScope scope) =>
        scope.Target == GedcomSpecVersion.Gedcom70 ? GedcomVersions.V70 : GedcomVersions.V551;

    // The target version's type id of a level-0 record type, or null when that is the same one (or not a record type).
    private static string? TargetRecordTypeId(string typeId, GedcomVersions target)
    {
        if (MappingRegistry.TryGetMap("", out var documentMap))
        {
            foreach (var rule in documentMap.Rules)
            {
                if (rule.TypeId == typeId)
                {
                    return (rule.Versions & target) == 0 ? rule.PairedTypeId : null;
                }
            }
        }

        return null;
    }

    // Content a row lifts into a new record must not leave a restriction behind: a RESN on the structure's record, or on
    // any ancestor within it, covers it. The nearest one is copied onto the new record when the target's record type has
    // RESN, in the target's spelling whether or not the walk has converted it yet; otherwise the row does not lift, and
    // the structure stays inline under its restriction for the loss sweep to report what the target cannot hold. True
    // when the row may lift, with the RESN to add (null when there is no restriction): the items 7.0 has, or a _RESN when
    // it has none of them.
    private static bool CanLift(ConversionScope scope, string recordTypeId, out GedcomStructure? restriction)
    {
        restriction = null;
        var nearest = scope.NearestRestriction();
        if (nearest is null)
        {
            return true;
        }

        if (!MappingRegistry.Covers(recordTypeId, "RESN", TargetVersions(scope), out _))
        {
            return false;
        }

        var (known, unknown) = scope.Target == GedcomSpecVersion.Gedcom70 ? EnumRows.RestrictionParts70(nearest) : (Restriction551(nearest), null);
        if ((known ?? unknown) is not { } value)
        {
            return false;
        }

        restriction = new GedcomStructure { Tag = known is null ? EnumRows.KeptRestriction : "RESN", Value = value };
        return true;
    }

    // 5.5.1 holds one restriction word: a single known word in lower case, else none (the row then does not lift). No
    // record a row creates in 5.5.1 has RESN today (the NOTE record has none), so this serves a later row only.
    private static string? Restriction551(string value) =>
        value.Contains(',', StringComparison.Ordinal) ? null : EnumSpellingTable.Find(EnumSpellingTable.Restrictions, value.Trim());

    private static void AddRestriction(GedcomStructure record, GedcomStructure? restriction)
    {
        if (restriction is not null)
        {
            record.Children.Add(restriction);
        }
    }

    // A substructure the 5.5.1 NOTE record holds and the 5.5.1 inline NOTE does not.
    private static bool OnlyOnNoteRecord(GedcomStructure child) =>
        MappingRegistry.Covers("g551-record-NOTE", child.Tag, GedcomVersions.V551, out _)
        && !MappingRegistry.Covers("NOTE", child.Tag, GedcomVersions.V551, out _);

    private static GedcomStructure JoinTexts(List<GedcomStructure> texts)
    {
        if (texts.Count == 1)
        {
            return texts[0];
        }

        var joined = new GedcomStructure { Tag = "TEXT", Value = string.Join('\n', texts.Select(static t => t.Value ?? "")) };
        foreach (var text in texts)
        {
            joined.Children.AddRange(text.Children);
        }

        return joined;
    }

    private static void PointTo(ConversionScope scope, GedcomStructure node, GedcomStructure record)
    {
        node.Value = record.Xref;
        node.ValueIsPointer = true;
        scope.AddRecord(record);
        scope.ReportRecord(record, GedcomDiagnosticCode.RecordCreated, ConversionAction.Transformed);
    }
}
