using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>
/// The order of a list that was changed in code. A list is written in its own order;
/// <see cref="GedcomElement.SourceOrder"/> gives its places among the parent's other children.
/// </summary>
public class ListOrderTests
{
    private const string Text =
        "0 @I1@ INDI\n1 NAME Ann /Lee/\n1 NAME Ann /Married/\n1 BIRT\n2 DATE 1900\n1 DEAT\n2 DATE 1980\n1 SUBM @U1@\n1 SUBM @U2@\n"
        + "0 @I2@ INDI\n1 FAMC @F1@\n0 @I3@ INDI\n1 FAMC @F1@\n0 @F1@ FAM\n1 CHIL @I2@\n1 MARR\n2 DATE 1920\n1 CHIL @I3@\n0 @U1@ SUBM\n1 NAME A\n0 @U2@ SUBM\n1 NAME B\n";

    // Before lists were written in their own order, code had to number them like this.
    private static void Number<T>(List<T> list)
        where T : GedcomElement
    {
        for (int i = 0; i < list.Count; i++)
        {
            list[i].SourceOrder = i;
        }
    }

    private static GedcomDocument Reread(GedcomDocument document, GedcomSpecVersion? target = null)
    {
        var text = new GedcomExportWriter().WriteToString(document, new() { TargetVersion = target }, out var result);
        Assert.Empty(result.Diagnostics);
        return WriterTestHelper.Read(text);
    }

    private static GedcomDocument Parse(string text = Text) => new GedcomImportAdapter().Parse(GedcomTestData.ToStream(text));

