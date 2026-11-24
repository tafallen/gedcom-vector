namespace Gedcom.Vector.Model;

/// <summary>An extension tag definition (7.0 <c>HEAD.SCHMA.TAG</c>, <c>TAG</c>): the payload <c>_TAG uri</c> split at its first space.</summary>
/// <param name="Tag">The extension tag, starting with <c>_</c>.</param>
/// <param name="Uri">The URI that defines the tag.</param>
public sealed record SchemaTag(string Tag, string Uri);
