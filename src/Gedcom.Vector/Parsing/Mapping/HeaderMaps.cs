using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>The substructures of the 5.5.1 <c>CHAR</c> while it is read.</summary>
internal sealed class CharParts
{
    /// <summary>Gets or sets the <c>VERS</c> payload.</summary>
    public string? Version { get; set; }
}

/// <summary>The substructures of the header <c>PLAC</c> while it is read.</summary>
internal sealed class HeaderPlaceParts
{
    /// <summary>Gets or sets the <c>FORM</c> payload.</summary>
    public string? Form { get; set; }
}

/// <summary>The substructures of the 7.0 <c>SCHMA</c> while it is read.</summary>
internal sealed class SchemaParts
{
    /// <summary>Gets the tag definitions, in file order.</summary>
    public List<SchemaTag> Tags { get; } = [];
}

/// <summary>The maps of the header (<c>HEAD</c>) with its source system, and of the 5.5.1 submission record.</summary>
internal static class HeaderMaps
{
    // Maps are declared after the maps their delegates name, so each field is set before a delegate reads it.

    // GEDC stands in for a header whose model has none (Ruling 7): one per version, never written to.
    private static readonly GedcomFormat MissingFormat70 = new();

    private static readonly GedcomFormat MissingFormat551 = new() { Form = new GedcomForm { Name = "LINEAGE-LINKED" } };

    /// <summary>The children of <c>HEAD.SOUR.CORP</c>: address and contact details.</summary>
    internal static readonly StructureMap<Corporation> CorporationMap = new StructureMap<Corporation>("CORP")
        .AddAddressAndContact();

    /// <summary>The children of <c>HEAD.SOUR.DATA</c>: its exact <c>DATE</c> and <c>COPR</c>.</summary>
    internal static readonly StructureMap<HeaderSourceData> SourceDataMap = new StructureMap<HeaderSourceData>("HEAD-SOUR-DATA")
        .Add("DATE", "DATE-exact", GedcomVersions.Both, static (data, child, scope) => data.Date = CommonMaps.MapDate(child, data, scope), single: true,
            write: static (data, scope) => CommonMaps.WriteDate(scope, data.Date, GedcomVersions.Both, 0))
        .AddText("COPR", "COPR", GedcomVersions.Both, static data => data.Copyright, static (data, value) => data.Copyright = value);

    /// <summary>The children of <c>HEAD.SOUR</c>.</summary>
    internal static readonly StructureMap<HeaderSource> SourceMap = new StructureMap<HeaderSource>("HEAD-SOUR")
        .AddText("VERS", "VERS", GedcomVersions.Both, static source => source.Version, static (source, value) => source.Version = value)
        .AddText("NAME", "NAME", GedcomVersions.Both, static source => source.Name, static (source, value) => source.Name = value)
        .Add("CORP", "CORP", GedcomVersions.Both, static (source, child, scope) =>
            source.Corporation = scope.Context.Element(child, scope, new Corporation { Name = child.Value }, CorporationMap), single: true,
            write: static (source, scope) => scope.Element(source.Corporation, source.Corporation?.Name, CorporationMap))
        .Add("DATA", "HEAD-SOUR-DATA", GedcomVersions.Both, static (source, child, scope) =>
            source.Data = scope.Context.Element(child, scope, new HeaderSourceData { Name = child.Value }, SourceDataMap), single: true,
            write: static (source, scope) => scope.Element(source.Data, source.Data?.Name, SourceDataMap));

    /// <summary>The children of the 5.5.1 <c>GEDC.FORM</c>: none, so any child is an extension of the form.</summary>
    internal static readonly StructureMap<GedcomForm> FormMap = new StructureMap<GedcomForm>("g551-GEDC-FORM");

    /// <summary>
    /// The children of <c>GEDC</c>: <c>VERS</c> and the 5.5.1 <c>FORM</c>. <c>VERS</c> is always written: the model's
    /// version when it names the version written, else that version's canonical one (Ruling 7, 4001).
    /// </summary>
    internal static readonly StructureMap<GedcomFormat> FormatMap = new StructureMap<GedcomFormat>("GEDC")
        .Add("VERS", "GEDC-VERS", GedcomVersions.Both, static (format, child, scope) =>
        {
            if (scope.Context.Leaf(child, format, scope))
            {
                format.Version = child.Value ?? "";
            }
        }, single: true, write: WriteFormatVersion)
        .Add("FORM", "g551-GEDC-FORM", GedcomVersions.V551, static (format, child, scope) =>
            format.Form = scope.Context.Element(child, scope, new GedcomForm { Name = child.Value }, FormMap), single: true,
            write: static (format, scope) =>
            {
                scope.Element(format.Form, format.Form?.Name, FormMap);
                if (ReferenceEquals(format, MissingFormat551))
                {
                    scope.Report(GedcomDiagnosticCode.HeaderValueRewritten);
                }
            });

