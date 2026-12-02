namespace Gedcom.Vector.Model;

/// <summary>
/// The contact details that follow an address: the <c>PHON</c>, <c>EMAIL</c>, <c>FAX</c> and <c>WWW</c> structures
/// (7.0 <c>PHON</c>, <c>EMAIL</c>, <c>FAX</c>, <c>WWW</c>; part of the 5.5.1 <c>ADDRESS_STRUCTURE</c>). A grouping of
/// values, not an element: its structures' order and extensions belong to the owning element. Each list is created on
/// first access.
/// </summary>
public sealed class Contact
{
    private List<string>? _phones;
    private List<string>? _emails;
    private List<string>? _faxes;
    private List<string>? _webPages;

    /// <summary>Gets the phone numbers (<c>PHON</c>), in file order. The list is created on first access.</summary>
    public List<string> Phones => _phones ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? PhonesOrNull => _phones;

    /// <summary>Gets the email addresses (<c>EMAIL</c>), in file order. The list is created on first access.</summary>
    public List<string> Emails => _emails ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? EmailsOrNull => _emails;

    /// <summary>Gets the fax numbers (<c>FAX</c>), in file order. The list is created on first access.</summary>
    public List<string> Faxes => _faxes ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? FaxesOrNull => _faxes;

    /// <summary>Gets the web page addresses (<c>WWW</c>), in file order. The list is created on first access.</summary>
    public List<string> WebPages => _webPages ??= [];

    /// <summary>Gets the list, or null when it has not been created.</summary>
    internal List<string>? WebPagesOrNull => _webPages;
}
