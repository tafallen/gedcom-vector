using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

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

    /// <summary>Gets or sets the <c>AGE</c> structure under a <c>HUSB</c> or <c>WIFE</c>, so that a diagnostic points at its line.</summary>
    public GedcomStructure? AgeAt { get; set; }
}

/// <summary>
/// The maps of notes (<c>NOTE</c>, <c>SNOTE</c>), source citations (<c>SOUR</c>) and multimedia links (<c>OBJE</c>),
/// which hold one another, and the helpers that add their rules to any owner: <see cref="AddNotes{T}"/>,
/// <see cref="AddCitations{T}"/> and <see cref="AddMediaLinks{T}"/>.
/// </summary>
/// <remarks>
/// In 5.5.1 each of the three tags is either a pointer or an inline structure under the same type id; the rules for
/// 5.5.1 are <see cref="PointerShape.Optional"/> (<see cref="PointerShape.PointerOrEmpty"/> for <c>OBJE</c>) and the
/// delegates tell the forms apart by the payload's shape. In 7.0
/// <c>NOTE</c> is text only, <c>SNOTE</c> is its pointer form, and <c>SOUR</c> and <c>OBJE</c> are pointers only.
/// </remarks>
internal static class NoteCitationMediaMaps
{
    // Maps are declared after the maps their rules' delegates name, so each field is set before a delegate reads it.

    /// <summary>The children of the 7.0 <c>NOTE-TRAN</c>: <c>MIME</c> and <c>LANG</c>.</summary>
    internal static readonly StructureMap<NoteTranslation> NoteTranslationMap = new StructureMap<NoteTranslation>("NOTE-TRAN")
        .AddText("MIME", "MIME", GedcomVersions.V70, static translation => translation.MimeType, static (translation, value) => translation.MimeType = value)
        .AddText("LANG", "LANG", GedcomVersions.V70, static translation => translation.Language, static (translation, value) => translation.Language = value);

    /// <summary>
    /// The children of a note: the 7.0 <c>MIME</c>, <c>LANG</c>, <c>TRAN</c> and <c>SOUR</c> under <c>NOTE</c>. It also
    /// serves the 7.0 <c>SNOTE</c> pointer and the 5.5.1 <c>NOTE</c>, which have no standard children, so any child they
    /// have is an extension of the note.
    /// </summary>
    internal static readonly StructureMap<NoteStructure> NoteMap = new StructureMap<NoteStructure>("NOTE", "SNOTE")
        .AddText("MIME", "MIME", GedcomVersions.V70, static note => note.MimeType, static (note, value) => note.MimeType = value, under: ["NOTE"])
        .AddText("LANG", "LANG", GedcomVersions.V70, static note => note.Language, static (note, value) => note.Language = value, under: ["NOTE"])
        .Add("TRAN", "NOTE-TRAN", GedcomVersions.V70, static (note, child, scope) =>
            note.Translations.Add(scope.Context.Element(child, scope, new NoteTranslation { Text = child.Value }, NoteTranslationMap)),
            under: ["NOTE"],
            write: static (note, scope) => scope.Elements(note.TranslationsOrNull, note, nameof(note.Translations), NoteTranslationMap, static translation => translation.Text))
        .AddCitations(GedcomVersions.V70, ["NOTE"])
        .CheckWrite(static (note, _, context) =>
        {
            // A pointer note's line holds the pointer, so text set beside it has nowhere to go.
            if (note.SharedNoteXref is not null && note.Text is not null)
            {
                context.ReportNotWritable("NoteStructure.Text");
            }
        });

    /// <summary>The children of a source extract, <c>TEXT</c>: the 7.0 <c>MIME</c> and <c>LANG</c>.</summary>
    internal static readonly StructureMap<SourceText> SourceTextMap = new StructureMap<SourceText>("TEXT")
        .AddText("MIME", "MIME", GedcomVersions.V70, static text => text.MimeType, static (text, value) => text.MimeType = value)
        .AddText("LANG", "LANG", GedcomVersions.V70, static text => text.Language, static (text, value) => text.Language = value);