    /// <summary>The substructures of the 5.5.1 <c>CHAR</c>: <c>VERS</c>, written by the <c>CHAR</c> rule.</summary>
    internal static readonly StructureMap<CharParts> CharMap = new StructureMap<CharParts>("g551-CHAR")
        .AddPart("VERS", "g551-CHAR-VERS", GedcomVersions.V551, static (parts, child, _) => parts.Version = child.Value ?? "", single: true);

    /// <summary>The substructures of the header <c>PLAC</c>: <c>FORM</c>, written by the <c>PLAC</c> rule.</summary>
    internal static readonly StructureMap<HeaderPlaceParts> PlaceMap = new StructureMap<HeaderPlaceParts>("HEAD-PLAC")
        .AddPart("FORM", "HEAD-PLAC-FORM", GedcomVersions.Both, static (parts, child, _) => parts.Form = child.Value ?? "", single: true);

    /// <summary>The substructures of the 7.0 <c>SCHMA</c>: its <c>TAG</c> definitions, written by the <c>SCHMA</c> rule.</summary>
    internal static readonly StructureMap<SchemaParts> SchemaMap = new StructureMap<SchemaParts>("SCHMA")
        .AddPart("TAG", "TAG", GedcomVersions.V70, static (parts, child, _) =>
        {
            if (SchemaTagParser.TryParse(child.Value, out var tag, out var uri))
            {
                parts.Tags.Add(new SchemaTag(tag, uri));
            }
        });

    /// <summary>
    /// The children of <c>HEAD</c>. <c>GEDC</c> is written first, at once, so it opens the header whatever its source
    /// position was; the scalars follow, then the elements in source order.
    /// </summary>
    internal static readonly StructureMap<Header> HeaderMap = new StructureMap<Header>("HEAD")
        .Add("GEDC", "GEDC", GedcomVersions.Both, static (header, child, scope) =>
            header.Format = scope.Context.Element(child, scope, new GedcomFormat(), FormatMap), single: true, pointer: PointerShape.Empty,
            write: static (header, scope) =>
            {
                var format = header.Format ?? (scope.Version == GedcomSpecVersion.Gedcom70 ? MissingFormat70 : MissingFormat551);
                scope.Context.WriteElement(format, scope.Tag, scope.TypeId, FormatMap, scope.Level);
            })
        .Add("SCHMA", "SCHMA", GedcomVersions.V70, MapSchema, single: true, pointer: PointerShape.Empty, write: WriteSchema)
        .Add("SOUR", "HEAD-SOUR", GedcomVersions.Both, static (header, child, scope) =>
            header.SourceSystem = scope.Context.Element(child, scope, new HeaderSource { Id = child.Value }, SourceMap), single: true,
            write: static (header, scope) => scope.Element(header.SourceSystem, header.SourceSystem?.Id, SourceMap))
        .AddText("DEST", "DEST", GedcomVersions.Both, static header => header.Destination, static (header, value) => header.Destination = value)
        .Add("DATE", "HEAD-DATE", GedcomVersions.Both, static (header, child, scope) =>
            header.TransmissionDate = CommonMaps.MapDate(child, header, scope), single: true,
            write: static (header, scope) => CommonMaps.WriteDate(scope, header.TransmissionDate, GedcomVersions.Both, 0))
        .Add("SUBM", "SUBM", GedcomVersions.Both, static (header, child, scope) =>
        {
            if (scope.Context.Leaf(child, header, scope))
            {
                scope.Context.Pointer(child, scope);
                header.SubmitterXref = child.Value;
            }
        }, single: true, pointer: PointerShape.Required, target: RecordKind.Submitter,
            write: static (header, scope) => scope.Pointer(header.SubmitterXref))
        .Add("SUBN", "g551-HEAD-SUBN", GedcomVersions.V551, static (header, child, scope) =>
        {
            if (scope.Context.Leaf(child, header, scope))
            {
                scope.Context.Pointer(child, scope);
                header.SubmissionXref = child.Value;
            }
        }, single: true, pointer: PointerShape.Required, target: RecordKind.Submission,
            write: static (header, scope) => scope.Pointer(header.SubmissionXref))
        .AddText("FILE", "g551-HEAD-FILE", GedcomVersions.V551, static header => header.FileName, static (header, value) => header.FileName = value)
        .AddText("COPR", "COPR", GedcomVersions.Both, static header => header.Copyright, static (header, value) => header.Copyright = value)
        .Add("CHAR", "g551-CHAR", GedcomVersions.V551, MapChar, single: true, write: WriteCharacterSet)
        .AddText("LANG", "HEAD-LANG", GedcomVersions.Both, static header => header.Language, static (header, value) => header.Language = value)
        .Add("PLAC", "HEAD-PLAC", GedcomVersions.Both, MapPlace, single: true, pointer: PointerShape.Empty,
            write: static (header, scope) =>
            {
                if (header.PlaceForm is { } form)
                {
                    scope.Line("").Leaf("FORM", form);
                }
            })
        .Add("NOTE", "NOTE", GedcomVersions.V70, MapNote, single: true,
            write: static (header, scope) =>
            {
                if (header.Note is { IsShared: false } note)
                {
                    scope.Element(note, note.Text, NoteCitationMediaMaps.NoteMap);
                }
            })
        .Add("SNOTE", "SNOTE", GedcomVersions.V70, MapNote, single: true, pointer: PointerShape.Required, target: RecordKind.SharedNote,
            write: static (header, scope) =>
            {
                if (header.Note is { IsShared: true } note)
                {
                    scope.Element(note, note.SharedNoteXref, NoteCitationMediaMaps.NoteMap, isPointer: true);
                }
            },
            writtenInOtherVersionAs: "NOTE")
        .Add("NOTE", "NOTE", GedcomVersions.V551, MapNote, single: true,
            write: static (header, scope) =>
            {
                // The 5.5.1 header note is text only: a shared note pointer has no place in it.
                if (header.Note is { IsShared: true })
                {
                    scope.Report(GedcomDiagnosticCode.NotWrittenInVersion);
                }
                else if (header.Note is { } note)
                {
                    scope.Element(note, note.Text, NoteCitationMediaMaps.NoteMap);
                }
            },
            writtenInOtherVersionAs: "SNOTE");

