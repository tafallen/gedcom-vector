using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Model;

public class ValueTypeTests
{
    [Fact]
    public void DateRecordsCompareByValue()
    {
        var a = new GedcomDate("1 JAN 1900") { Phrase = "p", Time = new GedcomTime("10:00") };
        var b = new GedcomDate("1 JAN 1900") { Phrase = "p", Time = new GedcomTime("10:00") };
        Assert.Equal(a, b);
        Assert.NotEqual(a, new GedcomDate("1 JAN 1900"));
        Assert.Equal(new GedcomAge("> 10y") { Phrase = "x" }, new GedcomAge("> 10y") { Phrase = "x" });
        Assert.Equal(new GedcomTime("10:00:01Z"), new GedcomTime("10:00:01Z"));
        Assert.Equal("1 JAN 1900", a.Raw);
    }

    [Fact]
    public void RawMustNotBeNull()
    {
        Assert.Throws<ArgumentNullException>(() => new GedcomDate(null!));
        Assert.Throws<ArgumentNullException>(() => new GedcomTime(null!));
        Assert.Throws<ArgumentNullException>(() => new GedcomAge(null!));
    }
}
