namespace Gedcom.Vector.Model;

/// <summary>
/// A variant of a place name: the 7.0 translation (<c>TRAN</c>, 7.0 <c>PLAC-TRAN</c>) or the 5.5.1 phonetic (<c>FONE</c>)
/// or romanised (<c>ROMN</c>) variation (5.5.1 <c>PLACE_PHONETIC_VARIATION</c>, <c>PLACE_ROMANIZED_VARIATION</c>).
/// </summary>
public sealed class PlaceVariant : GedcomElement
{
    /// <summary>Gets or sets which structure the variant was read from.</summary>
    public NameVariantKind Kind { get; set; }

    /// <summary>
    /// Gets or sets the method of the 5.5.1 phonetic or romanised variation (<c>TYPE</c>, 5.5.1 <c>g551-FONE-TYPE</c> or
    /// <c>g551-ROMN-TYPE</c>), such as <c>kana</c> or <c>pinyin</c>; null for a 7.0 translation.
    /// </summary>
    public string? Method { get; set; }

    /// <summary>Gets or sets the language of the 7.0 translation (<c>LANG</c>, 7.0 <c>LANG</c>); null for a 5.5.1 variation.</summary>
    public string? Language { get; set; }

    /// <summary>Gets or sets the variant place name, the payload of its <c>TRAN</c>, <c>FONE</c> or <c>ROMN</c> line.</summary>
    public string? Name { get; set; }
}
