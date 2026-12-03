namespace Gedcom.Vector.Model;

/// <summary>A submitter, the <c>SUBM</c> record (7.0 <c>record-SUBM</c>, 5.5.1 <c>SUBMITTER_RECORD</c>).</summary>
public sealed class SubmitterRecord : GedcomRecord, IContactOwner, IMediaOwner
{
    private List<string>? _languages;
    private List<MultimediaLink>? _media;

    /// <summary>Gets or sets the submitter's name (<c>NAME</c>, 7.0 <c>NAME</c>).</summary>
    public string? Name { get; set; }

    /// <summary>Gets or sets the submitter's address (<c>ADDR</c>), or null when the record has none.</summary>
    public Address? Address { get; set; }

    /// <summary>Gets or sets the submitter's phones, emails, faxes and web pages, or null when the record has none.</summary>
    public Contact? Contact { get; set; }

    /// <summary>Gets the languages the submitter prefers (<c>LANG</c>, 7.0 <c>SUBM-LANG</c>), in file order. The list is created on first access.</summary>
    public List<string> Languages => _languages ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? LanguagesOrNull => _languages;

    /// <summary>
    /// Gets the multimedia linked to the submitter, such as a photograph (<c>OBJE</c>, 7.0 <c>OBJE</c>, 5.5.1
    /// <c>MULTIMEDIA_LINK</c>). The list is created on first access.
    /// </summary>
    public List<MultimediaLink> Media => _media ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<MultimediaLink>? MediaOrNull => _media;

    List<MultimediaLink>? IMediaOwner.MediaOrNull => MediaOrNull;
}
