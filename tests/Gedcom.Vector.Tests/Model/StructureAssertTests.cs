using Gedcom.Vector.Model;
using Xunit;
using Xunit.Sdk;

namespace Gedcom.Vector.Tests.Model;

public class StructureAssertTests
{
    private static string Failure(GedcomStructure expected, GedcomStructure actual) =>
        Assert.Throws<XunitException>(() => StructureAssert.Equal(expected, actual)).Message;

    [Fact]
    public void EqualTreesPass()
    {
        StructureAssert.Equal(
            new GedcomStructure { Tag = "INDI", Xref = "@I1@", Children = { new GedcomStructure { Tag = "NAME", Value = "x" } } },
            new GedcomStructure { Tag = "INDI", Xref = "@I1@", Children = { new GedcomStructure { Tag = "NAME", Value = "x" } } });
    }

    [Fact]
    public void ReportsTagDifferenceNamingBothTags()
    {
        var message = Failure(new GedcomStructure { Tag = "INDI" }, new GedcomStructure { Tag = "FAM" });

        Assert.Contains("Tag differs", message, StringComparison.Ordinal);
        Assert.Contains("INDI", message, StringComparison.Ordinal);
        Assert.Contains("FAM", message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsXrefDifference()
    {
        var message = Failure(new GedcomStructure { Tag = "INDI", Xref = "@I1@" }, new GedcomStructure { Tag = "INDI", Xref = "@I2@" });

        Assert.Contains("Xref differs", message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsPointerFlagDifference()
    {
        var message = Failure(
            new GedcomStructure { Tag = "FAMC", Value = "@F1@", ValueIsPointer = true },
            new GedcomStructure { Tag = "FAMC", Value = "@F1@" });

        Assert.Contains("ValueIsPointer differs", message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsExtensionUriDifference()
    {
        var message = Failure(
            new GedcomStructure { Tag = "_X", ExtensionUri = "https://a.example/x" },
            new GedcomStructure { Tag = "_X" });

        Assert.Contains("ExtensionUri differs", message, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsChildCountDifference()
    {
        var message = Failure(
            new GedcomStructure { Tag = "INDI", Children = { new GedcomStructure { Tag = "NAME" } } },
            new GedcomStructure { Tag = "INDI" });

        Assert.Contains("Child count differs (expected 1, actual 0)", message, StringComparison.Ordinal);
    }
}
