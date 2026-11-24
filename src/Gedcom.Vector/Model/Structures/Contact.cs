namespace Gedcom.Vector.Model;

/// <summary>
/// The contact details that follow an address: the <c>PHON</c>, <c>EMAIL</c>, <c>FAX</c> and <c>WWW</c> structures
/// (7.0 <c>PHON</c>, <c>EMAIL</c>, <c>FAX</c>, <c>WWW</c>; part of the 5.5.1 <c>ADDRESS_STRUCTURE</c>). A grouping of
/// values, not an element: its structures' order and extensions belong to the owning element.
/// </summary>
public sealed class Contact
{
    /// <summary>Gets the phone numbers (<c>PHON</c>), in file order.</summary>
    public List<string> Phones { get; } = [];

    /// <summary>Gets the email addresses (<c>EMAIL</c>), in file order.</summary>
    public List<string> Emails { get; } = [];

    /// <summary>Gets the fax numbers (<c>FAX</c>), in file order.</summary>
    public List<string> Faxes { get; } = [];

    /// <summary>Gets the web page addresses (<c>WWW</c>), in file order.</summary>
    public List<string> WebPages { get; } = [];
}
