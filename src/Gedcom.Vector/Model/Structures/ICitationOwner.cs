namespace Gedcom.Vector.Model;

/// <summary>
/// A model element that holds source citations (<c>SOUR</c>), so the owners share one set of mapping rules. Internal:
/// it exists for the mapper, not as public API.
/// </summary>
internal interface ICitationOwner
{
    /// <summary>Gets the citations, in file order.</summary>
    List<SourceCitation> Citations { get; }

    /// <summary>Gets the citations, or null when none was ever added: writing reads this so it creates no empty list.</summary>
    List<SourceCitation>? CitationsOrNull { get; }
}
