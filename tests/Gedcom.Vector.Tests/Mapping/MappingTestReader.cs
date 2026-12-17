using System.Text;
using Gedcom.Vector.Parsing;

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>Reads a record body wrapped in a minimal header and trailer, with line and model accounting on.</summary>
internal static class MappingTestReader
{
    /// <summary>The number of lines the header adds before <c>body</c> for <paramref name="version"/>.</summary>
    public static int HeaderLines(GedcomSpecVersion version) => version == GedcomSpecVersion.Gedcom70 ? 3 : 5;

    /// <summary>
    /// Reads <paramref name="body"/> (level-0 records, each line ending with a line feed) after a minimal header for
    /// <paramref name="version"/> and before <c>0 TRLR</c>. When <paramref name="assertAccounted"/> is set, asserts
    /// that every structure is accounted for. <paramref name="valueChecks"/> sets when the value checks run (the read's
    /// default when null).
    /// </summary>
    public static GedcomReadResult Read(string body, GedcomSpecVersion version, bool assertAccounted = true, GedcomValueChecks? valueChecks = null)
    {
        var header = version == GedcomSpecVersion.Gedcom70
            ? "0 HEAD\n1 GEDC\n2 VERS 7.0\n"
            : "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 CHAR UTF-8\n";
        var text = header + body + "0 TRLR\n";

        GedcomReadResult result;
        using (var stream = new MemoryStream(new UTF8Encoding(false).GetBytes(text), writable: false))
        {
            result = GedcomDocumentReader.Read(stream, new GedcomReadOptions { RecordLineAccounting = true, ValueChecks = valueChecks ?? new GedcomReadOptions().ValueChecks });
        }

        if (assertAccounted)
        {
            ModelAssert.FullyAccounted(result);
        }

        return result;
    }
}
