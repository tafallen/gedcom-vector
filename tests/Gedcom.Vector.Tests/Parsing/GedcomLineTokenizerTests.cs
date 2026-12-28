using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests.Parsing;

public class GedcomLineTokenizerTests
{
    [Theory]
    [InlineData("0 @I1@ INDI", 0, "@I1@", "INDI", "", false)]
    [InlineData("1 NAME John /Doe/", 1, "", "NAME", "John /Doe/", true)]
    [InlineData("2 CONC  two leading", 2, "", "CONC", " two leading", true)]
    [InlineData("1 NOTE trailing  ", 1, "", "NOTE", "trailing  ", true)]
    [InlineData("01 TAG x", 1, "", "TAG", "x", true)]
    [InlineData("0 HEAD", 0, "", "HEAD", "", false)]
    [InlineData("1 NOTE  ", 1, "", "NOTE", " ", true)]
    [InlineData("1 NOTE a\tb", 1, "", "NOTE", "a\tb", true)]
    [InlineData("000 HEAD", 0, "", "HEAD", "", false)]
    [InlineData("1 BIRT   ", 1, "", "BIRT", "  ", true)]
    public void TokenizesLevelXrefTagValue(string text, int level, string xref, string tag, string value, bool hasValue)
    {
        var line = GedcomLineTokenizer.Tokenize(text);

        Assert.Equal(GedcomLineKind.Structure, line.Kind);
        Assert.Equal(level, line.Level);
        Assert.Equal(xref, line.Xref.ToString());
        Assert.Equal(tag, line.Tag.ToString());
        Assert.Equal(value, line.Value.ToString());
        Assert.Equal(hasValue, line.HasValue);
        Assert.False(line.XrefMalformed);
        Assert.False(line.TagInvalid);
        Assert.False(line.HadLeadingWhitespace);
        Assert.False(line.ExtraDelimiter);
        Assert.Equal(text, line.Text.ToString());
    }

