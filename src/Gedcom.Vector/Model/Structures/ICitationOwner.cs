namespace Gedcom.Vector.Model;

/// <summary>
/// A model element that holds source citations (<c>SOUR</c>), so the owners share one set of mapping rules. Internal:
/// it exists for the mapper, not as public API.
/// </summary>
internal interface ICitationOwner
{
    /// <summary>Gets the citations, in file order.</summary>
    List<SourceCitation> Citations { get; }
}
