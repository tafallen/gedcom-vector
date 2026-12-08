using Gedcom.Vector.Model;

namespace Gedcom.Vector.Writing;

/// <summary>Receives the conditions a <see cref="GedcomLineWriter"/> tolerates and reports instead of throwing.</summary>
internal interface ILineWriterObserver
{
    /// <summary>A line could not be folded within the maximum line length and was written longer.</summary>
    /// <param name="structure">
    /// The structure whose line it is, when <see cref="GedcomLineWriter.WriteStructure"/> writes it; null for a line
    /// written with <see cref="GedcomLineWriter.WriteLine"/>.
    /// </param>
    void LineLengthExceeded(GedcomStructure? structure);

    /// <summary>A structure has its pointer flag set on a value that is not pointer-shaped; it is written as text.</summary>
    /// <param name="structure">The structure.</param>
    void PointerFlagOnText(GedcomStructure structure);

    /// <summary>The xref or the pointer of a structure written in 7.0 is one that 7.0 does not allow; it is written unchanged.</summary>
    /// <param name="structure">The structure.</param>
    void InvalidXref(GedcomStructure structure);
}
