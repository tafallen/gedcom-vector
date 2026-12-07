using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Gedcom.Vector;
using Gedcom.Vector.Legacy;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Xunit;

namespace Gedcom.Vector.Tests;

public class GedcomBranchCoverageTests
{
    [Fact]
    public async Task GedcomExportWriterNullChecksAndBranchCoverage()
    {
        var writer = new LegacyGedcomExportWriter();
        Assert.Throws<ArgumentNullException>(() => writer.Write((GedcomParseResult)null!));
        Assert.Throws<ArgumentNullException>(() => writer.Write((LegacyGedcomTreeContext)null!));
        Assert.Throws<ArgumentNullException>(() => writer.Write((GedcomParseResult)null!, new MemoryStream()));
        Assert.Throws<ArgumentNullException>(() => writer.Write(new GedcomParseResult(), (Stream)null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => writer.WriteAsync((GedcomParseResult)null!, new MemoryStream()));
        await Assert.ThrowsAsync<ArgumentNullException>(() => writer.WriteAsync(new GedcomParseResult(), null!));

        // Person with FirstName only (no LastName) and Unknown sex
        var result = new GedcomParseResult();
        result.Persons.Add(new PersonRecord("@I1@", "Madonna", null, PersonSex.Unknown, null, null, null, null));
        result.Persons.Add(new PersonRecord("@I2@", null, "SingleSurname", PersonSex.Male, null, null, null, null));
        result.Families.Add(new FamilyRecord("@F1@", null, "@I2@", [], null, null));
        result.Media.Add(new MediaReferenceRecord("@M1@", null, null, null, null, []));

        string output = writer.Write(result);
        Assert.Contains("1 NAME Madonna", output);
        Assert.Contains("1 NAME /SingleSurname/", output);
        Assert.Contains("0 @M1@ OBJE", output);
    }

    [Fact]
    public void StreamingGedcomParserNameFormatsAndContinutationBranches()
    {
        // 1. Given name only, Surname only, Unknown sex
        string gedContent =
            "0 HEAD\n" +
            "0 @I1@ INDI\n" +
            "1 NAME Prince\n" +
            "1 SEX U\n" +
            "1 BIRT\n" +
            "2 PLAC BirthCity\n" +
            "3 CONC  Extended\n" +
            "1 DEAT\n" +
            "2 PLAC DeathCity\n" +
            "3 CONC  Extended\n" +
            "0 @I2@ INDI\n" +
            "1 NAME /Cher/\n" +
            "1 SEX F\n" +
            "0 @F1@ FAM\n" +
            "1 HUSB @I1@\n" +
            "1 MARR\n" +
            "2 PLAC MarriageCity\n" +
            "3 CONC  Extended\n" +
            "0 @M1@ OBJE\n" +
            "1 TITL Main Title\n" +
            "2 CONC  Extra Title\n" +
            "2 CONT  New Line Title\n" +
            "0 TRLR\n";

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(gedContent));
        var result = StreamingGedcomParser.Parse(stream, new GedcomEncodingResult(Encoding.UTF8, false, 0));

        Assert.Equal(2, result.Persons.Count);
        Assert.Equal("Prince", result.Persons[0].FirstName);
        Assert.Null(result.Persons[0].LastName);
        Assert.Equal(PersonSex.Unknown, result.Persons[0].Sex);
        Assert.Equal("BirthCity Extended", result.Persons[0].BirthPlace);
        Assert.Equal("DeathCity Extended", result.Persons[0].DeathPlace);

        Assert.Null(result.Persons[1].FirstName);
        Assert.Equal("Cher", result.Persons[1].LastName);

        Assert.Equal("MarriageCity Extended", result.Families[0].MarriagePlace);
        Assert.Equal("Main Title Extra Title\n New Line Title", result.Media[0].Title);
    }

    [Fact]
    public void AnselDecoderPendingMarksOverflowBranchCoverage()
    {
        // Add 5 combining diacritics to test PendingMarks overflow list
        byte[] anselBytes = new byte[]
        {
            0xE1, 0xE2, 0xE3, 0xE4, 0xE5, (byte)'a'
        };

        string decoded = AnselDecoder.Decode(anselBytes);
        Assert.NotNull(decoded);

        // Test trailing combining marks without base char
        byte[] trailingMarks = new byte[] { (byte)'a', 0xE1, 0xE2 };
        string decodedTrailing = AnselDecoder.Decode(trailingMarks);
        Assert.NotNull(decodedTrailing);
    }

    [Fact]
    public void GedcomTreeContextDeletionAndUnlinkingBranchCoverage()
    {
        var document = TreeDocuments.Create(["@I1@", "@I2@", "@I3@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@", "@I3@"));
        var tree = document.ToContext();
        var mother = tree.GetIndividual("@I2@")!;
        var child = tree.GetIndividual("@I3@")!;

        Assert.True(tree.DeleteIndividual("@I1@"));
        Assert.Same(mother, Assert.Single(tree.ParentsOf(child)));

        Assert.True(tree.DeleteIndividual("@I2@"));
        Assert.Empty(tree.ParentsOf(child));

        Assert.True(tree.DeleteFamily("@F1@"));
        Assert.Null(tree.GetFamily("@F1@"));
        Assert.Same(child, Assert.Single(document.Individuals));
    }

    [Fact]
    public void GedcomTreeContextUnlinkedQueriesBranchCoverage()
    {
        var tree = TreeDocuments.Create(["@I1@", "@I2@"], TreeDocuments.NewFamily("@F1@", null, null)).ToContext();

        foreach (var individual in new[] { tree.GetIndividual("@I1@")!, new Individual { Xref = "@I99@" }, new Individual() })
        {
            Assert.Empty(tree.ChildrenOf(individual));
            Assert.Empty(tree.SpousesOf(individual));
            Assert.Empty(tree.ParentsOf(individual));
            Assert.Empty(tree.MediaFor(individual.Xref));
        }
    }
}
