namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>The GEDCOM versions a <see cref="ChildRule"/> applies to.</summary>
[Flags]
internal enum GedcomVersions
{
    /// <summary>GEDCOM 5.5.1 (and the 5.5 and 5.5.5 files read as 5.5.1).</summary>
    V551 = 1,

    /// <summary>GEDCOM 7.0.</summary>
    V70 = 2,

    /// <summary>Both versions.</summary>
    Both = V551 | V70,
}
