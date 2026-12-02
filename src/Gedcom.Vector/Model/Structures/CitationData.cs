namespace Gedcom.Vector.Model;

/// <summary>The data of a citation, the <c>DATA</c> structure under <c>SOUR</c> (7.0 <c>SOUR-DATA</c>).</summary>
public sealed class CitationData : GedcomElement
{
    private List<SourceText>? _texts;

    /// <summary>
    /// Gets or sets the date the cited entry was recorded (<c>DATE</c>, 7.0 <c>DATE</c>, 5.5.1 <c>ENTRY_RECORDING_DATE</c>),
    /// with its 7.0 <c>TIME</c> and <c>PHRASE</c>.
    /// </summary>
    public GedcomDate? Date { get; set; }

    /// <summary>
    /// Gets the extracts of the cited entry (<c>TEXT</c>, 7.0 <c>TEXT</c>, 5.5.1 <c>TEXT_FROM_SOURCE</c>). The list is
    /// created on first access.
    /// </summary>
    public List<SourceText> Texts => _texts ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<SourceText>? TextsOrNull => _texts;
}