    /// <summary>The children of a citation's <c>DATA</c> (7.0 <c>SOUR-DATA</c>): <c>DATE</c> and <c>TEXT</c>.</summary>
    internal static readonly StructureMap<CitationData> CitationDataMap = new StructureMap<CitationData>("SOUR-DATA")
        .Add("DATE", "DATE", GedcomVersions.Both, static (data, child, scope) => data.Date = CommonMaps.MapDate(child, data, scope), single: true,
            write: static (data, scope) => CommonMaps.WriteDate(scope, data.Date, GedcomVersions.V70, GedcomVersions.V70))
        .Add("TEXT", "TEXT", GedcomVersions.Both, static (data, child, scope) =>
            data.Texts.Add(scope.Context.Element(child, scope, new SourceText { Text = child.Value }, SourceTextMap)),
            write: static (data, scope) => scope.Elements(data.TextsOrNull, data, nameof(data.Texts), SourceTextMap, static text => text.Text));

    /// <summary>
    /// The 7.0 <c>PHRASE</c> of an enumerated scalar, read through <see cref="MapContext.Scalar{TParts}"/>: serves
    /// <c>ROLE</c>, <c>NAME-TYPE</c>, <c>PEDI</c> and <c>FAMC-STAT</c>, and the age <c>AGE</c> (not enumerated, but the
    /// same shape: a value with one 7.0 <c>PHRASE</c>). Later scalars with a <c>PHRASE</c> add their type ids to the
    /// constructor and to the rule's <c>under</c> (each id's table says whether it has one). It also serves the
    /// <c>HUSB</c> and <c>WIFE</c> of a family event, whose only child is an <c>AGE</c> (with its own 7.0 <c>PHRASE</c>,
    /// a nested scalar), so the whole spouse is one scalar read into <see cref="PhraseParts.Age"/>.
    /// </summary>
    internal static readonly StructureMap<PhraseParts> PhrasePartsMap = new StructureMap<PhraseParts>("ROLE", "NAME-TYPE", "PEDI", "FAMC-STAT", "AGE", "HUSB", "WIFE")
        .AddPart("AGE", "AGE", GedcomVersions.Both, static (parts, child, _) =>
        {
            parts.Age = child.Value ?? "";
            parts.AgeAt = child;
        }, single: true, under: ["HUSB", "WIFE"])
        .AddPart(
            "PHRASE",
            "PHRASE",
            GedcomVersions.V70,
            static (parts, child, _) => parts.Phrase = child.Value ?? "",
            single: true,
            under: ["ROLE", "NAME-TYPE", "PEDI", "FAMC-STAT", "AGE"]);

    /// <summary>The children of a citation's <c>EVEN</c> (7.0 <c>SOUR-EVEN</c>): the 7.0 <c>PHRASE</c> and <c>ROLE</c>.</summary>
    internal static readonly StructureMap<CitedEvent> CitedEventMap = new StructureMap<CitedEvent>("SOUR-EVEN")
        .AddText("PHRASE", "PHRASE", GedcomVersions.V70, static cited => cited.TypePhrase, static (cited, value) => cited.TypePhrase = value)
        .Add("ROLE", "ROLE", GedcomVersions.Both, static (cited, child, scope) =>
        {
            if (ReadPhraseScalar(child, cited, scope, out var phrase))
            {
                cited.Role = scope.Context.Enum<AssociationRole>(child);
                cited.RolePhrase = phrase;
            }
        }, single: true,
        write: static (cited, scope) => CommonMaps.WritePhrased(scope, cited.Role?.Raw, cited.RolePhrase, "CitedEvent.RolePhrase"));

