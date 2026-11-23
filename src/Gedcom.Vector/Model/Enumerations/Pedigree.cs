namespace Gedcom.Vector.Model;

/// <summary>The relationship of a child to a family, the payload of <c>FAMC.PEDI</c> (7.0 <c>enumset-pedi</c>).</summary>
public enum Pedigree
{
    /// <summary>Tag <c>ADOPTED</c>: adopted by the parents.</summary>
    Adopted,

    /// <summary>Tag <c>BIRTH</c>: born to the parents.</summary>
    Birth,

    /// <summary>Tag <c>FOSTER</c>: fostered by the parents.</summary>
    Foster,

    /// <summary>Tag <c>SEALING</c>: sealed to the parents (LDS).</summary>
    Sealing,

    /// <summary>Tag <c>OTHER</c>: another relationship.</summary>
    Other,
}