    /// <summary>The children of the 5.5.1 <c>SUBN</c> record.</summary>
    internal static readonly StructureMap<SubmissionRecord> SubmissionMap = new StructureMap<SubmissionRecord>("g551-record-SUBN")
        .Add("SUBM", "SUBM", GedcomVersions.V551, static (submission, child, scope) =>
        {
            if (scope.Context.Leaf(child, submission, scope))
            {
                scope.Context.Pointer(child, scope);
                submission.SubmitterXref = child.Value;
            }
        }, single: true, pointer: PointerShape.Required, target: RecordKind.Submitter,
            write: static (submission, scope) => scope.Pointer(submission.SubmitterXref))
        .AddText("FAMF", "g551-FAMF", GedcomVersions.V551, static submission => submission.FamilyFileName, static (submission, value) => submission.FamilyFileName = value)
        .AddText("TEMP", "TEMP", GedcomVersions.V551, static submission => submission.TempleCode, static (submission, value) => submission.TempleCode = value)
        .Add("ANCE", "g551-ANCE", GedcomVersions.V551, static (submission, child, scope) =>
            submission.AncestorGenerations = CommonMaps.ReadInteger(child, submission, scope), single: true,
            write: static (submission, scope) => scope.Integer(submission.AncestorGenerations))
        .Add("DESC", "g551-DESC", GedcomVersions.V551, static (submission, child, scope) =>
            submission.DescendantGenerations = CommonMaps.ReadInteger(child, submission, scope), single: true,
            write: static (submission, scope) => scope.Integer(submission.DescendantGenerations))
        .AddText("ORDI", "g551-ORDI", GedcomVersions.V551, static submission => submission.OrdinanceProcessFlag, static (submission, value) => submission.OrdinanceProcessFlag = value)
        .AddRecordRules("g551-record-SUBN");

