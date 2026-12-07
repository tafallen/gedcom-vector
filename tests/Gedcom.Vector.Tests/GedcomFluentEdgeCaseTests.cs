using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Gedcom.Vector;
using Gedcom.Vector.Builder;
using Gedcom.Vector.Legacy;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests;

public class GedcomFluentEdgeCaseTests
{
    [Fact]
    public void StreamingGedcomParserHandlesAllEventsAndMultilineContinuations()
    {
        string gedcomContent =
            "0 HEAD\n" +
            "0 @I1@ INDI\n" +
            "1 NAME John /Doe/\n" +
            "1 CENS\n" +
            "2 DATE 1920\n" +
            "2 PLAC London\n" +
            "1 IMMI\n" +
            "2 DATE 1925\n" +
            "1 EMIG\n" +
            "2 DATE 1924\n" +
            "1 RESI\n" +
            "2 DATE 1930\n" +
            "1 CHR\n" +
            "2 DATE 1901\n" +
            "1 BURI\n" +
            "2 DATE 1980\n" +
            "1 NOTE Multi-line note\n" +
            "2 CONC  continued text\n" +
            "2 CONT  and new line\n" +
            "0 @F1@ FAM\n" +
            "1 HUSB @I1@\n" +
            "1 MARR\n" +
            "2 PLAC Boston\n" +
            "2 CONC , USA\n" +
            "0 TRLR\n";

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(gedcomContent));
        var result = StreamingGedcomParser.Parse(stream, new GedcomEncodingResult(Encoding.UTF8, false, 0));

        Assert.Single(result.Persons);
        Assert.Equal(6, result.Events.Count);
        Assert.Contains(result.Events, e => e.EventType == FamTreeEventType.Census);
        Assert.Contains(result.Events, e => e.EventType == FamTreeEventType.Immigration);
        Assert.Contains(result.Events, e => e.EventType == FamTreeEventType.Emigration);
        Assert.Contains(result.Events, e => e.EventType == FamTreeEventType.Residence);
        Assert.Contains(result.Events, e => e.EventType == FamTreeEventType.Christening);
        Assert.Contains(result.Events, e => e.EventType == FamTreeEventType.Burial);

