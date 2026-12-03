namespace Gedcom.Vector.Model;

/// <summary>
/// A model element that holds name pieces (<c>NPFX</c>, <c>GIVN</c>, <c>NICK</c>, <c>SPFX</c>, <c>SURN</c>,
/// <c>NSFX</c>), so the owners share one set of mapping rules. Internal: it exists for the mapper, not as public API.
/// </summary>
internal interface INamePiecesOwner
{
    /// <summary>Gets the pieces, created on first use.</summary>
    NamePieces Pieces { get; }

    /// <summary>Gets the pieces, or null when none were set, so writing allocates nothing.</summary>
    NamePieces? PiecesOrNull { get; }
}
