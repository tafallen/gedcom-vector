namespace Gedcom.Vector.Model;

/// <summary>
/// The kind of a name variant (<see cref="NameVariant"/>) or place name variant (<see cref="PlaceVariant"/>): the 5.5.1
/// <c>FONE</c> and <c>ROMN</c> structures, or the 7.0 <c>TRAN</c> translation.
/// </summary>
public enum NameVariantKind
{
    /// <summary>Tag <c>FONE</c>: phonetic variation (5.5.1).</summary>
    Phonetic,

    /// <summary>Tag <c>ROMN</c>: romanised variation (5.5.1).</summary>
    Romanised,

    /// <summary>Tag <c>TRAN</c>: translation or transliteration (7.0).</summary>
    Translation,
}
