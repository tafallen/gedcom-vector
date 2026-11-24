namespace Gedcom.Vector.Model;

/// <summary>A postal address, the <c>ADDR</c> structure (7.0 <c>ADDR</c>, 5.5.1 <c>ADDRESS_STRUCTURE</c>).</summary>
public sealed class Address : GedcomElement
{
    /// <summary>Gets or sets the whole address as text, the <c>ADDR</c> payload, its lines joined by <c>\n</c>.</summary>
    public string? Text { get; set; }

    /// <summary>Gets or sets the first address line (<c>ADR1</c>, 7.0 <c>ADR1</c>).</summary>
    public string? Line1 { get; set; }

    /// <summary>Gets or sets the second address line (<c>ADR2</c>, 7.0 <c>ADR2</c>).</summary>
    public string? Line2 { get; set; }

    /// <summary>Gets or sets the third address line (<c>ADR3</c>, 7.0 <c>ADR3</c>).</summary>
    public string? Line3 { get; set; }

    /// <summary>Gets or sets the city (<c>CITY</c>, 7.0 <c>CITY</c>).</summary>
    public string? City { get; set; }

    /// <summary>Gets or sets the state or province (<c>STAE</c>, 7.0 <c>STAE</c>).</summary>
    public string? State { get; set; }

    /// <summary>Gets or sets the postal code (<c>POST</c>, 7.0 <c>POST</c>).</summary>
    public string? PostalCode { get; set; }

    /// <summary>Gets or sets the country (<c>CTRY</c>, 7.0 <c>CTRY</c>).</summary>
    public string? Country { get; set; }
}
