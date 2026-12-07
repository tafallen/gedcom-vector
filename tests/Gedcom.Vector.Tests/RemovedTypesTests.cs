using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests;

public class RemovedTypesTests
{
    // The removed list of spec 6.7, and the two 1.x parsers.
    private static readonly string[] Removed =
    [
        "PersonRecord", "FamilyRecord", "EventRecord", "FamTreeEventType", "MediaReferenceRecord", "UnparsedRecord",
        "GedcomParseResult", "PersonSex", "StreamingGedcomParser", "Utf8GedcomParser",
    ];

    [Fact]
    public void NoLegacyTypeRemains()
    {
        // GetTypes includes the non-public and nested types.
        var found = typeof(GedcomDocument).Assembly.GetTypes()
            .Where(t => Removed.Contains(t.Name, StringComparer.Ordinal)
                || (t.Namespace + ".").StartsWith("Gedcom.Vector.Legacy.", StringComparison.Ordinal))
            .Select(t => t.FullName);

        Assert.Empty(found);
    }

    [Fact]
    public void TheStringPoolIsInternal() => Assert.False(typeof(GedcomStringPool).IsPublic);
}