    [Theory]
    [InlineData("1  TAG", 1, "", "TAG", "")]
    [InlineData("0 @I1@  INDI", 0, "@I1@", "INDI", "")]
    [InlineData("1  NAME John /Smith/", 1, "", "NAME", "John /Smith/")]
    [InlineData("0   @I1@   INDI  x", 0, "@I1@", "INDI", " x")]
    [InlineData("2    CONC  y", 2, "", "CONC", " y")]
    public void TreatsRunsOfSpacesBeforeTheTagAsOneDelimiter(string text, int level, string xref, string tag, string value)
    {
        var line = GedcomLineTokenizer.Tokenize(text);

        Assert.Equal(GedcomLineKind.Structure, line.Kind);
        Assert.Equal(level, line.Level);
        Assert.Equal(xref, line.Xref.ToString());
        Assert.Equal(tag, line.Tag.ToString());
        Assert.Equal(value, line.Value.ToString());
        Assert.Equal(value.Length > 0, line.HasValue);
        Assert.False(line.XrefMalformed);
        Assert.False(line.TagInvalid);
        Assert.True(line.ExtraDelimiter);
        Assert.Equal(text, line.Text.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    [InlineData(" \t ")]
    public void TreatsWhitespaceOnlyAsBlank(string text)
    {
        var line = GedcomLineTokenizer.Tokenize(text);

        Assert.Equal(GedcomLineKind.Blank, line.Kind);
    }

    [Theory]
    [InlineData("  1 NAME x", "NAME", "x")]
    [InlineData("\t1 NAME x", "NAME", "x")]
    [InlineData(" \t 0 HEAD", "HEAD", "")]
    public void SkipsLeadingWhitespace(string text, string tag, string value)
    {
        var line = GedcomLineTokenizer.Tokenize(text);

        Assert.Equal(GedcomLineKind.Structure, line.Kind);
        Assert.True(line.HadLeadingWhitespace);
        Assert.Equal(tag, line.Tag.ToString());
        Assert.Equal(value, line.Value.ToString());
        Assert.Equal(text.TrimStart(' ', '\t'), line.Text.ToString());
    }

    [Theory]
    [InlineData("Smith family notes")]
    [InlineData("12abc X")]
    [InlineData("1234 TAG")]
    [InlineData("1234")]
    [InlineData("1\tTAG")]
    [InlineData("-1 TAG")]
    [InlineData("1x")]
    [InlineData("١ NAME x")]
    [InlineData("@I1@ INDI")]
    public void ReportsNoLevel(string text)
    {
        var line = GedcomLineTokenizer.Tokenize(text);

        Assert.Equal(GedcomLineKind.NoLevel, line.Kind);
        Assert.Equal(text, line.Text.ToString());
    }

    [Theory]
    [InlineData("1", 1, "", false)]
    [InlineData("1 ", 1, "", false)]
    [InlineData("1   ", 1, "", false)]
    [InlineData("000", 0, "", false)]
    [InlineData("0 @I1@", 0, "@I1@", false)]
    [InlineData("0 @I1@ ", 0, "@I1@", false)]
    [InlineData("0 @I1@   ", 0, "@I1@", false)]
    [InlineData("0  @I1@", 0, "@I1@", true)]
    public void ReportsNoTag(string text, int level, string xref, bool extraDelimiter)
    {
        var line = GedcomLineTokenizer.Tokenize(text);

        Assert.Equal(GedcomLineKind.NoTag, line.Kind);
        Assert.Equal(level, line.Level);
        Assert.Equal(xref, line.Xref.ToString());
        Assert.Equal(extraDelimiter, line.ExtraDelimiter);
        Assert.Equal(text, line.Text.ToString());
    }

    [Fact]
    public void NoTagKeepsLevelAndXref()
    {
        var line = GedcomLineTokenizer.Tokenize("0 @I1@");

        Assert.Equal(0, line.Level);
        Assert.Equal("@I1@", line.Xref.ToString());
    }

    [Theory]
    [InlineData("0 @I1 INDI", "@I1")]
    [InlineData("0 @@ INDI", "@@")]
    [InlineData("0 @ INDI", "@")]
    [InlineData("0 @I@1@ INDI", "@I@1@")]
    [InlineData("0 @I1x INDI", "@I1x")]
    public void FlagsMalformedXref(string text, string xref)
    {
        var line = GedcomLineTokenizer.Tokenize(text);

        Assert.Equal(GedcomLineKind.Structure, line.Kind);
        Assert.True(line.XrefMalformed);
        Assert.Equal(xref, line.Xref.ToString());
        Assert.Equal("INDI", line.Tag.ToString());
    }

    // GEDCOM 5.5.1 allows spaces inside an xref of at most 22 characters.
    [Theory]
    [InlineData("0 @Note 1@ NOTE some text", "@Note 1@", "NOTE", "some text")]
    [InlineData("0 @a b c@  INDI", "@a b c@", "INDI", "")]
    [InlineData("0 @note of the wills, 1@ NOTE x", "@note of the wills, 1@", "NOTE", "x")]
    [InlineData("0 @Place 1@ PLACE x", "@Place 1@", "PLACE", "x")]
    [InlineData("0 @Place 1@ _place x", "@Place 1@", "_place", "x")]
    public void ReadsAnXrefWithSpaces(string text, string xref, string tag, string value)
    {
        var line = GedcomLineTokenizer.Tokenize(text);

        Assert.Equal(GedcomLineKind.Structure, line.Kind);
        Assert.False(line.XrefMalformed);
        Assert.False(line.TagInvalid);
        Assert.Equal(xref, line.Xref.ToString());
        Assert.Equal(tag, line.Tag.ToString());
        Assert.Equal(value, line.Value.ToString());
    }

    // Only a record line has such an xref, a valid tag must follow it, and a tag after its first space shows that the
    // closing @ is missing: in every other case the xref ends at the first space, as malformed.
    [Theory]
    [InlineData("0 @I1 NOTE write to ann@example.com", "@I1", "NOTE", "write to ann@example.com")]
    [InlineData("0 @I1 NOTE a longer line of text@ here", "@I1", "NOTE", "a longer line of text@ here")]
    [InlineData("0 @I1 NOTE x @ y", "@I1", "NOTE", "x @ y")]
    [InlineData("0 @ NOTE x@ y", "@", "NOTE", "x@ y")]
    [InlineData("0 @I7 NOTE x@", "@I7", "NOTE", "x@")]
    [InlineData("0 @I8 NOTE x@ y", "@I8", "NOTE", "x@ y")]
    [InlineData("0 @I8  NOTE x@ y", "@I8", "NOTE", "x@ y")]
    [InlineData("0 @L1 _LOC x@ y", "@L1", "_LOC", "x@ y")]
    [InlineData("1 @S1 SOUR my@ x", "@S1", "SOUR", "my@ x")]
    [InlineData("1 @my note@ NOTE x", "@my", "note@", "NOTE x")]
    [InlineData("0 @Note 1@", "@Note", "1@", "")]
    [InlineData("0 @Note 1@ ", "@Note", "1@", "")]
    [InlineData("0 @Note 1@ B!D x", "@Note", "1@", "B!D x")]
    [InlineData("0 @I8 Ann x@ said hello", "@I8", "Ann", "x@ said hello")]
    [InlineData("0 @I8 Ann x@ Paris", "@I8", "Ann", "x@ Paris")]
    [InlineData("0 @I8 Ann x@ I am", "@I8", "Ann", "x@ I am")]
    public void AnXrefWithoutItsClosingAtEndsAtTheFirstSpace(string text, string xref, string tag, string value)
    {
        var line = GedcomLineTokenizer.Tokenize(text);

        Assert.Equal(GedcomLineKind.Structure, line.Kind);
        Assert.True(line.XrefMalformed);
        Assert.Equal(xref, line.Xref.ToString());
        Assert.Equal(tag, line.Tag.ToString());
        Assert.Equal(value, line.Value.ToString());
    }

    [Theory]
    [InlineData("1 BIRT-X")]
    [InlineData("1 BêRT")]
    [InlineData("1 BIRT\tX")]
    public void FlagsInvalidTag(string text)
    {
        var line = GedcomLineTokenizer.Tokenize(text);

        Assert.Equal(GedcomLineKind.Structure, line.Kind);
        Assert.True(line.TagInvalid);
    }

    [Fact]
    public void TabAfterTagStaysInTheTag()
    {
        var line = GedcomLineTokenizer.Tokenize("1 BIRT\tX");

        Assert.Equal("BIRT\tX", line.Tag.ToString());
        Assert.False(line.HasValue);
        Assert.True(line.Value.IsEmpty);
    }

    [Theory]
    [InlineData("1 _MYTAG x")]
    [InlineData("1 FAM1 x")]
    public void AcceptsUnderscoreAndDigitsInTag(string text)
    {
        Assert.False(GedcomLineTokenizer.Tokenize(text).TagInvalid);
    }

    [Theory]
    [InlineData("1 BIRT ")]
    [InlineData("1 BIRT")]
    public void EmptyValueAfterDelimiterHasNoValue(string text)
    {
        var line = GedcomLineTokenizer.Tokenize(text);

        Assert.Equal("BIRT", line.Tag.ToString());
        Assert.False(line.HasValue);
        Assert.True(line.Value.IsEmpty);
    }

    [Fact]
    public void TokenizeDoesNotAllocate()
    {
        var text = "1 NOTE " + new string('x', 5000);
        _ = GedcomLineTokenizer.Tokenize(text).Value.Length;

        var before = GC.GetAllocatedBytesForCurrentThread();
        var total = 0;
        for (var i = 0; i < 1000; i++)
        {
            var line = GedcomLineTokenizer.Tokenize(text);
            total += line.Value.Length + line.Level;
        }

        var after = GC.GetAllocatedBytesForCurrentThread();
        Assert.True(total > 0);
        Assert.Equal(0, after - before);
    }
}
