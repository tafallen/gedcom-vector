using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The medium of a scalar that carries one (a file's <c>FORM</c> or a call number <c>CALN</c>) while it is read: the
/// medium and the medium's phrase.
/// </summary>
internal sealed class MediumParts
{
    /// <summary>Gets or sets the medium, from <c>MEDI</c> or the 5.5.1 <c>FORM.TYPE</c>.</summary>
    public GedcomEnumValue<Medium>? Medium { get; set; }

    /// <summary>Gets or sets the 7.0 <c>MEDI.PHRASE</c> payload.</summary>
    public string? MediumPhrase { get; set; }
}

/// <summary>The 7.0 <c>PHRASE</c> of an enumerated value (such as <c>ROLE</c>) while it is read.</summary>
internal sealed class PhraseParts
{
    /// <summary>Gets or sets the <c>PHRASE</c> payload.</summary>
    public string? Phrase { get; set; }

    /// <summary>Gets or sets the payload of the <c>AGE</c> under a family event's <c>HUSB</c> or <c>WIFE</c>.</summary>
    public string? Age { get; set; }
}

/// <summary>
/// The maps of notes (<c>NOTE</c>, <c>SNOTE</c>), source citations (<c>SOUR</c>) and multimedia links (<c>OBJE</c>),
/// which hold one another, and the helpers that add their rules to any owner: <see cref="AddNotes{T}"/>,
/// <see cref="AddCitations{T}"/> and <see cref="AddMediaLinks{T}"/>.
/// </summary>
/// <remarks>
/// In 5.5.1 each of the three tags is either a pointer or an inline structure under the same type id; the rules for
/// 5.5.1 are <see cref="PointerShape.Optional"/> and the delegates tell the forms apart by the payload's shape. In 7.0
/// <c>NOTE</c> is text only, <c>SNOTE</c> is its pointer form, and <c>SOUR</c> and <c>OBJE</c> are pointers only.
/// </remarks>
internal static class NoteCitationMediaMaps
{
    // Maps are declared after the maps their rules' delegates name, so each field is set before a delegate reads it.

    /// <summary>The children of the 7.0 <c>NOTE-TRAN</c>: <c>MIME</c> and <c>LANG</c>.</summary>
    internal static readonly StructureMap<NoteTranslation> NoteTranslationMap = new StructureMap<NoteTranslation>("NOTE-TRAN")
        .Add("MIME", "MIME", GedcomVersions.V70, static (translation, child, scope) =>
        {
            if (scope.Context.Leaf(child, translation, scope, []))
            {
                translation.MimeType = child.Value;
            }
        }, single: true)
        .Add("LANG", "LANG", GedcomVersions.V70, static (translation, child, scope) =>
        {
            if (scope.Context.Leaf(child, translation, scope, []))
            {
                translation.Language = child.Value;
            }
        }, single: true);

    /// <summary>
    /// The children of a note: the 7.0 <c>MIME</c>, <c>LANG</c>, <c>TRAN</c> and <c>SOUR</c> under <c>NOTE</c>. It also
    /// serves the 7.0 <c>SNOTE</c> pointer and the 5.5.1 <c>NOTE</c>, which have no standard children, so any child they
    /// have is an extension of the note.
    /// </summary>
    internal static readonly StructureMap<NoteStructure> NoteMap = new StructureMap<NoteStructure>("NOTE", "SNOTE")
        .Add("MIME", "MIME", GedcomVersions.V70, static (note, child, scope) =>
        {
            if (scope.Context.Leaf(child, note, scope, []))
            {
                note.MimeType = child.Value;
            }
        }, single: true, under: ["NOTE"])
        .Add("LANG", "LANG", GedcomVersions.V70, static (note, child, scope) =>
        {
            if (scope.Context.Leaf(child, note, scope, []))
            {
                note.Language = child.Value;
            }
        }, single: true, under: ["NOTE"])
        .Add("TRAN", "NOTE-TRAN", GedcomVersions.V70, static (note, child, scope) =>
            note.Translations.Add(scope.Context.Element(child, scope, new NoteTranslation { Text = child.Value }, NoteTranslationMap)),
            under: ["NOTE"])
        .AddCitations(GedcomVersions.V70, ["NOTE"]);

    /// <summary>The children of a source extract, <c>TEXT</c>: the 7.0 <c>MIME</c> and <c>LANG</c>.</summary>
    internal static readonly StructureMap<SourceText> SourceTextMap = new StructureMap<SourceText>("TEXT")
        .Add("MIME", "MIME", GedcomVersions.V70, static (text, child, scope) =>
        {
            if (scope.Context.Leaf(child, text, scope, []))
            {
                text.MimeType = child.Value;
            }
        }, single: true)
        .Add("LANG", "LANG", GedcomVersions.V70, static (text, child, scope) =>
        {
            if (scope.Context.Leaf(child, text, scope, []))
            {
                text.Language = child.Value;
            }
        }, single: true);

    /// <summary>The children of a citation's <c>DATA</c> (7.0 <c>SOUR-DATA</c>): <c>DATE</c> and <c>TEXT</c>.</summary>
    internal static readonly StructureMap<CitationData> CitationDataMap = new StructureMap<CitationData>("SOUR-DATA")
        .Add("DATE", "DATE", GedcomVersions.Both, static (data, child, scope) => data.Date = CommonMaps.MapDate(child, data, scope), single: true)
        .Add("TEXT", "TEXT", GedcomVersions.Both, static (data, child, scope) =>
            data.Texts.Add(scope.Context.Element(child, scope, new SourceText { Text = child.Value }, SourceTextMap)));

    /// <summary>
    /// The 7.0 <c>PHRASE</c> of an enumerated scalar, read through <see cref="MapContext.Scalar{TParts}"/>: serves
    /// <c>ROLE</c>, <c>NAME-TYPE</c>, <c>PEDI</c> and <c>FAMC-STAT</c>, and the age <c>AGE</c> (not enumerated, but the
    /// same shape: a value with one 7.0 <c>PHRASE</c>). Later scalars with a <c>PHRASE</c> add their type ids to the
    /// constructor and to the rule's <c>under</c> (each id's table says whether it has one). It also serves the
    /// <c>HUSB</c> and <c>WIFE</c> of a family event, whose only child is an <c>AGE</c> (with its own 7.0 <c>PHRASE</c>,
    /// a nested scalar), so the whole spouse is one scalar read into <see cref="PhraseParts.Age"/>.
    /// </summary>
    internal static readonly StructureMap<PhraseParts> PhrasePartsMap = new StructureMap<PhraseParts>("ROLE", "NAME-TYPE", "PEDI", "FAMC-STAT", "AGE", "HUSB", "WIFE")
        .Add("AGE", "AGE", GedcomVersions.Both, static (parts, child, _) => parts.Age = child.Value ?? "", single: true, under: ["HUSB", "WIFE"])
        .Add(
            "PHRASE",
            "PHRASE",
            GedcomVersions.V70,
            static (parts, child, _) => parts.Phrase = child.Value ?? "",
            single: true,
            under: ["ROLE", "NAME-TYPE", "PEDI", "FAMC-STAT", "AGE"]);

    /// <summary>The children of a citation's <c>EVEN</c> (7.0 <c>SOUR-EVEN</c>): the 7.0 <c>PHRASE</c> and <c>ROLE</c>.</summary>
    internal static readonly StructureMap<CitedEvent> CitedEventMap = new StructureMap<CitedEvent>("SOUR-EVEN")
        .Add("PHRASE", "PHRASE", GedcomVersions.V70, static (cited, child, scope) =>
        {
            if (scope.Context.Leaf(child, cited, scope, []))
            {
                cited.TypePhrase = child.Value;
            }
        }, single: true)
        .Add("ROLE", "ROLE", GedcomVersions.Both, static (cited, child, scope) =>
        {
            if (ReadPhraseScalar(child, cited, scope, out var phrase))
            {
                cited.Role = scope.Context.Enum<AssociationRole>(child);
                cited.RolePhrase = phrase;
            }
        }, single: true);

    /// <summary>
    /// The children of a citation, <c>SOUR</c>, for both 5.5.1 forms (the table lists them under one id): <c>PAGE</c>,
    /// <c>DATA</c>, <c>EVEN</c>, <c>QUAY</c>, <c>OBJE</c>, <c>NOTE</c>, the 7.0 <c>SNOTE</c> and the 5.5.1 inline
    /// <c>TEXT</c>. A child the table allows is mapped whichever form the citation has.
    /// </summary>
    internal static readonly StructureMap<SourceCitation> CitationMap = new StructureMap<SourceCitation>("SOUR")
        .Add("PAGE", "PAGE", GedcomVersions.Both, static (citation, child, scope) =>
        {
            if (scope.Context.Leaf(child, citation, scope, []))
            {
                citation.Page = child.Value;
            }
        }, single: true)
        .Add("DATA", "SOUR-DATA", GedcomVersions.Both, static (citation, child, scope) =>
            citation.Data = scope.Context.Element(child, scope, new CitationData(), CitationDataMap), single: true, pointer: PointerShape.Empty)
        .Add("EVEN", "SOUR-EVEN", GedcomVersions.Both, static (citation, child, scope) =>
        {
            var cited = new CitedEvent();
            if (child.Value is not null)
            {
                cited.Type = scope.Context.Enum<EventAttributeType>(child);
            }

            citation.EventCited = scope.Context.Element(child, scope, cited, CitedEventMap);
        }, single: true)
        .Add("QUAY", "QUAY", GedcomVersions.Both, static (citation, child, scope) =>
        {
            if (scope.Context.Leaf(child, citation, scope, []))
            {
                citation.Quality = scope.Context.Enum<DataQuality>(child);
            }
        }, single: true)
        .AddMediaLinks()
        .AddNotes()
        .Add("TEXT", "TEXT", GedcomVersions.V551, static (citation, child, scope) =>
            citation.InlineTexts.Add(scope.Context.Element(child, scope, new SourceText { Text = child.Value }, SourceTextMap)));

    /// <summary>The children of the 7.0 <c>CROP</c>: <c>TOP</c>, <c>LEFT</c>, <c>HEIGHT</c> and <c>WIDTH</c>, integers (Ruling 4).</summary>
    internal static readonly StructureMap<Crop> CropMap = new StructureMap<Crop>("CROP")
        .Add("TOP", "TOP", GedcomVersions.V70, static (crop, child, scope) => crop.Top = CommonMaps.ReadInteger(child, crop, scope), single: true)
        .Add("LEFT", "LEFT", GedcomVersions.V70, static (crop, child, scope) => crop.Left = CommonMaps.ReadInteger(child, crop, scope), single: true)
        .Add("HEIGHT", "HEIGHT", GedcomVersions.V70, static (crop, child, scope) => crop.Height = CommonMaps.ReadInteger(child, crop, scope), single: true)
        .Add("WIDTH", "WIDTH", GedcomVersions.V70, static (crop, child, scope) => crop.Width = CommonMaps.ReadInteger(child, crop, scope), single: true);

    /// <summary>
    /// The children of the 7.0 <c>FILE-TRAN</c>: its <c>FORM</c>, a plain value (the translation has no medium, so a
    /// <c>FORM</c> with any substructure is kept whole).
    /// </summary>
    internal static readonly StructureMap<MultimediaFileTranslation> FileTranslationMap = new StructureMap<MultimediaFileTranslation>("FILE-TRAN")
        .Add("FORM", "FORM", GedcomVersions.V70, static (translation, child, scope) =>
        {
            if (scope.Context.Leaf(child, translation, scope, []))
            {
                translation.Format = child.Value;
            }
        }, single: true);

    /// <summary>
    /// The children of a multimedia file, <c>FILE</c> (of a multimedia record, or of a 5.5.1 embedded link): <c>FORM</c>
    /// with its medium, <c>TITL</c> and the 7.0 <c>TRAN</c>.
    /// </summary>
    internal static readonly StructureMap<MultimediaFile> FileMap = new StructureMap<MultimediaFile>("FILE")
        .Add("FORM", "FORM", GedcomVersions.Both, MapFileFormat, single: true)
        .Add("TITL", "TITL", GedcomVersions.Both, static (file, child, scope) =>
        {
            if (scope.Context.Leaf(child, file, scope, []))
            {
                file.Title = child.Value;
            }
        }, single: true)
        .Add("TRAN", "FILE-TRAN", GedcomVersions.V70, static (file, child, scope) =>
            file.Translations.Add(scope.Context.Element(child, scope, new MultimediaFileTranslation { Path = child.Value }, FileTranslationMap)));

    /// <summary>
    /// The substructures of a scalar that carries a medium, read through <see cref="MapContext.Scalar{TParts}"/>: serves
    /// a file's <c>FORM</c> (<c>MEDI</c>, and the 5.5.1 <c>TYPE</c>, <c>g551-FORM-TYPE</c>, which also gives the medium),
    /// and <c>MEDI</c> itself (its 7.0 <c>PHRASE</c>, a nested scalar). It owns the <c>MEDI</c> type id (one map per id),
    /// so the call number's <c>MEDI</c> is read as a scalar through this map too (see <c>SourceMaps</c>).
    /// </summary>
    internal static readonly StructureMap<MediumParts> MediumPartsMap = new StructureMap<MediumParts>("FORM", "MEDI")
        .Add("MEDI", "MEDI", GedcomVersions.Both, MapMedium, single: true, under: ["FORM"])
        .Add("TYPE", "g551-FORM-TYPE", GedcomVersions.V551, MapMedium, single: true, under: ["FORM"])
        .Add("PHRASE", "PHRASE", GedcomVersions.V70, static (parts, child, _) => parts.MediumPhrase = child.Value ?? "", single: true, under: ["MEDI"]);

    /// <summary>
    /// The children of a multimedia link, <c>OBJE</c>: the 7.0 <c>CROP</c>, <c>TITL</c>, and the 5.5.1 embedded form's
    /// <c>FILE</c>. <see cref="MultimediaLink.Embedded"/> is created before the children are read when the link is in
    /// the embedded form, so its <c>TITL</c> is the embedded title whether it comes before or after the files.
    /// </summary>
    internal static readonly StructureMap<MultimediaLink> MediaLinkMap = new StructureMap<MultimediaLink>("OBJE")
        .Add("CROP", "CROP", GedcomVersions.V70, static (link, child, scope) =>
            link.Crop = scope.Context.Element(child, scope, new Crop(), CropMap), single: true, pointer: PointerShape.Empty)
        .Add("TITL", "TITL", GedcomVersions.Both, static (link, child, scope) =>
        {
            if (!scope.Context.Leaf(child, link, scope, []))
            {
                return;
            }

            if (link.Embedded is { } embedded)
            {
                embedded.Title = child.Value;
            }
            else
            {
                link.Title = child.Value;
            }
        }, single: true)
        .Add("FILE", "FILE", GedcomVersions.V551, static (link, child, scope) =>
            (link.Embedded ??= new EmbeddedMultimedia()).Files.Add(
                scope.Context.Element(child, scope, new MultimediaFile { Path = child.Value }, FileMap)));

    /// <summary>
    /// Adds the note rules to <paramref name="map"/>: the 7.0 text <c>NOTE</c> and pointer <c>SNOTE</c>, and the 5.5.1
    /// <c>NOTE</c> (pointer, text or empty), which fill <see cref="INoteOwner.Notes"/>. A pointer is queued as a
    /// <see cref="RecordKind.SharedNote"/>. A 7.0 <c>NOTE @N1@</c> is the wrong payload shape: an extension with
    /// <see cref="GedcomDiagnosticCode.InvalidPayload"/>.
    /// </summary>
    /// <param name="map">The owner's map.</param>
    /// <param name="versions">The versions whose tables give the owner notes.</param>
    /// <param name="under">The owner type ids the rules apply under, or null for every id the map serves.</param>
    /// <returns><paramref name="map"/>.</returns>
    internal static StructureMap<T> AddNotes<T>(this StructureMap<T> map, GedcomVersions versions = GedcomVersions.Both, string[]? under = null)
        where T : GedcomElement, INoteOwner
    {
        if ((versions & GedcomVersions.V70) != 0)
        {
            map.Add("NOTE", "NOTE", GedcomVersions.V70, NoteRules<T>.MapNote, under: under)
                .Add("SNOTE", "SNOTE", GedcomVersions.V70, NoteRules<T>.MapNote, pointer: PointerShape.Required, target: RecordKind.SharedNote, under: under);
        }

        if ((versions & GedcomVersions.V551) != 0)
        {
            map.Add("NOTE", "NOTE", GedcomVersions.V551, NoteRules<T>.MapNote, pointer: PointerShape.Optional, target: RecordKind.SharedNote, under: under);
        }

        return map;
    }

    /// <summary>
    /// Adds the citation rules to <paramref name="map"/>: <c>SOUR</c>, a pointer in 7.0 (<c>@VOID@</c> allowed) and a
    /// pointer or inline citation in 5.5.1, which fill <see cref="ICitationOwner.Citations"/>. A pointer is queued as a
    /// <see cref="RecordKind.Source"/>.
    /// </summary>
    /// <param name="map">The owner's map.</param>
    /// <param name="versions">The versions whose tables give the owner citations.</param>
    /// <param name="under">The owner type ids the rules apply under, or null for every id the map serves.</param>
    /// <returns><paramref name="map"/>.</returns>
    internal static StructureMap<T> AddCitations<T>(this StructureMap<T> map, GedcomVersions versions = GedcomVersions.Both, string[]? under = null)
        where T : GedcomElement, ICitationOwner
    {
        if ((versions & GedcomVersions.V70) != 0)
        {
            map.Add("SOUR", "SOUR", GedcomVersions.V70, CitationRules<T>.MapCitation, pointer: PointerShape.Required, target: RecordKind.Source, under: under);
        }

        if ((versions & GedcomVersions.V551) != 0)
        {
            map.Add("SOUR", "SOUR", GedcomVersions.V551, CitationRules<T>.MapCitation, pointer: PointerShape.Optional, target: RecordKind.Source, under: under);
        }

        return map;
    }

    /// <summary>
    /// Adds the multimedia link rules to <paramref name="map"/>: <c>OBJE</c>, a pointer in 7.0 (<c>@VOID@</c> allowed)
    /// and a pointer or embedded link in 5.5.1, which fill <see cref="IMediaOwner.Media"/>. A pointer is queued as a
    /// <see cref="RecordKind.Multimedia"/>. A 5.5.1 <c>OBJE</c> with a text payload is neither form: it is kept whole as
    /// an extension with <see cref="GedcomDiagnosticCode.InvalidPayload"/>.
    /// </summary>
    /// <param name="map">The owner's map.</param>
    /// <param name="versions">The versions whose tables give the owner multimedia links.</param>
    /// <param name="under">The owner type ids the rules apply under, or null for every id the map serves.</param>
    /// <returns><paramref name="map"/>.</returns>
    internal static StructureMap<T> AddMediaLinks<T>(this StructureMap<T> map, GedcomVersions versions = GedcomVersions.Both, string[]? under = null)
        where T : GedcomElement, IMediaOwner
    {
        if ((versions & GedcomVersions.V70) != 0)
        {
            map.Add("OBJE", "OBJE", GedcomVersions.V70, MediaRules<T>.MapLink, pointer: PointerShape.Required, target: RecordKind.Multimedia, under: under);
        }

        if ((versions & GedcomVersions.V551) != 0)
        {
            map.Add("OBJE", "OBJE", GedcomVersions.V551, MediaRules<T>.MapLink, pointer: PointerShape.Optional, target: RecordKind.Multimedia, under: under);
        }

        return map;
    }

    /// <summary>
    /// Reads an enumerated scalar that may carry a 7.0 <c>PHRASE</c> (a type id <see cref="PhrasePartsMap"/> serves):
    /// records it and returns true with the phrase, or keeps it whole as an extension of <paramref name="owner"/> with
    /// <see cref="GedcomDiagnosticCode.UnexpectedSubstructure"/> and returns false (Ruling 3). The caller parses the
    /// payload once it is accepted.
    /// </summary>
    internal static bool ReadPhraseScalar(GedcomStructure child, GedcomElement owner, MapScope scope, out string? phrase)
    {
        phrase = null;
        if (child.ChildCount == 0)
        {
            // With no children Leaf cannot reject the structure; it only records it.
            return scope.Context.Leaf(child, owner, scope, []);
        }

        var parts = new PhraseParts();
        if (!scope.Context.Scalar(child, owner, scope, PhrasePartsMap, parts))
        {
            return false;
        }

        phrase = parts.Phrase;
        return true;
    }

    // Also used by the header, whose single note slot has its own rules (Task 9).
    internal static NoteStructure MapNote(GedcomStructure child, MapScope scope)
    {
        var note = new NoteStructure();
        if (child.ValueIsPointer)
        {
            note.SharedNoteXref = child.Value;
            scope.Context.Pointer(child, scope);
        }
        else
        {
            note.Text = child.Value;
        }

        return scope.Context.Element(child, scope, note, NoteMap);
    }

    private static SourceCitation MapCitation(GedcomStructure child, MapScope scope)
    {
        var citation = new SourceCitation();
        if (child.ValueIsPointer)
        {
            citation.SourceXref = child.Value;
            scope.Context.Pointer(child, scope);
        }
        else
        {
            citation.InlineDescription = child.Value;
        }

        return scope.Context.Element(child, scope, citation, CitationMap);
    }

    // Null when the structure is kept whole (a 5.5.1 OBJE with a text payload, which is neither form). The embedded form
    // (5.5.1 only: no pointer, or a pointer with FILE children) gets its Embedded before the children are read.
    private static MultimediaLink? MapLink(GedcomStructure child, GedcomElement owner, MapScope scope)
    {
        var link = new MultimediaLink();
        if (child.ValueIsPointer)
        {
            link.MultimediaXref = child.Value;
            scope.Context.Pointer(child, scope);
            if (scope.Context.Versions == GedcomVersions.V551 && HasFile(child))
            {
                link.Embedded = new EmbeddedMultimedia();
            }
        }
        else if (!string.IsNullOrEmpty(child.Value))
        {
            scope.Context.KeepExtension(child, owner, scope.Index);
            scope.Context.Report(GedcomDiagnosticCode.InvalidPayload, child);
            return null;
        }
        else
        {
            link.Embedded = new EmbeddedMultimedia();
        }

        return scope.Context.Element(child, scope, link, MediaLinkMap);
    }

    private static bool HasFile(GedcomStructure link)
    {
        foreach (var sub in link.ChildSpan)
        {
            if (string.Equals(sub.Tag, "FILE", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // FORM is one scalar: its payload, plus the medium from MEDI (with its PHRASE) or the 5.5.1 TYPE. A FORM giving the
    // medium twice (TYPE and MEDI) would overwrite one with the other, so it is kept whole like any other unexpected
    // substructure (Ruling 3).
    private static void MapFileFormat(MultimediaFile file, GedcomStructure child, MapScope scope)
    {
        if (child.ChildCount == 0)
        {
            // With no children Leaf cannot reject the structure; it only records it.
            scope.Context.Leaf(child, file, scope, []);
            file.Format = child.Value;
            return;
        }

        if (GivesTheMediumTwice(child))
        {
            scope.Context.KeepExtension(child, file, scope.Index);
            scope.Context.Report(GedcomDiagnosticCode.UnexpectedSubstructure, child);
            return;
        }

        var parts = new MediumParts();
        if (scope.Context.Scalar(child, file, scope, MediumPartsMap, parts))
        {
            file.Format = child.Value;
            file.Medium = parts.Medium;
            file.MediumPhrase = parts.MediumPhrase;
        }
    }

    private static bool GivesTheMediumTwice(GedcomStructure form)
    {
        var count = 0;
        foreach (var sub in form.ChildSpan)
        {
            if (sub.Tag is "MEDI" or "TYPE")
            {
                count++;
            }
        }

        return count > 1;
    }

    private static void MapMedium(MediumParts parts, GedcomStructure child, MapScope scope) => parts.Medium = scope.Context.Enum<Medium>(child);

    // Generic so that each owner type gets its own cached static delegates, with no casts and no closures.
    private static class NoteRules<T>
        where T : GedcomElement, INoteOwner
    {
        internal static readonly ChildMapper<T> MapNote = static (owner, child, scope) => owner.Notes.Add(NoteCitationMediaMaps.MapNote(child, scope));
    }

    private static class CitationRules<T>
        where T : GedcomElement, ICitationOwner
    {
        internal static readonly ChildMapper<T> MapCitation = static (owner, child, scope) =>
            owner.Citations.Add(NoteCitationMediaMaps.MapCitation(child, scope));
    }

    private static class MediaRules<T>
        where T : GedcomElement, IMediaOwner
    {
        internal static readonly ChildMapper<T> MapLink = static (owner, child, scope) =>
        {
            if (NoteCitationMediaMaps.MapLink(child, owner, scope) is { } link)
            {
                owner.Media.Add(link);
            }
        };
    }
}