        var fam = result.Families.First();
        Assert.Equal("Boston, USA", fam.MarriagePlace);
    }

    [Fact]
    public void GedcomStringPoolResizingAndNullHandling()
    {
        var pool = new GedcomStringPool(capacity: 4);

        Assert.Null(pool.GetOrAdd((string?)null));
        Assert.Equal(string.Empty, pool.GetOrAdd(string.Empty));
        Assert.Equal(string.Empty, pool.GetOrAdd(ReadOnlySpan<char>.Empty));

        var s1 = pool.GetOrAdd("Test1".AsSpan());
        var s2 = pool.GetOrAdd("Test1".AsSpan());
        Assert.Same(s1, s2);

        // Add enough strings to force pool resize
        for (int i = 0; i < 50; i++)
        {
            var str = pool.GetOrAdd($"Item{i}".AsSpan());
            var repeat = pool.GetOrAdd($"Item{i}");
            Assert.Same(str, repeat);
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task ExportWriterWriteAsyncAndMediaExportWorks()
    {
        var result = new GedcomBuilder()
            .AddPerson("@I1@", "John", "Doe", PersonSex.Male)
                .WithBirth("1 JAN 1900", "New York")
                .WithEvent(FamTreeEventType.Burial, "10 JAN 1980", "Cemetery")
            .AddFamily("@F1@", "@I1@", null)
                .WithMarriage("1 JUN 1925", "Chicago")
            .AddMedia("@M1@", "Photo", "photo.jpg", "jpg")
                .LinkTo("@I1@")
                .LinkTo("@F1@")
            .Build();

        var writer = new LegacyGedcomExportWriter();

        // 1. String export
        string text = writer.Write(result);
        Assert.Contains("0 @I1@ INDI", text);
        Assert.Contains("1 OBJE @M1@", text);

        // 2. Async stream export
        using var ms = new MemoryStream();
        await writer.WriteAsync(result, ms);
        Assert.True(ms.Length > 0);
    }

    [Fact]
    public void StreamingGedcomParserAnselAndUnhandledTagsCoverage()
    {
        // 1. ANSEL input with diacritics via stream parser
        byte[] anselBytes = Encoding.Latin1.GetBytes("0 HEAD\n1 CHAR ANSEL\n0 @I1@ INDI\n1 NAME Mu\xE4" + "n" + "oz /Test/\n0 TRLR\n");
        using var stream = new MemoryStream(anselBytes);
        var result = StreamingGedcomParser.Parse(stream, new GedcomEncodingResult(null, true, 0));
        Assert.Single(result.Persons);
        Assert.Equal("Muñoz", result.Persons[0].FirstName);

        // 2. Unhandled level-0 tag (e.g. 0 @N1@ NOTE)
        string noteContent = "0 HEAD\n0 @N1@ NOTE Some note\n1 CONC text\n0 TRLR\n";
        using var stream2 = new MemoryStream(Encoding.UTF8.GetBytes(noteContent));
        var result2 = StreamingGedcomParser.Parse(stream2, new GedcomEncodingResult(Encoding.UTF8, false, 0));
        Assert.Empty(result2.Persons);
    }

    [Fact]
    public void StreamingGedcomParserMediaAndComplexFamilyCoverage()
    {
        string content =
            "0 HEAD\n" +
            "0 @I1@ INDI\n" +
            "1 NAME John /Doe/\n" +
            "1 OBJE @M1@\n" +
            "1 FAMS @F1@\n" +
            "1 FAMC @F0@\n" +
            "0 @I2@ INDI\n" +
            "1 NAME Jane /Smith/\n" +
            "1 FAMS @F1@\n" +
            "0 @I3@ INDI\n" +
            "1 NAME Child /Doe/\n" +
            "1 FAMC @F1@\n" +
            "0 @F1@ FAM\n" +
            "1 HUSB @I1@\n" +
            "1 WIFE @I2@\n" +
            "1 CHIL @I3@\n" +
            "1 MARR\n" +
            "2 DATE 1 JAN 1920\n" +
            "2 PLAC London\n" +
            "1 OBJE @M1@\n" +
            "0 @M1@ OBJE\n" +
            "1 TITL Photo\n" +
            "1 FILE photo.jpg\n" +
            "1 FORM JPG\n" +
            "0 TRLR\n";

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        var result = StreamingGedcomParser.Parse(stream, new GedcomEncodingResult(Encoding.UTF8, false, 0));

        Assert.Equal(3, result.Persons.Count);
        Assert.Single(result.Families);
        Assert.Single(result.Media);
        Assert.Contains("@I1@", result.Media[0].LinkedXrefIds);
        Assert.Contains("@F1@", result.Media[0].LinkedXrefIds);

        // Test export of complex tree
        var exporter = new LegacyGedcomExportWriter();
        string exportedText = exporter.Write(result);
        Assert.Contains("1 FAMC @F1@", exportedText);
        Assert.Contains("1 FAMS @F1@", exportedText);
        Assert.Contains("1 MARR", exportedText);
    }

    [Fact]
    public void AnselDecoderMultipleCombiningMarksCoverage()
    {
        // Decode string with multiple ANSEL combining marks
        string latin1String = "\xE1\xE2\xE8a"; // 3 combining marks before 'a'
        string decoded = AnselDecoder.Decode(latin1String);
        Assert.NotNull(decoded);
    }

    [Fact]
    public void GedcomTreeContextThrowsOnNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new GedcomTreeContext(null!));
        Assert.Throws<ArgumentNullException>(() => ((GedcomDocument)null!).ToContext());

        var tree = new GedcomDocument().ToContext();

        Assert.Throws<ArgumentNullException>(() => tree.GetIndividual(null!));
        Assert.Throws<ArgumentNullException>(() => tree.GetFamily(null!));
        Assert.Throws<ArgumentNullException>(() => tree.GetMultimedia(null!));
        Assert.Throws<ArgumentNullException>(() => tree.ChildrenOf(null!));
        Assert.Throws<ArgumentNullException>(() => tree.SpousesOf(null!));
        Assert.Throws<ArgumentNullException>(() => tree.ParentsOf(null!));
        Assert.Throws<ArgumentNullException>(() => tree.MediaFor(null!));
        Assert.Throws<ArgumentNullException>(() => tree.AddIndividual(null!));
        Assert.Throws<ArgumentNullException>(() => tree.UpdateIndividual(null!));
        Assert.Throws<ArgumentNullException>(() => tree.DeleteIndividual(null!));
        Assert.Throws<ArgumentNullException>(() => tree.AddFamily(null!));
        Assert.Throws<ArgumentNullException>(() => tree.UpdateFamily(null!));
        Assert.Throws<ArgumentNullException>(() => tree.DeleteFamily(null!));
    }

    [Fact]
    public void GedcomTreeContextHandlesUnknownXrefs()
    {
        var tree = new GedcomDocument().ToContext();

        Assert.Null(tree.GetIndividual("@UNKNOWN@"));
        Assert.Null(tree.GetFamily("@UNKNOWN@"));
        Assert.Null(tree.GetMultimedia("@UNKNOWN@"));
        Assert.Empty(tree.MediaFor("@UNKNOWN@"));
        Assert.False(tree.DeleteIndividual("@UNKNOWN@"));
        Assert.False(tree.DeleteFamily("@UNKNOWN@"));
        Assert.Throws<KeyNotFoundException>(() => tree.UpdateIndividual(new Individual { Xref = "@NO@" }));
        Assert.Throws<KeyNotFoundException>(() => tree.UpdateIndividual(new Individual()));
        Assert.Throws<KeyNotFoundException>(() => tree.UpdateFamily(new Family { Xref = "@NO@" }));
        Assert.Throws<KeyNotFoundException>(() => tree.UpdateFamily(new Family()));
    }

    [Fact]
    public void GedcomTreeContextFullMutationAndLookupCoverage()
    {
        var document = TreeDocuments.Create(["@I1@", "@I2@", "@I3@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"));
        var tree = document.ToContext();
        var father = tree.GetIndividual("@I1@")!;
        var mother = tree.GetIndividual("@I2@")!;
        var child = tree.GetIndividual("@I3@")!;

        Assert.Same(mother, Assert.Single(tree.SpousesOf(father)));
        Assert.Same(father, Assert.Single(tree.SpousesOf(mother)));
        Assert.Equal([father, mother], tree.ParentsOf(child));

        Assert.True(tree.DeleteFamily("@F1@"));
        Assert.Empty(tree.ParentsOf(child));
        Assert.Empty(tree.ChildrenOf(father));

        var partner = new Individual { Xref = "@I4@" };
        tree.AddIndividual(partner);
        tree.AddFamily(TreeDocuments.NewFamily("@F2@", "@I1@", "@I4@", "@I3@"));

        Assert.NotNull(tree.GetFamily("@F2@"));
        Assert.Same(partner, Assert.Single(tree.SpousesOf(father)));
        Assert.Equal([father, partner], tree.ParentsOf(child));
    }
}
