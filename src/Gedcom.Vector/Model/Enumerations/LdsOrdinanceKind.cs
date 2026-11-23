namespace Gedcom.Vector.Model;

/// <summary>The tag of an LDS ordinance structure.</summary>
public enum LdsOrdinanceKind
{
    /// <summary>Tag <c>BAPL</c>: LDS baptism.</summary>
    Bapl,

    /// <summary>Tag <c>CONL</c>: LDS confirmation.</summary>
    Conl,

    /// <summary>Tag <c>ENDL</c>: LDS endowment.</summary>
    Endl,

    /// <summary>Tag <c>INIL</c>: LDS initiatory (7.0).</summary>
    Inil,

    /// <summary>Tag <c>SLGC</c>: LDS sealing of a child to parents.</summary>
    Slgc,

    /// <summary>Tag <c>SLGS</c>: LDS sealing of a spouse.</summary>
    Slgs,
}
