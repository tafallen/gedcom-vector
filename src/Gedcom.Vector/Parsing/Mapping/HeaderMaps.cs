using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>The substructures of <c>GEDC</c> while it is read.</summary>
internal sealed class GedcParts
{
    /// <summary>Gets or sets the <c>VERS</c> payload.</summary>
    public string? Version { get; set; }

    /// <summary>Gets or sets the 5.5.1 <c>FORM</c> payload.</summary>
    public string? Form { get; set; }
}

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

    /// <summary>The children of <c>HEAD.SOUR.CORP</c>: address and contact details.</summary>
    internal static readonly StructureMap<Corporation> CorporationMap = new StructureMap<Corporation>("CORP")
        .AddAddressAndContact();

    /// <summary>The children of <c>HEAD.SOUR.DATA</c>: its exact <c>DATE</c> and <c>COPR</c>.</summary>
    internal static readonly StructureMap<HeaderSourceData> SourceDataMap = new StructureMap<HeaderSourceData>("HEAD-SOUR-DATA")
        .Add("DATE", "DATE-exact", GedcomVersions.Both, static (data, child, scope) => data.Date = CommonMaps.MapDate(child, data, scope), single: true)
        .Add("COPR", "COPR", GedcomVersions.Both, static (data, child, scope) =>
        {
            if (scope.Context.Leaf(child, data, scope, []))
            {
                data.Copyright = child.Value;
            }
        }, single: true);

    /// <summary>The children of <c>HEAD.SOUR</c>.</summary>
    internal static readonly StructureMap<HeaderSource> SourceMap = new StructureMap<HeaderSource>("HEAD-SOUR")
        .Add("VERS", "VERS", GedcomVersions.Both, static (source, child, scope) =>
        {
            if (scope.Context.Leaf(child, source, scope, []))
            {
                source.Version = child.Value;
            }
        }, single: true)
        .Add("NAME", "NAME", GedcomVersions.Both, static (source, child, scope) =>
        {
            if (scope.Context.Leaf(child, source, scope, []))
            {
                source.Name = child.Value;
            }
        }, single: true)
        .Add("CORP", "CORP", GedcomVersions.Both, static (source, child, scope) =>
            source.Corporation = scope.Context.Element(child, scope, new Corporation { Name = child.Value }, CorporationMap), single: true)
        .Add("DATA", "HEAD-SOUR-DATA", GedcomVersions.Both, static (source, child, scope) =>
            source.Data = scope.Context.Element(child, scope, new HeaderSourceData { Name = child.Value }, SourceDataMap), single: true);

    /// <summary>The substructures of <c>GEDC</c>: <c>VERS</c> and the 5.5.1 <c>FORM</c>.</summary>
    internal static readonly StructureMap<GedcParts> GedcMap = new StructureMap<GedcParts>("GEDC")
        .Add("VERS", "GEDC-VERS", GedcomVersions.Both, static (parts, child, _) => parts.Version = child.Value, single: true)
        .Add("FORM", "g551-GEDC-FORM", GedcomVersions.V551, static (parts, child, _) => parts.Form = child.Value, single: true);

    /// <summary>The substructures of the 5.5.1 <c>CHAR</c>: <c>VERS</c>.</summary>
    internal static readonly StructureMap<CharParts> CharMap = new StructureMap<CharParts>("g551-CHAR")
        .Add("VERS", "g551-CHAR-VERS", GedcomVersions.V551, static (parts, child, _) => parts.Version = child.Value, single: true);

    /// <summary>The substructures of the header <c>PLAC</c>: <c>FORM</c>.</summary>
    internal static readonly StructureMap<HeaderPlaceParts> PlaceMap = new StructureMap<HeaderPlaceParts>("HEAD-PLAC")
        .Add("FORM", "HEAD-PLAC-FORM", GedcomVersions.Both, static (parts, child, _) => parts.Form = child.Value, single: true);

    /// <summary>The substructures of the 7.0 <c>SCHMA</c>: its <c>TAG</c> definitions.</summary>
    internal static readonly StructureMap<SchemaParts> SchemaMap = new StructureMap<SchemaParts>("SCHMA")
        .Add("TAG", "TAG", GedcomVersions.V70, static (parts, child, _) =>
        {
            if (TryParseTag(child.Value, out var tag, out var uri))
            {
                parts.Tags.Add(new SchemaTag(tag, uri));
            }
        });

    /// <summary>The children of <c>HEAD</c>.</summary>
    internal static readonly StructureMap<Header> HeaderMap = new StructureMap<Header>("HEAD")
        .Add("GEDC", "GEDC", GedcomVersions.Both, MapGedc, single: true)
        .Add("SCHMA", "SCHMA", GedcomVersions.V70, MapSchema, single: true)
        .Add("SOUR", "HEAD-SOUR", GedcomVersions.Both, static (header, child, scope) =>
            header.SourceSystem = scope.Context.Element(child, scope, new HeaderSource { Id = child.Value }, SourceMap), single: true)
        .Add("DEST", "DEST", GedcomVersions.Both, static (header, child, scope) =>
        {
            if (scope.Context.Leaf(child, header, scope, []))
            {
                header.Destination = child.Value;
            }
        }, single: true)
        .Add("DATE", "HEAD-DATE", GedcomVersions.Both, static (header, child, scope) =>
            header.TransmissionDate = CommonMaps.MapDate(child, header, scope), single: true)
        .Add("SUBM", "SUBM", GedcomVersions.Both, static (header, child, scope) =>
        {
            if (scope.Context.Leaf(child, header, scope, []))
            {
                scope.Context.Pointer(child, scope);
                header.SubmitterXref = child.Value;
            }
        }, single: true, pointer: PointerShape.Required, target: RecordKind.Submitter)
        .Add("SUBN", "g551-HEAD-SUBN", GedcomVersions.V551, static (header, child, scope) =>
        {
            if (scope.Context.Leaf(child, header, scope, []))
            {
                scope.Context.Pointer(child, scope);
                header.SubmissionXref = child.Value;
            }
        }, single: true, pointer: PointerShape.Required, target: RecordKind.Submission)
        .Add("FILE", "g551-HEAD-FILE", GedcomVersions.V551, static (header, child, scope) =>
        {
            if (scope.Context.Leaf(child, header, scope, []))
            {
                header.FileName = child.Value;
            }
        }, single: true)
        .Add("COPR", "COPR", GedcomVersions.Both, static (header, child, scope) =>
        {
            if (scope.Context.Leaf(child, header, scope, []))
            {
                header.Copyright = child.Value;
            }
        }, single: true)
        .Add("CHAR", "g551-CHAR", GedcomVersions.V551, MapChar, single: true)
        .Add("LANG", "HEAD-LANG", GedcomVersions.Both, static (header, child, scope) =>
        {
            if (scope.Context.Leaf(child, header, scope, []))
            {
                header.Language = child.Value;
            }
        }, single: true)
        .Add("PLAC", "HEAD-PLAC", GedcomVersions.Both, MapPlace, single: true)
        .Add("NOTE", "NOTE", GedcomVersions.V70, MapNote, single: true)
        .Add("SNOTE", "SNOTE", GedcomVersions.V70, MapNote, single: true, pointer: PointerShape.Required, target: RecordKind.SharedNote)
        .Add("NOTE", "NOTE", GedcomVersions.V551, MapNote, single: true);

    /// <summary>The children of the 5.5.1 <c>SUBN</c> record.</summary>
    internal static readonly StructureMap<SubmissionRecord> SubmissionMap = new StructureMap<SubmissionRecord>("g551-record-SUBN")
        .Add("SUBM", "SUBM", GedcomVersions.V551, static (submission, child, scope) =>
        {
            if (scope.Context.Leaf(child, submission, scope, []))
            {
                scope.Context.Pointer(child, scope);
                submission.SubmitterXref = child.Value;
            }
        }, single: true, pointer: PointerShape.Required, target: RecordKind.Submitter)
        .Add("FAMF", "g551-FAMF", GedcomVersions.V551, static (submission, child, scope) =>
        {
            if (scope.Context.Leaf(child, submission, scope, []))
            {
                submission.FamilyFileName = child.Value;
            }
        }, single: true)
        .Add("TEMP", "TEMP", GedcomVersions.V551, static (submission, child, scope) =>
        {
            if (scope.Context.Leaf(child, submission, scope, []))
            {
                submission.TempleCode = child.Value;
            }
        }, single: true)
        .Add("ANCE", "g551-ANCE", GedcomVersions.V551, static (submission, child, scope) =>
            submission.AncestorGenerations = CommonMaps.ReadInteger(child, submission, scope), single: true)
        .Add("DESC", "g551-DESC", GedcomVersions.V551, static (submission, child, scope) =>
            submission.DescendantGenerations = CommonMaps.ReadInteger(child, submission, scope), single: true)
        .Add("ORDI", "g551-ORDI", GedcomVersions.V551, static (submission, child, scope) =>
        {
            if (scope.Context.Leaf(child, submission, scope, []))
            {
                submission.OrdinanceProcessFlag = child.Value;
            }
        }, single: true)
        .AddRecordRules("g551-record-SUBN");

    // A container tag (GEDC, PLAC, SCHMA) holds no payload; one that has text is kept whole, so the text is not lost.
    private static bool RejectPayload(Header header, GedcomStructure child, MapScope scope)
    {
        if (child.Value is not { Length: > 0 })
        {
            return false;
        }

        scope.Context.KeepExtension(child, header, scope.Index);
        scope.Context.Report(GedcomDiagnosticCode.InvalidPayload, child);
        return true;
    }

    private static void MapGedc(Header header, GedcomStructure child, MapScope scope)
    {
        var parts = new GedcParts();
        if (!RejectPayload(header, child, scope) && scope.Context.Scalar(child, header, scope, GedcMap, parts))
        {
            header.GedcomVersion = parts.Version;
            header.GedcomForm = parts.Form;
        }
    }

    private static void MapChar(Header header, GedcomStructure child, MapScope scope)
    {
        if (child.Children.Count == 0)
        {
            scope.Context.Leaf(child, header, scope, []);
            header.CharacterSet = child.Value;
            return;
        }

        var parts = new CharParts();
        if (scope.Context.Scalar(child, header, scope, CharMap, parts))
        {
            header.CharacterSet = child.Value;
            header.CharacterSetVersion = parts.Version;
        }
    }

    private static void MapPlace(Header header, GedcomStructure child, MapScope scope)
    {
        var parts = new HeaderPlaceParts();
        if (!RejectPayload(header, child, scope) && scope.Context.Scalar(child, header, scope, PlaceMap, parts))
        {
            header.PlaceForm = parts.Form;
        }
    }

    // Mapped only when every child is a well-formed TAG leaf; otherwise the whole SCHMA is kept (Ruling 3).
    private static void MapSchema(Header header, GedcomStructure child, MapScope scope)
    {
        if (RejectPayload(header, child, scope))
        {
            return;
        }

        foreach (var entry in child.Children)
        {
            if (entry.Tag == "TAG" && !TryParseTag(entry.Value, out _, out _))
            {
                scope.Context.KeepExtension(child, header, scope.Index);
                scope.Context.Report(GedcomDiagnosticCode.UnexpectedSubstructure, child);
                return;
            }
        }

        var parts = new SchemaParts();
        if (scope.Context.Scalar(child, header, scope, SchemaMap, parts))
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

    // "_TAG uri" split at the first space, like the reader's schema resolution: a tag of two or more characters
    // starting with "_" and a non-empty URI.
    private static bool TryParseTag(string? value, out string tag, out string uri)
    {
        tag = uri = "";
        if (value is null)
        {
            return false;
        }

        var space = value.IndexOf(' ', StringComparison.Ordinal);
        if (space <= 1 || value[0] != '_')
        {
            return false;
        }

        var rest = value.AsSpan(space + 1).Trim();
        if (rest.IsEmpty)
        {
            return false;
        }

        tag = value[..space];
        uri = rest.ToString();
        return true;
    }
}
