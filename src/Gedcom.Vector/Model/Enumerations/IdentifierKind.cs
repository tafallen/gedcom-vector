namespace Gedcom.Vector.Model;

/// <summary>The tag of an identifier structure.</summary>
public enum IdentifierKind
{
    /// <summary>Tag <c>REFN</c>: user reference number.</summary>
    Refn,

    /// <summary>Tag <c>UID</c>: globally unique identifier (7.0).</summary>
    Uid,

    /// <summary>Tag <c>EXID</c>: external identifier (7.0).</summary>
    Exid,

    /// <summary>Tag <c>RIN</c>: automated record id (5.5.1).</summary>
    Rin,

    /// <summary>Tag <c>AFN</c>: ancestral file number (5.5.1).</summary>
    Afn,

    /// <summary>Tag <c>RFN</c>: permanent record file number (5.5.1).</summary>
    Rfn,
}
