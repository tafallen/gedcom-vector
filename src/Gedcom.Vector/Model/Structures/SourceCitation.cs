namespace Gedcom.Vector.Model;

/// <summary>
/// A citation of a source, the <c>SOUR</c> substructure (7.0 <c>SOUR</c>, 5.5.1 <c>SOURCE_CITATION</c>): a pointer to a
/// source record or, in 5.5.1 only, an inline description of a source with no record.
/// </summary>
public sealed class SourceCitation : GedcomElement, INoteOwner, IMediaOwner
{
    /// <summary>
    /// Gets or sets the cited source record, verbatim including the <c>@</c> delimiters (<c>@VOID@</c> allowed in 7.0);
    /// null for a 5.5.1 inline citation.
    /// </summary>
    public string? SourceXref { get; set; }

    /// <summary>
    /// Gets or sets the description of the source of a 5.5.1 inline citation, the <c>SOUR</c> text payload
    /// (<c>SOURCE_DESCRIPTION</c>) with its <c>CONC</c> and <c>CONT</c> lines folded in; null for a pointer citation.
    /// </summary>
    public string? InlineDescription { get; set; }

    /// <summary>Gets the extracts of a 5.5.1 inline citation (<c>TEXT</c>, 5.5.1 <c>TEXT_FROM_SOURCE</c>), directly under <c>SOUR</c>.</summary>
    public List<SourceText> InlineTexts { get; } = [];

    /// <summary>Gets or sets where in the source the cited information is (<c>PAGE</c>, 7.0 <c>PAGE</c>, 5.5.1 <c>WHERE_WITHIN_SOURCE</c>).</summary>
    public string? Page { get; set; }

    /// <summary>Gets or sets the data of the cited entry (<c>DATA</c>, 7.0 <c>SOUR-DATA</c>).</summary>
    public CitationData? Data { get; set; }

    /// <summary>Gets or sets the event the source records (<c>EVEN</c>, 7.0 <c>SOUR-EVEN</c>).</summary>
    public CitedEvent? EventCited { get; set; }

    /// <summary>Gets or sets the certainty assessment (<c>QUAY</c>, 7.0 <c>QUAY</c>, 5.5.1 <c>CERTAINTY_ASSESSMENT</c>).</summary>
    public GedcomEnumValue<DataQuality>? Quality { get; set; }

    /// <summary>Gets the notes on the citation (<c>NOTE</c> and the 7.0 <c>SNOTE</c>).</summary>
    public List<NoteStructure> Notes { get; } = [];

    /// <summary>Gets the multimedia linked to the citation (<c>OBJE</c>, 7.0 <c>OBJE</c>, 5.5.1 <c>MULTIMEDIA_LINK</c>).</summary>
    public List<MultimediaLink> Media { get; } = [];
}
