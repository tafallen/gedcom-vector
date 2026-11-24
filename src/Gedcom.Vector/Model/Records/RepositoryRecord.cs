using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Model;

/// <summary>A repository, the <c>REPO</c> record (7.0 <c>record-REPO</c>, 5.5.1 <c>REPOSITORY_RECORD</c>).</summary>
public sealed class RepositoryRecord : GedcomRecord, IContactOwner
{
    /// <summary>Gets or sets the repository's name (<c>NAME</c>, 7.0 <c>NAME</c>).</summary>
    public string? Name { get; set; }

    /// <summary>Gets or sets the repository's address (<c>ADDR</c>), or null when the record has none.</summary>
    public Address? Address { get; set; }

    /// <summary>Gets or sets the repository's phones, emails, faxes and web pages, or null when the record has none.</summary>
    public Contact? Contact { get; set; }
}
