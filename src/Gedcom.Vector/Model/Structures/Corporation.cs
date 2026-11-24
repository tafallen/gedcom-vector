namespace Gedcom.Vector.Model;

/// <summary>The corporation that makes the system that wrote the file (<c>HEAD.SOUR.CORP</c>, 7.0 <c>CORP</c>).</summary>
public sealed class Corporation : GedcomElement, IContactOwner
{
    /// <summary>Gets or sets the corporation's name (the <c>CORP</c> payload).</summary>
    public string? Name { get; set; }

    /// <summary>Gets or sets the corporation's address (<c>ADDR</c>), or null when absent.</summary>
    public Address? Address { get; set; }

    /// <summary>Gets or sets the corporation's phones, emails, faxes and web pages, or null when it has none.</summary>
    public Contact? Contact { get; set; }
}
