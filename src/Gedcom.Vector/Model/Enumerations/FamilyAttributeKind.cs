namespace Gedcom.Vector.Model;

/// <summary>The tag of a family attribute structure (7.0 <c>FAMILY_ATTRIBUTE_STRUCTURE</c>).</summary>
public enum FamilyAttributeKind
{
    /// <summary>Tag <c>NCHI</c>: count of children.</summary>
    ChildCount,

    /// <summary>Tag <c>RESI</c>: residence.</summary>
    Residence,

    /// <summary>Tag <c>FACT</c>: a generic fact, typed by its <c>TYPE</c>.</summary>
    Fact,
}
