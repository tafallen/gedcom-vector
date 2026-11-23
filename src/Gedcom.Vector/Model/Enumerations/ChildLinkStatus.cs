namespace Gedcom.Vector.Model;

/// <summary>The status of a child link, the payload of <c>FAMC.STAT</c> (7.0 <c>enumset-famc-stat</c>).</summary>
public enum ChildLinkStatus
{
    /// <summary>Tag <c>CHALLENGED</c>: the link has been challenged and not yet proven.</summary>
    Challenged,

    /// <summary>Tag <c>DISPROVEN</c>: the link has been disproven.</summary>
    Disproven,

    /// <summary>Tag <c>PROVEN</c>: the link has been proven.</summary>
    Proven,
}
