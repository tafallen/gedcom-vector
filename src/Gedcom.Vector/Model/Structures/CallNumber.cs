namespace Gedcom.Vector.Model;

/// <summary>
/// The call number of a source in a repository, the <c>CALN</c> structure (7.0 <c>CALN</c>, 5.5.1
/// <c>SOURCE_CALL_NUMBER</c>) under a <see cref="RepositoryCitation"/>. It is read as one value with its medium, so any
/// substructure other than the medium keeps the whole <c>CALN</c> as an extension of the citation.
/// </summary>
public sealed class CallNumber : GedcomElement
{
    /// <summary>Gets or sets the call number, the <c>CALN</c> payload.</summary>
    public string? Value { get; set; }

    /// <summary>Gets or sets the medium of the source (<c>MEDI</c>, 7.0 <c>MEDI</c>, 5.5.1 <c>SOURCE_MEDIA_TYPE</c>).</summary>
    public GedcomEnumValue<Medium>? Medium { get; set; }

    /// <summary>Gets or sets the free-text form of <see cref="Medium"/> (7.0 <c>MEDI.PHRASE</c>).</summary>
    public string? MediumPhrase { get; set; }
}
