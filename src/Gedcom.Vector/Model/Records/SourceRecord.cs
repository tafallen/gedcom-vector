namespace Gedcom.Vector.Model;

/// <summary>
/// A source, the <c>SOUR</c> record (7.0 <c>record-SOUR</c>, 5.5.1 <c>SOURCE_RECORD</c>): who made it, what it is called,
/// the extract kept from it, the repositories that hold it and its multimedia. Its notes, identifiers and change dates
/// are the <see cref="GedcomRecord"/> members.
/// </summary>
public sealed class SourceRecord : GedcomRecord, IMediaOwner
{
    private List<RepositoryCitation>? _repositoryCitations;
    private List<MultimediaLink>? _media;

    /// <summary>Gets or sets what the source covers (<c>DATA</c>, 7.0 <c>DATA</c>, 5.5.1 <c>SOURCE_RECORD_DATA</c>).</summary>
    public SourceData? Data { get; set; }

    /// <summary>Gets or sets the author (<c>AUTH</c>, 7.0 <c>AUTH</c>, 5.5.1 <c>SOURCE_ORIGINATOR</c>).</summary>
    public string? Author { get; set; }

    /// <summary>Gets or sets the title (<c>TITL</c>, 7.0 <c>TITL</c>, 5.5.1 <c>SOURCE_DESCRIPTIVE_TITLE</c>).</summary>
    public string? Title { get; set; }

    /// <summary>Gets or sets the short title (<c>ABBR</c>, 7.0 <c>ABBR</c>, 5.5.1 <c>SOURCE_FILED_BY_ENTRY</c>).</summary>
    public string? Abbreviation { get; set; }

    /// <summary>Gets or sets the publication facts (<c>PUBL</c>, 7.0 <c>PUBL</c>, 5.5.1 <c>SOURCE_PUBLICATION_FACTS</c>).</summary>
    public string? Publication { get; set; }

    /// <summary>Gets or sets the extract kept from the source (<c>TEXT</c>, 7.0 <c>TEXT</c>, 5.5.1 <c>TEXT_FROM_SOURCE</c>).</summary>
    public SourceText? Text { get; set; }

    /// <summary>
    /// Gets the repositories that hold the source (<c>REPO</c>, 7.0 <c>REPO</c>, 5.5.1 <c>SOURCE_REPOSITORY_CITATION</c>),
    /// in file order. The list is created on first access.
    /// </summary>
    public List<RepositoryCitation> RepositoryCitations => _repositoryCitations ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<RepositoryCitation>? RepositoryCitationsOrNull => _repositoryCitations;

    /// <summary>
    /// Gets the multimedia linked to the source (<c>OBJE</c>, 7.0 <c>OBJE</c>, 5.5.1 <c>MULTIMEDIA_LINK</c>). The list is
    /// created on first access.
    /// </summary>
    public List<MultimediaLink> Media => _media ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<MultimediaLink>? MediaOrNull => _media;

    List<MultimediaLink>? IMediaOwner.MediaOrNull => MediaOrNull;
}