    /// <summary>
    /// The children of a citation, <c>SOUR</c>, for both 5.5.1 forms (the table lists them under one id): <c>PAGE</c>,
    /// <c>DATA</c>, <c>EVEN</c>, <c>QUAY</c>, <c>OBJE</c>, <c>NOTE</c>, the 7.0 <c>SNOTE</c> and the 5.5.1 inline
    /// <c>TEXT</c>. A child the table allows is mapped whichever form the citation has.
    /// </summary>
    internal static readonly StructureMap<SourceCitation> CitationMap = new StructureMap<SourceCitation>("SOUR")
        .AddText("PAGE", "PAGE", GedcomVersions.Both, static citation => citation.Page, static (citation, value) => citation.Page = value)
        .Add("DATA", "SOUR-DATA", GedcomVersions.Both, static (citation, child, scope) =>
            citation.Data = scope.Context.Element(child, scope, new CitationData(), CitationDataMap), single: true, pointer: PointerShape.Empty,
            write: static (citation, scope) => scope.Element(citation.Data, null, CitationDataMap))
        .Add("EVEN", "SOUR-EVEN", GedcomVersions.Both, static (citation, child, scope) =>
        {
            var cited = new CitedEvent();
            if (child.Value is not null)
            {
                cited.Type = scope.Context.Enum<EventAttributeType>(child);
            }

            citation.EventCited = scope.Context.Element(child, scope, cited, CitedEventMap);
        }, single: true,
        write: static (citation, scope) => scope.Element(citation.EventCited, citation.EventCited?.Type?.Raw, CitedEventMap))
        .Add("QUAY", "QUAY", GedcomVersions.Both, static (citation, child, scope) =>
        {
            if (scope.Context.Leaf(child, citation, scope))
            {
                citation.Quality = scope.Context.Enum<DataQuality>(child);
            }
        }, single: true,
        write: static (citation, scope) => scope.Enum(citation.Quality))
        .AddMediaLinks()
        .AddNotes()
        .Add("TEXT", "TEXT", GedcomVersions.V551, static (citation, child, scope) =>
            citation.InlineTexts.Add(scope.Context.Element(child, scope, new SourceText { Text = child.Value }, SourceTextMap)),
            write: static (citation, scope) => scope.Elements(citation.InlineTextsOrNull, citation, nameof(citation.InlineTexts), SourceTextMap, static text => text.Text));

    /// <summary>The children of the 7.0 <c>CROP</c>: <c>TOP</c>, <c>LEFT</c>, <c>HEIGHT</c> and <c>WIDTH</c>, integers (Ruling 4).</summary>
    internal static readonly StructureMap<Crop> CropMap = new StructureMap<Crop>("CROP")
        .Add("TOP", "TOP", GedcomVersions.V70, static (crop, child, scope) => crop.Top = CommonMaps.ReadInteger(child, crop, scope), single: true,
            write: static (crop, scope) => scope.Integer(crop.Top))
        .Add("LEFT", "LEFT", GedcomVersions.V70, static (crop, child, scope) => crop.Left = CommonMaps.ReadInteger(child, crop, scope), single: true,
            write: static (crop, scope) => scope.Integer(crop.Left))
        .Add("HEIGHT", "HEIGHT", GedcomVersions.V70, static (crop, child, scope) => crop.Height = CommonMaps.ReadInteger(child, crop, scope), single: true,
            write: static (crop, scope) => scope.Integer(crop.Height))
        .Add("WIDTH", "WIDTH", GedcomVersions.V70, static (crop, child, scope) => crop.Width = CommonMaps.ReadInteger(child, crop, scope), single: true,
            write: static (crop, scope) => scope.Integer(crop.Width));

    /// <summary>
    /// The children of the 7.0 <c>FILE-TRAN</c>: its <c>FORM</c>, a plain value (the translation has no medium, so a
    /// <c>FORM</c> with any substructure is kept whole).
    /// </summary>
    internal static readonly StructureMap<MultimediaFileTranslation> FileTranslationMap = new StructureMap<MultimediaFileTranslation>("FILE-TRAN")
        .AddText("FORM", "FORM", GedcomVersions.V70, static translation => translation.Format, static (translation, value) => translation.Format = value);

    /// <summary>
    /// The children of a multimedia file, <c>FILE</c> (of a multimedia record, or of a 5.5.1 embedded link): <c>FORM</c>
    /// with its medium, <c>TITL</c> and the 7.0 <c>TRAN</c>.
    /// </summary>
    internal static readonly StructureMap<MultimediaFile> FileMap = new StructureMap<MultimediaFile>("FILE")
        .Add("FORM", "FORM", GedcomVersions.Both, MapFileFormat, single: true, write: WriteFileFormat)
        .AddText("TITL", "TITL", GedcomVersions.Both, static file => file.Title, static (file, value) => file.Title = value)
        .Add("TRAN", "FILE-TRAN", GedcomVersions.V70, static (file, child, scope) =>
            file.Translations.Add(scope.Context.Element(child, scope, new MultimediaFileTranslation { Path = child.Value }, FileTranslationMap)),
            write: static (file, scope) => scope.Elements(file.TranslationsOrNull, file, nameof(file.Translations), FileTranslationMap, static translation => translation.Path));

