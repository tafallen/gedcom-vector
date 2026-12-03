namespace Gedcom.Vector.Model;

/// <summary>
/// A citation of a source, the <c>SOUR</c> substructure (7.0 <c>SOUR</c>, 5.5.1 <c>SOURCE_CITATION</c>): a pointer to a
/// source record or, in 5.5.1 only, an inline description of a source with no record. In 5.5.1 every child the table
/// lists under <c>SOUR</c> is mapped whichever form the citation has.
/// </summary>
public sealed class SourceCitation : GedcomElement, INoteOwner, IMediaOwner
{
    private List<SourceText>? _inlineTexts;
    private List<NoteStructure>? _notes;
    private List<MultimediaLink>? _media;

    /// <summary>
    /// Gets or sets the cited source record, verbatim including the <c>@</c> delimiters (<c>@VOID@</c> allowed in 7.0);
    /// null for a 5.5.1 inline citation.
    /// </summary>
    public string? SourceXref { get; set; }

    /// <summary>
    /// Gets or sets the description of the source of a 5.5.1 inline citation, the <c>SOUR</c> text payload
    /// (<c>SOURCE_DESCRIPTION</c>) with its <c>CONC</c> and <c>CONT</c> lines folded in; null for a pointer citation
    /// and for an inline <c>SOUR</c> line with no payload. A citation's other children (<c>PAGE</c>, <c>DATA</c>,
    /// <c>TEXT</c> and the rest) are mapped whichever form it has.
    /// </summary>
    public string? InlineDescription { get; set; }

    /// <summary>
    /// Gets the 5.5.1 extracts directly under <c>SOUR</c> (<c>TEXT</c>, 5.5.1 <c>TEXT_FROM_SOURCE</c>). The grammar gives
    /// them to the inline form, but the table lists them under the one <c>SOUR</c> id, so those of a 5.5.1 pointer
    /// citation are kept here too. Empty in 7.0, whose extracts are under <see cref="Data"/>. The list is created on
    /// first access.
    /// </summary>
    public List<SourceText> InlineTexts => _inlineTexts ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceText>? InlineTextsOrNull => _inlineTexts;

    /// <summary>Gets or sets where in the source the cited information is (<c>PAGE</c>, 7.0 <c>PAGE</c>, 5.5.1 <c>WHERE_WITHIN_SOURCE</c>).</summary>
    public string? Page { get; set; }

    /// <summary>Gets or sets the data of the cited entry (<c>DATA</c>, 7.0 <c>SOUR-DATA</c>).</summary>
    public CitationData? Data { get; set; }

    /// <summary>Gets or sets the event the source records (<c>EVEN</c>, 7.0 <c>SOUR-EVEN</c>).</summary>
    public CitedEvent? EventCited { get; set; }

    /// <summary>Gets or sets the certainty assessment (<c>QUAY</c>, 7.0 <c>QUAY</c>, 5.5.1 <c>CERTAINTY_ASSESSMENT</c>).</summary>
    public GedcomEnumValue<DataQuality>? Quality { get; set; }

    /// <summary>Gets the notes on the citation (<c>NOTE</c> and the 7.0 <c>SNOTE</c>). The list is created on first access.</summary>
    public List<NoteStructure> Notes => _notes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<NoteStructure>? NotesOrNull => _notes;

    /// <summary>
    /// Gets the multimedia linked to the citation (<c>OBJE</c>, 7.0 <c>OBJE</c>, 5.5.1 <c>MULTIMEDIA_LINK</c>). The list
    /// is created on first access.
    /// </summary>
    public List<MultimediaLink> Media => _media ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<MultimediaLink>? MediaOrNull => _media;

    List<NoteStructure>? INoteOwner.NotesOrNull => NotesOrNull;

    List<MultimediaLink>? IMediaOwner.MediaOrNull => MediaOrNull;
}
