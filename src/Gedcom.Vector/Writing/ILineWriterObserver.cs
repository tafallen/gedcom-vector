using Gedcom.Vector.Model;

namespace Gedcom.Vector.Writing;

/// <summary>Receives the conditions a <see cref="GedcomLineWriter"/> tolerates and reports instead of throwing.</summary>
internal interface ILineWriterObserver
{
    /// <summary>A line could not be folded within the maximum line length and was written longer.</summary>
    void LineLengthExceeded();

    /// <summary>A structure has its pointer flag set on a value that is not pointer-shaped; it is written as text.</summary>
    /// <param name="structure">The structure.</param>
    void PointerFlagOnText(GedcomStructure structure);
}