    /// <summary>
    /// The substructures of a scalar that carries a medium, read through <see cref="MapContext.Scalar{TParts}"/>: serves
    /// a file's <c>FORM</c> (<c>MEDI</c>, and the 5.5.1 <c>TYPE</c>, <c>g551-FORM-TYPE</c>, which also gives the medium),
    /// and <c>MEDI</c> itself (its 7.0 <c>PHRASE</c>, a nested scalar). It owns the <c>MEDI</c> type id (one map per id),
    /// so the call number's <c>MEDI</c> is read as a scalar through this map too (see <c>SourceMaps</c>).
    /// </summary>
    internal static readonly StructureMap<MediumParts> MediumPartsMap = new StructureMap<MediumParts>("FORM", "MEDI")
        .AddPart("MEDI", "MEDI", GedcomVersions.Both, MapMedium, single: true, under: ["FORM"])
        .AddPart("TYPE", "g551-FORM-TYPE", GedcomVersions.V551, MapMedium, single: true, under: ["FORM"])
        .AddPart("PHRASE", "PHRASE", GedcomVersions.V70, static (parts, child, _) => parts.MediumPhrase = child.Value ?? "", single: true, under: ["MEDI"]);

    /// <summary>
    /// The children of a multimedia link, <c>OBJE</c>: the 7.0 <c>CROP</c>, <c>TITL</c>, and the 5.5.1 embedded form's
    /// <c>FILE</c>. <see cref="MultimediaLink.Embedded"/> is created before the children are read when the link is in
    /// the embedded form, so its <c>TITL</c> is the embedded title whether it comes before or after the files.
    /// A <c>FORM</c> beside the one file is read as the file's (<see cref="MisplacedMedia"/>).
    /// </summary>
    internal static readonly StructureMap<MultimediaLink> MediaLinkMap = new StructureMap<MultimediaLink>("OBJE")
        .Add("CROP", "CROP", GedcomVersions.V70, static (link, child, scope) =>
            link.Crop = scope.Context.Element(child, scope, new Crop(), CropMap), single: true, pointer: PointerShape.Empty,
            write: static (link, scope) => scope.Element(link.Crop, null, CropMap))
        .Add("TITL", "TITL", GedcomVersions.Both, static (link, child, scope) =>
        {
            if (!scope.Context.Leaf(child, link, scope))
            {
                return;
            }

            if (link.Embedded is { } embedded)
            {
                embedded.Title = child.Value ?? "";
            }
            else
            {
                link.Title = child.Value ?? "";
            }
        }, single: true,
        write: static (link, scope) => scope.Text(link.Embedded is { } embedded ? embedded.Title : link.Title))
        .Add("FILE", "FILE", GedcomVersions.V551, static (link, child, scope) =>
            (link.Embedded ??= new EmbeddedMultimedia()).Files.Add(
                scope.Context.Element(child, scope, new MultimediaFile { Path = child.Value }, FileMap)),
            write: static (link, scope) => scope.Elements(link.Embedded?.FilesOrNull, (object?)link.Embedded ?? link, nameof(EmbeddedMultimedia.Files), FileMap, static file => file.Path))
        .MoveMisplaced(MisplacedMedia.FindInLink, static (link, structure, misplaced, context) =>
            MisplacedMedia.MapInto(link.Embedded!.Files[0], structure, misplaced, context));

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
            map.Add("NOTE", "NOTE", GedcomVersions.V70, NoteRules<T>.MapNote, under: under, write: NoteRules<T>.WriteInline)
                .Add("SNOTE", "SNOTE", GedcomVersions.V70, NoteRules<T>.MapNote, pointer: PointerShape.Required, target: RecordKind.SharedNote, under: under,
                    write: NoteRules<T>.WriteShared, writtenInOtherVersionAs: "NOTE");
        }

        if ((versions & GedcomVersions.V551) != 0)
        {
            map.Add("NOTE", "NOTE", GedcomVersions.V551, NoteRules<T>.MapNote, pointer: PointerShape.Optional, target: RecordKind.SharedNote, under: under,
                write: NoteRules<T>.WriteAny);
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
            map.Add("SOUR", "SOUR", GedcomVersions.V70, CitationRules<T>.MapCitation, pointer: PointerShape.Required, target: RecordKind.Source, under: under,
                write: CitationRules<T>.WritePointers);
        }

        if ((versions & GedcomVersions.V551) != 0)
        {
            map.Add("SOUR", "SOUR", GedcomVersions.V551, CitationRules<T>.MapCitation, pointer: PointerShape.Optional, target: RecordKind.Source, under: under,
                write: CitationRules<T>.WriteAny);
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
            map.Add("OBJE", "OBJE", GedcomVersions.V70, MediaRules<T>.MapLink, pointer: PointerShape.Required, target: RecordKind.Multimedia, under: under,
                write: MediaRules<T>.WritePointers);
        }

        if ((versions & GedcomVersions.V551) != 0)
        {
            map.Add("OBJE", "OBJE", GedcomVersions.V551, MediaRules<T>.MapLink, pointer: PointerShape.PointerOrEmpty, target: RecordKind.Multimedia, under: under,
                write: MediaRules<T>.WriteAny);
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
        var accepted = scope.Context.Scalar(child, owner, scope, PhrasePartsMap, out var parts);
        phrase = parts?.Phrase;
        return accepted;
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

    // The embedded form (5.5.1 only: no pointer, or a pointer with FILE children) gets its Embedded before the children
    // are read. An OBJE with text is neither form; its rule's shape keeps it whole.
    private static MultimediaLink MapLink(GedcomStructure child, MapScope scope)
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
    internal static void MapFileFormat(MultimediaFile file, GedcomStructure child, MapScope scope)
    {
        if (GivesTheMediumTwice(child))
        {
            scope.Context.KeepExtension(child, file, scope.Index);
            scope.Context.Report(GedcomDiagnosticCode.UnexpectedSubstructure, child);
            return;
        }

        if (scope.Context.Scalar(child, file, scope, MediumPartsMap, out var parts))
        {
            file.Format = child.Value ?? "";
            file.Medium = parts?.Medium;
            file.MediumPhrase = parts?.MediumPhrase;
        }
    }

    // The FORM line with its medium: 7.0 MEDI (with its PHRASE). In 5.5.1 the grammar prints MEDI under an embedded link's
    // FORM and TYPE under the record's; neither has a phrase, so one is reported. The FORM of a record's FILE is a level 2 line, an
    // embedded link's is deeper, so the level tells them apart.
    // The medium hangs on the FORM line and its phrase on the medium, so without the line above each has no form.
    private static void WriteFileFormat(MultimediaFile file, WriteScope scope)
    {
        var line = scope.Line(file.Format);
        if (file.Format is null)
        {
            if (file.Medium is not null)
            {
                scope.NotWritable("MultimediaFile.Medium");
            }

            if (file.MediumPhrase is not null)
            {
                scope.NotWritable("MultimediaFile.MediumPhrase");
            }

            return;
        }

        if (!line.IsWritten)
        {
            return;
        }

        if (file.Medium is not { } medium)
        {
            if (file.MediumPhrase is not null)
            {
                scope.NotWritable("MultimediaFile.MediumPhrase");
            }

            return;
        }

        var mediumTag = scope.Context.Versions == GedcomVersions.V70 || scope.Level > 2 ? "MEDI" : "TYPE";
        var leaf = line.Leaf(mediumTag, medium.Raw);
        CommonMaps.WritePhrase(scope, leaf, file.MediumPhrase);
    }

    /// <summary>Returns whether <see cref="MapFileFormat"/> reads all of <paramref name="form"/> rather than keep it whole as an extension.</summary>
    internal static bool FileHoldsFormat(GedcomStructure form, GedcomVersions versions) =>
        !GivesTheMediumTwice(form) && MediumPartsMap.AcceptsAsLeaves(form, "FORM", versions);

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

        // 7.0 NOTE: the inline notes, with their text on the line.
        internal static readonly ChildWriter<T> WriteInline = static (owner, scope) =>
        {
            if (owner.NotesOrNull is not { } notes)
            {
                return;
            }

            for (var i = 0; i < notes.Count; i++)
            {
                var note = scope.Context.Entry(notes, i, owner, nameof(owner.Notes));
                if (note.SharedNoteXref is null)
                {
                    scope.ListElement(notes, i, note.Text, NoteMap);
                }
            }
        };

        // 7.0 SNOTE: the pointers to shared notes.
        internal static readonly ChildWriter<T> WriteShared = static (owner, scope) =>
        {
            if (owner.NotesOrNull is not { } notes)
            {
                return;
            }

            for (var i = 0; i < notes.Count; i++)
            {
                var note = scope.Context.Entry(notes, i, owner, nameof(owner.Notes));
                if (note.SharedNoteXref is { } xref)
                {
                    scope.ListElement(notes, i, xref, NoteMap, isPointer: true);
                }
            }
        };

        // 5.5.1 NOTE: a pointer or the text, whichever the note holds.
        internal static readonly ChildWriter<T> WriteAny = static (owner, scope) =>
        {
            if (owner.NotesOrNull is not { } notes)
            {
                return;
            }

            for (var i = 0; i < notes.Count; i++)
            {
                var note = scope.Context.Entry(notes, i, owner, nameof(owner.Notes));
                scope.ListElement(notes, i, note.SharedNoteXref ?? note.Text, NoteMap, isPointer: note.SharedNoteXref is not null, oneRule: true);
            }
        };
    }

    private static class CitationRules<T>
        where T : GedcomElement, ICitationOwner
    {
        internal static readonly ChildMapper<T> MapCitation = static (owner, child, scope) =>
            owner.Citations.Add(NoteCitationMediaMaps.MapCitation(child, scope));

        // 7.0: pointers only. A citation with no xref (a 5.5.1 inline one) has no 7.0 form, so it is reported (Ruling 5).
        internal static readonly ChildWriter<T> WritePointers = static (owner, scope) =>
        {
            if (owner.CitationsOrNull is not { } citations)
            {
                return;
            }

            for (var i = 0; i < citations.Count; i++)
            {
                var citation = scope.Context.Entry(citations, i, owner, nameof(owner.Citations));
                if (citation.SourceXref is { } xref)
                {
                    scope.ListElement(citations, i, xref, CitationMap, isPointer: true, oneRule: true);
                }
                else
                {
                    scope.Report(GedcomDiagnosticCode.NotWrittenInVersion);
                }
            }
        };

        // 5.5.1: a pointer, or the inline form with its description on the line.
        internal static readonly ChildWriter<T> WriteAny = static (owner, scope) =>
        {
            if (owner.CitationsOrNull is not { } citations)
            {
                return;
            }

            for (var i = 0; i < citations.Count; i++)
            {
                var citation = scope.Context.Entry(citations, i, owner, nameof(owner.Citations));
                scope.ListElement(citations, i, citation.SourceXref ?? citation.InlineDescription, CitationMap, isPointer: citation.SourceXref is not null, oneRule: true);
            }
        };
    }

    private static class MediaRules<T>
        where T : GedcomElement, IMediaOwner
    {
        internal static readonly ChildMapper<T> MapLink = static (owner, child, scope) => owner.Media.Add(NoteCitationMediaMaps.MapLink(child, scope));

        // 7.0: pointers only. A link with no xref (a 5.5.1 embedded one) has no 7.0 form, so it is reported (Ruling 5).
        internal static readonly ChildWriter<T> WritePointers = static (owner, scope) =>
        {
            if (owner.MediaOrNull is not { } links)
            {
                return;
            }

            for (var i = 0; i < links.Count; i++)
            {
                var link = scope.Context.Entry(links, i, owner, nameof(owner.Media));
                if (link.MultimediaXref is { } xref)
                {
                    scope.ListElement(links, i, xref, MediaLinkMap, isPointer: true, oneRule: true);
                }
                else
                {
                    scope.Report(GedcomDiagnosticCode.NotWrittenInVersion);
                }
            }
        };

        // 5.5.1: a pointer, or the embedded form (no value on the line).
        internal static readonly ChildWriter<T> WriteAny = static (owner, scope) =>
        {
            if (owner.MediaOrNull is not { } links)
            {
                return;
            }

            for (var i = 0; i < links.Count; i++)
            {
                var link = scope.Context.Entry(links, i, owner, nameof(owner.Media));
                scope.ListElement(links, i, link.MultimediaXref, MediaLinkMap, isPointer: link.MultimediaXref is not null, oneRule: true);
            }
        };
    }
}