    // The level-1 lines of the only record but the header and trailer, as written.
    private static string[] Lines(GedcomDocument document) =>
        [.. new GedcomExportWriter().WriteToString(document).Split("\r\n").SkipWhile(l => !l.StartsWith("0 @", StringComparison.Ordinal))
            .Where(l => l.StartsWith('1')).Select(l => l[2..])];

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void ReversedChildrenAreWrittenReversed(GedcomSpecVersion target)
    {
        var document = Parse();
        var family = document.Families[0];
        family.Children.Reverse();
        document.ToContext().UpdateFamily(family);

        var reread = Reread(document, target).Families[0];

        Assert.Equal(["@I3@", "@I2@"], reread.Children.Select(c => c.Xref));

        // The marriage stays between the two, and the write changed no number.
        Assert.Equal(1, reread.Events[0].SourceOrder);
        Assert.Equal([2, 0], family.Children.Select(c => c.SourceOrder));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void ReorderedIndividualsAreWrittenInListOrder(GedcomSpecVersion target)
    {
        var document = Parse();
        document.Individuals.Reverse();
        document.Individuals.Insert(1, new Individual { Xref = "@I4@" });

        Assert.Equal(["@I3@", "@I4@", "@I2@", "@I1@"], Reread(document, target).Individuals.Select(i => i.Xref));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void ANameInsertedFirstStaysFirst(GedcomSpecVersion target)
    {
        var document = Parse("0 @I1@ INDI\n1 BIRT Y\n1 _A\n1 NAME Ann\n1 _B\n1 NAME Bea\n");
        var names = document.Individuals[0].Names;
        names.Insert(0, new PersonalName { Value = "New" });

        Assert.Equal(["BIRT Y", "_A", "NAME New", "NAME Ann", "_B", "NAME Bea"], Lines(document));
        Assert.Null(names[0].SourceOrder);
        Assert.Equal(["New", "Ann", "Bea"], Reread(document, target).Individuals[0].Names.Select(n => n.Value));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void AnEventInsertedBetweenOtherKindsStaysThere(GedcomSpecVersion target)
    {
        var document = Parse("0 @I1@ INDI\n1 BIRT Y\n1 OCCU Smith\n1 DEAT Y\n1 _A\n");
        document.Individuals[0].Events.Insert(1, new IndividualEvent { Kind = IndividualEventKind.Event, Value = "x", Detail = { Type = "t" } });

        Assert.Equal(["BIRT Y", "OCCU Smith", "EVEN x", "DEAT Y", "_A"], Lines(document));
        Assert.Equal(
            [IndividualEventKind.Birth, IndividualEventKind.Event, IndividualEventKind.Death],
            Reread(document, target).Individuals[0].Events.Select(e => e.Kind));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void EventsBuiltInCodeAreWrittenInListOrder(GedcomSpecVersion target)
    {
        IndividualEventKind[] kinds = [IndividualEventKind.Death, IndividualEventKind.Census, IndividualEventKind.Birth];
        var document = Parse("0 @I1@ INDI\n");
        document.Individuals[0].Events.AddRange(kinds.Select(k => new IndividualEvent { Kind = k, Occurred = true }));
        document.Individuals[0].Attributes.Add(new IndividualAttributeStructure { Kind = IndividualAttributeKind.Title, Value = "t" });
        document.Individuals[0].Attributes.Add(new IndividualAttributeStructure { Kind = IndividualAttributeKind.Caste, Value = "c" });

        Assert.Equal(["DEAT Y", "CENS Y", "BIRT Y", "TITL t", "CAST c"], Lines(document));
        Assert.Equal(kinds, Reread(document, target).Individuals[0].Events.Select(e => e.Kind));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551)]
    [InlineData(GedcomSpecVersion.Gedcom70)]
    public void ANumberedListStillWritesInThatOrder(GedcomSpecVersion target)
    {
        var document = Parse();
        var person = document.Individuals[0];
        person.Names.Insert(0, new PersonalName { Value = "Anna /New/" });
        person.Events.Reverse();
        person.SubmitterXrefs.Reverse();
        document.Individuals.Reverse();
        Number(person.Names);
        Number(person.Events);
        Number(document.Individuals);

        var reread = Reread(document, target);

        Assert.Equal(["@I3@", "@I2@", "@I1@"], reread.Individuals.Select(i => i.Xref));
        Assert.Equal(["Anna /New/", "Ann /Lee/", "Ann /Married/"], reread.Individuals[2].Names.Select(n => n.Value));
        Assert.Equal([IndividualEventKind.Death, IndividualEventKind.Birth], reread.Individuals[2].Events.Select(e => e.Kind));
        Assert.Equal(["@U2@", "@U1@"], reread.Individuals[2].SubmitterXrefs);
    }

    [Fact]
    public void AppendedElementsComeLast()
    {
        var document = Parse("0 @I1@ INDI\n1 DEAT Y\n1 _A\n1 BIRT Y\n1 NAME Ann\n1 _B\n");
        var person = document.Individuals[0];
        Assert.Equal(["DEAT Y", "_A", "BIRT Y", "NAME Ann", "_B"], Lines(document));

        person.Events.Add(new IndividualEvent { Kind = IndividualEventKind.Will, Occurred = true });
        person.Events.Add(new IndividualEvent { Kind = IndividualEventKind.Burial, Occurred = true });
        person.Names.Add(new PersonalName { Value = "New" });

        Assert.Equal(["DEAT Y", "_A", "BIRT Y", "NAME Ann", "_B", "NAME New", "WILL Y", "BURI Y"], Lines(document));
    }

    [Fact]
    public void AnElementPlacedTwiceIsWrittenInEachPlace()
    {
        var document = Parse("0 @F1@ FAM\n1 CHIL @I1@\n1 MARR Y\n1 CHIL @I2@\n1 HUSB @I3@\n1 ENGA Y\n");
        var family = document.Families[0];
        family.Children.Insert(0, family.Children[1]);
        family.Children.Add(family.Husband!);
        family.Children.Add(new IndividualReference { Xref = "@I4@" });
        family.Events.Add(family.Events[0]);

        // Equal numbers stand in the order of the rules: the events before HUSB, and HUSB before the children.
        Assert.Equal(
            ["CHIL @I2@", "MARR Y", "ENGA Y", "CHIL @I1@", "CHIL @I2@", "HUSB @I3@", "CHIL @I3@", "MARR Y", "CHIL @I4@"],
            Lines(document));
    }

    [Fact]
    public void ANullRecordThrows()
    {
        var document = Parse();
        document.Individuals.Reverse();
        document.Individuals.Insert(1, null!);

        Assert.Equal("GedcomDocument.Individuals has a null entry at index 1.", Assert.Throws<InvalidOperationException>(() => Reread(document)).Message);
    }

    [Fact]
    public void ADuplicateFamilyTakesThePlaceOfTheDeletedOne()
    {
        var document = Parse("0 @F1@ FAM\n0 @F2@ FAM\n0 @F1@ FAM\n1 NCHI 2\n");
        document.ToContext().DeleteFamily("@F1@");

        Assert.Equal(["@F1@", "@F2@"], Reread(document).Families.Select(f => f.Xref));
    }

    // The hashes of the output in the own and in the other version, from commit 9e28529, before lists had an order. The
    // hashes of cp1252-as-utf8-551, cp437-551 and xrefs-551, added later, are from the branch that added them. The
    // conversions of the 7.0 fixtures changed once since: the RESN of the OBJE record and of FAM.NCHI is kept as _RESN.
    // Those of all four fixtures changed when FAMC.STAT took the spelling of the target, its only difference.
    [Theory]
    [InlineData("Gedcom551 0", "88EFD593ED4815EB", "A2DD5E3444659410")]
    [InlineData("Gedcom551 1", "88EFD593ED4815EB", "A2DD5E3444659410")]
    [InlineData("Gedcom70 0", "A794F64476223B44", "45BB918E0D96B06B")]
    [InlineData("Gedcom70 1", "F7867EF15B555416", "9B67B775F125AE08")]
    [InlineData("ansel-551.ged", "852C58072B9C0434", "6C59BF12523AD5C7")]
    [InlineData("ansi-551.ged", "7207AF87D5F70922", "CEEA29F3EAA66EDC")]
    [InlineData("cp1252-as-utf8-551.ged", "7F67C5271B4A544E", "D5B2616D53287CFC")]
    [InlineData("cp437-551.ged", "E30D0FD9190A3376", "88E1BB7CE29F1329")]
    [InlineData("dates-551.ged", "68BEBCCB08D8E632", "D84780AB4E053066")]
    [InlineData("dates-70.ged", "182D7D78023C4DD5", "D751DC72084E095F")]
    [InlineData("sample-70.gdz", "65352FE6ED901D7F", "A3ECA69CB5D1CFAF")]
    [InlineData("utf16le-551.ged", "3EC7CFC545D68BFB", "071DEE0B58ED4016")]
    [InlineData("utf8-70.ged", "65352FE6ED901D7F", "A3ECA69CB5D1CFAF")]
    [InlineData("utf8bom-551.ged", "39294F4BD366F09D", "3575807D0B1A1E25")]
    [InlineData("xrefs-551.ged", "3CA63DD1149778F9", "81629F2932949909")]
    public void UneditedFilesWriteTheSameBytes(string input, string expected, string expectedConverted)
    {
        var document = ReadInput(input);
        var other = document.SourceVersion == GedcomSpecVersion.Gedcom70 ? GedcomSpecVersion.Gedcom551 : GedcomSpecVersion.Gedcom70;

        Assert.Equal((expected, expectedConverted), (Hash(null), Hash(other)));

        string Hash(GedcomSpecVersion? target)
        {
            using var output = new MemoryStream();
            new GedcomExportWriter().Write(document, output, new() { TargetVersion = target });
            return Convert.ToHexString(SHA256.HashData(output.ToArray()))[..16];
        }
    }

    [Fact]
    public void EverySmokeCorpusFileHasAHash()
    {
        var inputs = typeof(ListOrderTests).GetMethod(nameof(UneditedFilesWriteTheSameBytes))!
            .GetCustomAttributes<InlineDataAttribute>().Select(a => (string)a.GetData(null!).Single()[0]).ToHashSet();

        Assert.All(CorpusPaths.SmokeFiles("*.g*"), file => Assert.Contains(Path.GetFileName(file), inputs));
    }

    private static GedcomDocument ReadInput(string input)
    {
        if (input.StartsWith("Gedcom", StringComparison.Ordinal))
        {
            return WriterTestHelper.Read(SpecFixture.Build(Enum.Parse<GedcomSpecVersion>(input[..^2]), input[^1] - '0'));
        }

        using var stream = File.OpenRead(CorpusPaths.SmokeFile(input));
        return input.EndsWith(".gdz", StringComparison.Ordinal)
            ? GedzipAdapter.ParseGedzip(stream, new GedcomImportAdapter())
            : new GedcomImportAdapter().Parse(stream);
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, 0, false)]
    [InlineData(GedcomSpecVersion.Gedcom551, 1, false)]
    [InlineData(GedcomSpecVersion.Gedcom70, 0, false)]
    [InlineData(GedcomSpecVersion.Gedcom70, 1, false)]
    [InlineData(GedcomSpecVersion.Gedcom551, 0, true)]
    [InlineData(GedcomSpecVersion.Gedcom70, 0, true)]
    public void ReversedListsOfTheSpecFixtureKeepTheirOrder(GedcomSpecVersion version, int variant, bool number)
    {
        var document = WriterTestHelper.Read(SpecFixture.Build(version, variant));
        var reversed = new HashSet<string>();
        Reverse(document, reversed, number);
        Assert.Contains("Individual.Events", reversed);
        Assert.Contains("Individual.Attributes", reversed);

        var reread = WriterTestHelper.Read(new GedcomExportWriter().WriteToString(document));

        // Where a list stands among its parent's other children can change.
        var differences = GedcomDocumentComparer.Compare(document, reread).Where(d => !d.Contains("(child order)", StringComparison.Ordinal)).ToList();
        Assert.True(differences.Count == 0, GedcomDocumentComparer.Describe(differences));
    }

    // Reverses every list under the owner. Extensions are always numbered, since their numbers decide; elements on request.
    private static void Reverse(object owner, HashSet<string> reversed, bool number)
    {
        foreach (var property in owner.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0 || property.Name == nameof(GedcomDocument.Diagnostics))
            {
                continue;
            }

            var value = property.GetValue(owner);
            if (value is IList { IsReadOnly: false, IsFixedSize: false } list)
            {
                if (list.Count > 1)
                {
                    reversed.Add(owner.GetType().Name + "." + property.Name);
                }

                object?[] items = [.. list.Cast<object?>().Reverse()];
                for (var i = 0; i < items.Length; i++)
                {
                    list[i] = items[i];
                    if (number && items[i] is GedcomElement element)
                    {
                        element.SourceOrder = i;
                    }
                    else if (items[i] is ExtensionRecord record)
                    {
                        record.SourceOrder = i;
                    }
                    else if (items[i] is GedcomExtension extension)
                    {
                        extension.SourceOrder = i;
                    }

                    if (items[i] is GedcomElement and not ExtensionRecord)
                    {
                        Reverse(items[i]!, reversed, number);
                    }
                }
            }
            else if (value is not null and not GedcomStructure && value.GetType() is { IsClass: true } type
                && type != typeof(string) && type.Namespace == typeof(GedcomDocument).Namespace)
            {
                Reverse(value, reversed, number);
            }
        }
    }
}
