using System;
using Gedcom.Vector.Model;

namespace Gedcom.Vector;

/// <summary>Creates a <see cref="GedcomTreeContext"/> from a <see cref="GedcomDocument"/>.</summary>
public static class GedcomTreeContextExtensions
{
    /// <summary>Indexes <paramref name="document"/> for relationship queries and consistent edits.</summary>
    /// <param name="document">The document to index. The context keeps it and edits it in place.</param>
    /// <returns>A new context over <paramref name="document"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    public static GedcomTreeContext ToContext(this GedcomDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new GedcomTreeContext(document);
    }
}
