namespace Gedcom.Vector.Model;

/// <summary>
/// The part of an image a multimedia link shows, the 7.0 <c>CROP</c> structure, in pixels. A value whose payload is not
/// a non-negative integer stays unset and its structure is kept as an extension (Ruling 4).
/// </summary>
public sealed class Crop : GedcomElement
{
    /// <summary>Gets or sets the top edge (<c>TOP</c>, 7.0 <c>TOP</c>).</summary>
    public int? Top { get; set; }

    /// <summary>Gets or sets the left edge (<c>LEFT</c>, 7.0 <c>LEFT</c>).</summary>
    public int? Left { get; set; }

    /// <summary>Gets or sets the height (<c>HEIGHT</c>, 7.0 <c>HEIGHT</c>).</summary>
    public int? Height { get; set; }

    /// <summary>Gets or sets the width (<c>WIDTH</c>, 7.0 <c>WIDTH</c>).</summary>
    public int? Width { get; set; }
}
