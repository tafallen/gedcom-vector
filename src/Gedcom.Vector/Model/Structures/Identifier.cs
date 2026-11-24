namespace Gedcom.Vector.Model;

/// <summary>An identifier of a record: <c>REFN</c>, <c>UID</c>, <c>EXID</c> (7.0 <c>REFN</c>, <c>UID</c>, <c>EXID</c>) or the 5.5.1 <c>RIN</c>, <c>AFN</c> and <c>RFN</c>.</summary>
public sealed class Identifier : GedcomElement
{
    /// <summary>
    /// Gets or sets the identifier's tag: <c>REFN</c>, <c>UID</c>, <c>EXID</c> (7.0 <c>REFN</c>, <c>UID</c>,
    /// <c>EXID</c>) or the 5.5.1 <c>RIN</c>, <c>AFN</c> and <c>RFN</c> (<c>g551-RIN</c>, <c>g551-AFN</c>,
    /// <c>g551-RFN</c>).
    /// </summary>
    public IdentifierKind Kind { get; set; }

    /// <summary>
    /// Gets or sets the identifier itself, the payload of its <c>REFN</c>, <c>UID</c>, <c>EXID</c>, <c>RIN</c>,
    /// <c>AFN</c> or <c>RFN</c> line.
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    /// Gets or sets what kind of identifier it is: the <c>REFN.TYPE</c> text (7.0 <c>TYPE</c>) or the 7.0
    /// <c>EXID.TYPE</c> URI of the issuing authority (7.0 <c>EXID-TYPE</c>).
    /// </summary>
    public string? Type { get; set; }
}
