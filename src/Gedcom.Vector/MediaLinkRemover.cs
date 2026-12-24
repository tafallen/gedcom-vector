using System.Collections.Generic;
using Gedcom.Vector.Model;

namespace Gedcom.Vector;

/// <summary>Removes every link to one multimedia record from a document. Pointers in extensions stay.</summary>
/// <param name="xref">The xref of the multimedia record.</param>
internal sealed class MediaLinkRemover(string xref) : ModelWalker
{
    /// <inheritdoc/>
    protected override void VisitMedia(List<MultimediaLink> links)
    {
        // Most lists do not name the record.
        var found = false;
        foreach (var link in links)
        {
            if (link?.MultimediaXref == xref)
            {
                found = true;
                if (link.Embedded is not null)
                {
                    // The files are the link's own, so it stays and only loses its pointer.
                    link.MultimediaXref = null;
                }
            }
        }

        if (found)
        {
            links.RemoveAll(link => link?.MultimediaXref == xref);
        }
    }
}