    // The version line names the version written: the model's own when it does (7.* for 7.0, exactly 5.5.1 for 5.5.1),
    // else the canonical one, reported with 4001 (Ruling 7).
    private static void WriteFormatVersion(GedcomFormat format, WriteScope scope)
    {
        var is70 = scope.Version == GedcomSpecVersion.Gedcom70;
        var version = format.Version;
        var keep = version is not null && (is70 ? version.StartsWith("7.", StringComparison.Ordinal) : version == "5.5.1");
        scope.Text(keep ? version : is70 ? "7.0" : "5.5.1");
        if (!keep)
        {
            scope.Report(GedcomDiagnosticCode.HeaderValueRewritten);
        }
    }

    // The 5.5.1 CHAR names the encoding the output has, so it is always written; its VERS only when CHAR is unchanged
    // (Ruling 7, 4001).
    private static void WriteCharacterSet(Header header, WriteScope scope)
    {
        if (scope.IsProbe && header.CharacterSet is null && header.CharacterSetVersion is null)
        {
            return;
        }

        var name = scope.Context.Options.Encoding == GedcomOutputEncoding.Utf16 ? "UNICODE" : "UTF-8";
        var line = scope.Line(name);
        if (string.Equals(header.CharacterSet, name, StringComparison.Ordinal))
        {
            line.Leaf("VERS", header.CharacterSetVersion);
        }
        else
        {
            scope.Report(GedcomDiagnosticCode.HeaderValueRewritten);
        }
    }

    // The schema entries in order, then one TAG per extension tag the document uses with a known URI that the schema
    // lacks (Ruling P2): the first URI seen wins.
    private static void WriteSchema(Header header, WriteScope scope)
    {
        var declared = header.SchemaOrNull;
        for (var i = 0; i < declared?.Count; i++)
        {
            scope.Context.Entry(declared, i, header, nameof(header.Schema));
        }

        var uris = scope.Context.ExtensionUris;
        var any = declared is { Count: > 0 };
        for (var i = 0; !any && i < uris.Count; i++)
        {
            any = !IsDeclared(declared, uris[i].Key);
        }

        if (!any)
        {
            return;
        }

        var line = scope.Line("");
        if (!line.IsWritten)
        {
            return;
        }

        if (declared is not null)
        {
            foreach (var tag in declared)
            {
                line.Leaf("TAG", tag.Tag + " " + tag.Uri);
            }
        }

        foreach (var uri in uris)
        {
            if (!IsDeclared(declared, uri.Key))
            {
                line.Leaf("TAG", uri.Key + " " + uri.Value);
            }
        }
    }

    private static bool IsDeclared(List<SchemaTag>? declared, string tag)
    {
        if (declared is not null)
        {
            foreach (var entry in declared)
            {
                if (string.Equals(entry.Tag, tag, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void MapChar(Header header, GedcomStructure child, MapScope scope)
    {
        if (scope.Context.Scalar(child, header, scope, CharMap, out var parts))
        {
            header.CharacterSet = child.Value ?? "";
            header.CharacterSetVersion = parts?.Version;
        }
    }

    private static void MapPlace(Header header, GedcomStructure child, MapScope scope)
    {
        if (scope.Context.Scalar(child, header, scope, PlaceMap, out var parts))
        {
            header.PlaceForm = parts?.Form;
        }
    }

    // Mapped only when every child is a well-formed TAG leaf; otherwise the whole SCHMA is kept (Ruling 3). The
    // container holds no payload (GEDC, PLAC and SCHMA): the rule's Empty shape keeps one that has text whole.
    private static void MapSchema(Header header, GedcomStructure child, MapScope scope)
    {
        foreach (var entry in child.ChildSpan)
        {
            if (entry.Tag == "TAG" && !SchemaTagParser.TryParse(entry.Value, out _, out _))
            {
                scope.Context.KeepExtension(child, header, scope.Index);
                scope.Context.Report(GedcomDiagnosticCode.UnexpectedSubstructure, child);
                return;
            }
        }

        if (scope.Context.Scalar(child, header, scope, SchemaMap, out var parts) && parts is not null)
        {
            header.Schema.AddRange(parts.Tags);
        }
    }

    // The 7.0 NOTE, the 7.0 SNOTE and the 5.5.1 NOTE share the header's one note slot.
    private static void MapNote(Header header, GedcomStructure child, MapScope scope)
    {
        if (header.Note is not null)
        {
            scope.Context.KeepExtension(child, header, scope.Index);
            scope.Context.Report(GedcomDiagnosticCode.CardinalityExceeded, child);
            return;
        }

        header.Note = NoteCitationMediaMaps.MapNote(child, scope);
    }
}
