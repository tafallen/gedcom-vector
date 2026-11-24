namespace Gedcom.Vector.Model;

/// <summary>
/// The file header, the <c>HEAD</c> record (7.0 <c>HEAD</c>, 5.5.1 <c>HEADER</c>). It is an element, not a
/// <see cref="GedcomRecord"/>: it has no cross-reference identifier, identifiers, change date or record notes.
/// <see cref="GedcomElement.SourceOrder"/> is the index of the <c>HEAD</c> among the file's level-0 records.
/// </summary>
public sealed class Header : GedcomElement
{
    /// <summary>Gets or sets the system that wrote the file (<c>SOUR</c>, 7.0 <c>HEAD-SOUR</c>, 5.5.1 <c>APPROVED_SYSTEM_ID</c>), or null when the header has none.</summary>
    public HeaderSource? SourceSystem { get; set; }

    /// <summary>Gets or sets the system the file is meant for (<c>DEST</c>, 7.0 <c>DEST</c>).</summary>
    public string? Destination { get; set; }

    /// <summary>Gets or sets the date the file was transmitted, with its <c>TIME</c> (<c>DATE</c>, 7.0 <c>HEAD-DATE</c>).</summary>
    public GedcomDate? TransmissionDate { get; set; }

    /// <summary>Gets or sets the submitter the file names, verbatim including the <c>@</c> delimiters (<c>SUBM</c>, 7.0 <c>SUBM</c>; <c>@VOID@</c> allowed).</summary>
    public string? SubmitterXref { get; set; }

    /// <summary>Gets or sets the submission the file names, verbatim including the <c>@</c> delimiters (5.5.1 <c>SUBN</c>, <c>g551-HEAD-SUBN</c>).</summary>
    public string? SubmissionXref { get; set; }

    /// <summary>Gets or sets the name of the file as written (5.5.1 <c>FILE</c>, <c>g551-HEAD-FILE</c>).</summary>
    public string? FileName { get; set; }

    /// <summary>Gets or sets the copyright notice of the file (<c>COPR</c>, 7.0 <c>COPR</c>).</summary>
    public string? Copyright { get; set; }

    /// <summary>Gets or sets the GEDCOM version as written (<c>GEDC.VERS</c>, 7.0 <c>GEDC-VERS</c>). It is the text, not the detected <see cref="GedcomDocument.SourceVersion"/>.</summary>
    public string? GedcomVersion { get; set; }

    /// <summary>Gets or sets the GEDCOM form (5.5.1 <c>GEDC.FORM</c>, <c>g551-GEDC-FORM</c>), such as <c>LINEAGE-LINKED</c>.</summary>
    public string? GedcomForm { get; set; }

    /// <summary>
    /// Gets or sets the version of the GEDCOM form (<c>GEDC.FORM.VERS</c>, written by 5.5.5 exporters). The 5.5.1 table
    /// has no <c>VERS</c> under <c>FORM</c>, so the mapper leaves this null and keeps a <c>GEDC</c> that has one whole as
    /// an extension of the header (Ruling 2).
    /// </summary>
    public string? GedcomFormVersion { get; set; }

    /// <summary>Gets or sets the character set (5.5.1 <c>CHAR</c>, <c>g551-CHAR</c>), such as <c>UTF-8</c>.</summary>
    public string? CharacterSet { get; set; }

    /// <summary>Gets or sets the version of the character set (5.5.1 <c>CHAR.VERS</c>, <c>g551-CHAR-VERS</c>).</summary>
    public string? CharacterSetVersion { get; set; }

    /// <summary>Gets or sets the default language of the file (<c>LANG</c>, 7.0 <c>HEAD-LANG</c>).</summary>
    public string? Language { get; set; }

    /// <summary>Gets or sets the default place hierarchy (<c>PLAC.FORM</c>, 7.0 <c>HEAD-PLAC-FORM</c>), such as <c>City, State, Country</c>.</summary>
    public string? PlaceForm { get; set; }

    /// <summary>
    /// Gets or sets the note on the header: the 5.5.1 <c>NOTE</c> text, or the 7.0 <c>NOTE</c> or <c>SNOTE</c> (they share
    /// the one slot, <c>{0:1}</c> each; a second one is kept as an extension).
    /// </summary>
    public NoteStructure? Note { get; set; }

    /// <summary>Gets the extension tag definitions (7.0 <c>SCHMA.TAG</c>), in file order; empty when the <c>SCHMA</c> is absent or kept whole as an extension.</summary>
    public List<SchemaTag> Schema { get; } = [];
}
