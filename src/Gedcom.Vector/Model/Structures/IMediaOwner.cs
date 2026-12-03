namespace Gedcom.Vector.Model;

/// <summary>
/// A model element that holds multimedia links (<c>OBJE</c>), so the owners share one set of mapping rules. Internal:
/// it exists for the mapper, not as public API.
/// </summary>
internal interface IMediaOwner
{
    /// <summary>Gets the multimedia links, in file order.</summary>
    List<MultimediaLink> Media { get; }

    /// <summary>Gets the multimedia links, or null when none was ever added: writing reads this so it creates no empty list.</summary>
    List<MultimediaLink>? MediaOrNull { get; }
}
