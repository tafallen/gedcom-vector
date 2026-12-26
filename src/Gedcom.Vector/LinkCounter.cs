using Gedcom.Vector.Model;

namespace Gedcom.Vector;

/// <summary>Counts the pointers to one xref in the typed model of a document. Those in extensions do not count.</summary>
/// <param name="xref">The xref to count the pointers to.</param>
internal sealed class LinkCounter(string xref) : ModelWalker
{
    /// <summary>Gets the number of pointers seen so far.</summary>
    public int Count { get; private set; }

    /// <inheritdoc/>
    protected override void VisitPointer(string? pointer)
    {
        if (pointer == xref)
        {
            Count++;
        }
    }
}
