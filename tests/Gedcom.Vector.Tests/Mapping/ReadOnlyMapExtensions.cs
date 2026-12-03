using Gedcom.Vector.Parsing.Mapping;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>
/// Adds a rule to a probe map that only the read tests use: every rule of an element map needs a writer, and these
/// probes never write, so theirs writes nothing.
/// </summary>
internal static class ReadOnlyMapExtensions
{
    internal static StructureMap<T> AddRead<T>(
        this StructureMap<T> map,
        string tag,
        string typeId,
        GedcomVersions versions,
        ChildMapper<T> read,
        bool single = false,
        PointerShape pointer = PointerShape.None,
        RecordKind? target = null,
        string[]? under = null,
        bool takesXref = false,
        bool overflowsToList = false)
        where T : class =>
        map.Add(tag, typeId, versions, read, single, pointer, target, under, takesXref, overflowsToList, write: static (_, _) => { });
}
