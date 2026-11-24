namespace Gedcom.Vector.Model;

/// <summary>
/// A model element that holds an address and its contact details: in the 7.0 grammar <c>ADDR</c> is always followed by
/// <c>PHON</c>, <c>EMAIL</c>, <c>FAX</c> and <c>WWW</c>, so the owners share one set of mapping rules. Internal: it
/// exists for the mapper, not as public API.
/// </summary>
internal interface IContactOwner
{
    /// <summary>Gets or sets the address (<c>ADDR</c>).</summary>
    Address? Address { get; set; }

    /// <summary>Gets or sets the phones, emails, faxes and web pages, created on the first one.</summary>
    Contact? Contact { get; set; }
}
