using Gedcom.Vector.Builder;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Writing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests.Builder;

public class GedcomBuilderTests
{
    private const GedcomSpecVersion V551 = GedcomSpecVersion.Gedcom551;
    private const GedcomSpecVersion V70 = GedcomSpecVersion.Gedcom70;

    [Theory]
    [InlineData(V551)]
    [InlineData(V70)]
    public void BuiltDocumentWritesAndReadsBackEqual(GedcomSpecVersion version)
    {
        var document = FullTree(version).Build();

        var (_, diagnostics, reread) = WriterTestHelper.WriteAndReread(document);

        Assert.Empty(diagnostics);
        Assert.Empty(reread.Diagnostics);
        Assert.Empty(GedcomDocumentComparer.ExtensionPaths(reread));
    }

    [Theory]
    [InlineData(V551, V70)]
    [InlineData(V70, V551)]
    public void BuiltDocumentConvertsToTheOtherVersion(GedcomSpecVersion version, GedcomSpecVersion target)
    {
        var options = new GedcomWriteOptions { TargetVersion = target };

        var text = new GedcomExportWriter().WriteToString(FullTree(version).Build(), options, out var result);

        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == GedcomDiagnosticSeverity.Error);
        var reread = WriterTestHelper.Read(text);
        Assert.Empty(reread.Diagnostics);
        Assert.Equal(target == V70 ? "image/jpeg" : "jpg", reread.Multimedia[0].Files[0].Format);
    }

    [Theory]
    [InlineData(V551)]
    [InlineData(V70)]
    public void BuildSetsTheSourceVersion(GedcomSpecVersion version)
    {
        Assert.Equal(version, new GedcomBuilder(version).Build().SourceVersion);
    }

    [Fact]
    public void TheDefaultVersionIs70AndAnUndefinedOneThrows()
    {
        Assert.Equal(V70, new GedcomBuilder().Build().SourceVersion);
        Assert.Throws<ArgumentOutOfRangeException>(() => new GedcomBuilder((GedcomSpecVersion)99));
    }

    [Fact]
    public void TheHeaderHoldsOnlyWhatItsVersionRequires()
    {
        Assert.Equal(
            "0 HEAD\n1 GEDC\n2 VERS 7.0\n0 TRLR\n",
            Write(new GedcomBuilder().Build()));
        Assert.Equal(
            "0 HEAD\n1 GEDC\n2 VERS 5.5.1\n2 FORM LINEAGE-LINKED\n1 SUBM @U1@\n1 CHAR UTF-8\n1 SOUR Gedcom.Vector\n0 @U1@ SUBM\n1 NAME Unknown\n0 TRLR\n",
            Write(new GedcomBuilder(V551).Build()));
    }

    [Fact]
    public void TheSubmitterTakesAnXrefNothingElseUses()
    {
        var document = new GedcomBuilder(V551)
            .AddIndividual("@U1@")
            .AddFamily("@U2@", "@U3@", "@U4@").WithChild("@U5@")
            .AddMultimedia("@U6@")
            .Build();

        Assert.Equal("@U7@", Assert.Single(document.Submitters).Xref);
        Assert.Equal("@U7@", document.Header.SubmitterXref);
    }

    [Fact]
    public void AddIndividualSetsTheNameAndSex()
    {
        var document = new GedcomBuilder().AddIndividual("@I1@", "John", "Doe", Sex.Male).Build();

        var individual = Assert.Single(document.Individuals);
        Assert.Equal("@I1@", individual.Xref);
        Assert.Equal(GedcomEnumValue.FromKnown(Sex.Male), individual.Sex);
        var name = Assert.Single(individual.Names);
        Assert.Equal("John /Doe/", name.Value);
        Assert.Equal(["John"], name.Pieces.Givens);
        Assert.Equal(["Doe"], name.Pieces.Surnames);
    }

    [Theory]
    [InlineData("Madonna", null, "Madonna")]
    [InlineData(null, "Cher", "/Cher/")]
    [InlineData(" Ann ", null, "Ann")]
    public void EitherPartOfANameIsOptional(string? given, string? surname, string value)
    {
        var name = Assert.Single(new GedcomBuilder().AddIndividual("@I1@", given, surname).Build().Individuals[0].Names);

        Assert.Equal(value, name.Value);
        Assert.Equal(given?.Trim(), name.Pieces.Givens.SingleOrDefault());
        Assert.Equal(surname, name.Pieces.Surnames.SingleOrDefault());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", " ")]
    [InlineData("/", "//")]
    public void NoNameTextMeansNoNameStructure(string? given, string? surname)
    {
        var individual = new GedcomBuilder().AddIndividual("@I1@", given, surname).Build().Individuals[0];

        Assert.Empty(individual.Names);
        Assert.Null(individual.Sex);
    }

    [Theory]
    [InlineData(V551)]
    [InlineData(V70)]
    public void ASlashInANameStaysInThePiecesAndOutOfTheValue(GedcomSpecVersion version)
    {
        var document = new GedcomBuilder(version).AddIndividual("@I1@", "Ann/Anna", "Smith / Jones").Build();

        var (_, _, reread) = WriterTestHelper.WriteAndReread(document);

        var name = Assert.Single(reread.Individuals[0].Names);
        Assert.Equal("Ann Anna /Smith Jones/", name.Value);
        Assert.Equal("Ann/Anna", name.GivenName);
        Assert.Equal("Smith / Jones", name.Surname);
    }

    [Fact]
    public void WithSexReplacesTheSex()
    {
        var builder = new GedcomBuilder().AddIndividual("@I1@", sex: Sex.Male).WithSex(Sex.Female);

        Assert.Equal(Sex.Female, builder.Build().Individuals[0].Sex?.Known);
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.WithSex((Sex)99));
    }

    [Fact]
    public void AnUndefinedSexAddsNoRecord()
    {
        var builder = new GedcomBuilder();

        Assert.Throws<ArgumentOutOfRangeException>(() => builder.AddIndividual("@I1@", sex: (Sex)99));

        Assert.Empty(builder.Build().Individuals);
        builder.AddIndividual("@I1@");
    }

    [Fact]
    public void WithBirthAndWithDeathUpdateTheirOwnEvent()
    {
        var individual = new GedcomBuilder()
            .AddIndividual("@I1@")
                .WithBirth("1 JAN 1900", "York")
                .WithBirth("2 JAN 1900")
                .WithDeath("1 JAN 1980")
                .WithDeath(null, "Boston")
            .Build().Individuals[0];

        Assert.Equal(2, individual.Events.Count);
        AssertEvent(individual.Events[0], IndividualEventKind.Birth, "2 JAN 1900", "York");
        AssertEvent(individual.Events[1], IndividualEventKind.Death, null, "Boston");
    }

    [Fact]
    public void WithEventAddsAnEventEachTimeInCallOrder()
    {
        var builder = new GedcomBuilder()
            .AddIndividual("@I1@", "John")
                .WithEvent(IndividualEventKind.Emigration, "1924")
                .WithEvent(IndividualEventKind.Census, "1921", "London")
                .WithEvent(IndividualEventKind.Census, "1911");
        var (_, _, reread) = WriterTestHelper.WriteAndReread(builder.Build());

        var events = reread.Individuals[0].Events;
        Assert.Equal(3, events.Count);
        AssertEvent(events[0], IndividualEventKind.Emigration, "1924", null);
        AssertEvent(events[1], IndividualEventKind.Census, "1921", "London");
        AssertEvent(events[2], IndividualEventKind.Census, "1911", null);
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.WithEvent((IndividualEventKind)99, null));
    }

    [Fact]
    public void WithEventAddsABirthOrDeathBesideTheOneOfWithBirthOrWithDeath()
    {
        var events = new GedcomBuilder()
            .AddIndividual("@I1@")
                .WithBirth("1900", "York")
                .WithEvent(IndividualEventKind.Birth, "1901", "Leeds")
                .WithBirth("1902")
                .WithEvent(IndividualEventKind.Death, "1980")
                .WithDeath("1981")
            .Build().Individuals[0].Events;

        Assert.Equal(4, events.Count);
        AssertEvent(events[0], IndividualEventKind.Birth, "1902", "York");
        AssertEvent(events[1], IndividualEventKind.Birth, "1901", "Leeds");
        AssertEvent(events[2], IndividualEventKind.Death, "1980", null);
        AssertEvent(events[3], IndividualEventKind.Death, "1981", null);
    }

    [Fact]
    public void AnEventWithoutDateAndPlaceIsBuiltAsOccurred()
    {
        var document = new GedcomBuilder()
            .AddIndividual("@I1@")
                .WithBirth(null)
                .WithDeath("", " ")
                .WithEvent(IndividualEventKind.Burial, null)
            .AddFamily("@F1@").WithMarriage(null)
            .Build();

        Assert.All(document.Individuals[0].Events, e =>
        {
            Assert.True(e.Occurred);
            Assert.Null(e.Detail.Date);
            Assert.Null(e.Detail.Place);
        });
        Assert.True(document.Families[0].Events[0].Occurred);
    }

    [Fact]
    public void AGenericEventIsNeverBuiltAsOccurred()
    {
        // The payload of EVEN is a description, so a Y there would be text.
        var document = new GedcomBuilder().AddIndividual("@I1@").WithEvent(IndividualEventKind.Event, null).Build();

        Assert.Null(Assert.Single(document.Individuals[0].Events).Value);
    }

    [Fact]
    public void AddFamilyLinksItsMembersInBothDirections()
    {
        var document = new GedcomBuilder()
            .AddFamily("@F1@", "@I1@", "@I2@").WithChild("@I3@")
            .AddFamily("@F2@", "@I1@")
            .AddIndividual("@I1@")
            .AddIndividual("@I2@")
            .AddIndividual("@I3@")
            .Build();

        var family = document.Families[0];
        Assert.Equal("@I1@", family.Husband?.Xref);
        Assert.Equal("@I2@", family.Wife?.Xref);
        Assert.Null(document.Families[1].Wife);
        Assert.Equal(["@F1@", "@F2@"], document.Individuals[0].SpouseOfFamilies.Select(l => l.FamilyXref));
        Assert.Equal(["@F1@"], document.Individuals[1].SpouseOfFamilies.Select(l => l.FamilyXref));
        Assert.Empty(document.Individuals[2].SpouseOfFamilies);
        Assert.Equal(["@F1@"], document.Individuals[2].ChildOfFamilies.Select(l => l.FamilyXref));
    }

    [Fact]
    public void AnIndividualWhoIsBothSpousesGetsOneLink()
    {
        var document = new GedcomBuilder().AddIndividual("@I1@").AddFamily("@F1@", "@I1@", "@I1@").Build();

        Assert.Single(document.Individuals[0].SpouseOfFamilies);
    }

    [Fact]
    public void UnknownFamilyMembersAreKept()
    {
        var family = new GedcomBuilder().AddFamily("@F1@", "@I1@", "@I2@").WithChild("@I3@").Build().Families[0];

        Assert.Equal("@I1@", family.Husband?.Xref);
        Assert.Equal("@I2@", family.Wife?.Xref);
        Assert.Equal("@I3@", Assert.Single(family.Children).Xref);
    }

    [Fact]
    public void WithChildAndWithChildrenIgnoreMissingAndRepeatedChildren()
    {
        var family = new GedcomBuilder()
            .AddFamily("@F1@", null, null)
                .WithChild("@I3@")
                .WithChild(null)
                .WithChildren("@I4@", null!, "@I3@", "@I5@")
                .WithChildren(null!)
            .Build().Families[0];

        Assert.Null(family.Husband);
        Assert.Null(family.Wife);
        Assert.Equal(["@I3@", "@I4@", "@I5@"], family.Children.Select(c => c.Xref));
    }

    [Fact]
    public void EachVoidChildIsKept()
    {
        // @VOID@ stands for a child without a record, so two of them are two children.
        var family = new GedcomBuilder().AddFamily("@F1@").WithChildren("@VOID@", "@VOID@").Build().Families[0];

        Assert.Equal(2, family.Children.Count);
    }

    [Fact]
    public void WithMarriageUpdatesTheSameEvent()
    {
        var family = new GedcomBuilder()
            .AddFamily("@F1@").WithMarriage("12 JUN 1990", "London").WithMarriage("13 JUN 1990")
            .Build().Families[0];

        var marriage = Assert.Single(family.Events);
        Assert.Equal(FamilyEventKind.Marriage, marriage.Kind);
        Assert.Equal("13 JUN 1990", marriage.Detail.Date?.Raw);
        Assert.Equal("London", marriage.Detail.Place?.Name);
        Assert.False(marriage.Occurred);
    }

    [Fact]
    public void AddMultimediaAndItsSettersFillOneFile()
    {
        var document = new GedcomBuilder()
            .AddMultimedia("@M1@", "Portrait", "portrait.jpg", "jpg")
            .AddMultimedia("@M2@", "Old", "old.gif", "gif").WithTitle("New").WithFilePath("new.bmp").WithFormat("bmp")
            .AddMultimedia("@M3@")
            .AddMultimedia("@M4@", "Title only")
            .AddMultimedia("@M5@", filePath: "photo.jpg")
            .Build();

        AssertFile(document.Multimedia[0], "portrait.jpg", "Portrait", "image/jpeg");
        AssertFile(document.Multimedia[1], "new.bmp", "New", "image/bmp");
        Assert.Empty(document.Multimedia[2].Files);
        AssertFile(document.Multimedia[3], null, "Title only", null);
        AssertFile(document.Multimedia[4], "photo.jpg", null, null);
    }

    [Theory]
    [InlineData(V70, "jpg", "image/jpeg")]
    [InlineData(V70, "JPEG", "image/jpeg")]
    [InlineData(V70, "image/jpeg", "image/jpeg")]
    [InlineData(V70, "png", "image/png")]
    [InlineData(V70, "image/png", "image/png")]
    [InlineData(V70, "pdf", "application/pdf")]
    [InlineData(V70, "application/pdf", "application/pdf")]
    [InlineData(V70, "xyz", "xyz")]
    [InlineData(V70, "video/mp4", "video/mp4")]
    [InlineData(V551, "jpg", "jpg")]
    [InlineData(V551, "image/jpeg", "jpg")]
    [InlineData(V551, "png", "png")]
    [InlineData(V551, "image/png", "png")]
    [InlineData(V551, "pdf", "pdf")]
    [InlineData(V551, "application/pdf", "pdf")]
    [InlineData(V551, "xyz", "xyz")]
    [InlineData(V551, "video/mp4", "video/mp4")]
    public void TheFormatIsStoredInTheFormOfTheVersion(GedcomSpecVersion version, string format, string expected)
    {
        var document = new GedcomBuilder(version).AddMultimedia("@M1@").WithFormat(format).Build();

        Assert.Equal(expected, document.Multimedia[0].Files[0].Format);
    }

    [Fact]
    public void LinkToAddsOneRecordLevelLinkPerTargetEvenBeforeTheTargetIsAdded()
    {
        var document = new GedcomBuilder()
            .AddMultimedia("@M1@").LinkTo("@I1@").LinkTo("@F1@").LinkTo("@I1@").LinkTo(null)
            .AddMultimedia("@M2@").LinkTo("@I1@")
            .AddIndividual("@I1@")
            .AddFamily("@F1@")
            .Build();

        Assert.Equal(["@M1@", "@M2@"], document.Individuals[0].Media.Select(m => m.MultimediaXref));
        Assert.Equal(["@M1@"], document.Families[0].Media.Select(m => m.MultimediaXref));
    }

    [Theory]
    [InlineData("@I9@")]
    [InlineData("@M1@")]
    [InlineData("@VOID@")]
    public void LinkToAnUnknownXrefThrows(string target)
    {
        var builder = new GedcomBuilder().AddMultimedia("@M1@", "Secret title").LinkTo(target);

        var exception = Assert.Throws<ArgumentException>(() => builder.Build());

        Assert.Contains("@M1@", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Secret", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildWorksOnceAMissingLinkTargetIsAdded()
    {
        var builder = new GedcomBuilder();
        builder.AddMultimedia("@M1@").LinkTo("@I1@");
        Assert.Throws<ArgumentException>(() => builder.Build());

        builder.AddIndividual("@I1@");

        Assert.Single(builder.Build().Individuals[0].Media);
    }

    [Fact]
    public void DuplicateXrefThrows()
    {
        var builder = new GedcomBuilder();
        builder.AddIndividual("@X1@");
        builder.AddFamily("@X2@");
        builder.AddMultimedia("@X3@");

        foreach (var xref in new[] { "@X1@", "@X2@", "@X3@" })
        {
            Assert.Contains(xref, Assert.Throws<ArgumentException>(() => builder.AddIndividual(xref, "Secret")).Message, StringComparison.Ordinal);
            Assert.Throws<ArgumentException>(() => builder.AddFamily(xref));
            Assert.Throws<ArgumentException>(() => builder.AddMultimedia(xref));
        }

        var document = builder.Build();
        Assert.Single(document.Individuals);
        Assert.Single(document.Families);
        Assert.Single(document.Multimedia);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("@VOID@")]
    public void ANewRecordNeedsAnXrefOfItsOwn(string? xref)
    {
        var builder = new GedcomBuilder();

        Assert.Equal("xref", Assert.ThrowsAny<ArgumentException>(() => builder.AddIndividual(xref!)).ParamName);
        Assert.Equal("xref", Assert.ThrowsAny<ArgumentException>(() => builder.AddFamily(xref!)).ParamName);
        Assert.Equal("xref", Assert.ThrowsAny<ArgumentException>(() => builder.AddMultimedia(xref!)).ParamName);
    }

    [Theory]
    [InlineData(V551, "")]
    [InlineData(V551, "I1")]
    [InlineData(V551, "@@")]
    [InlineData(V551, "@I1")]
    [InlineData(V551, "@#I1@")]
    [InlineData(V551, "@I@1@")]
    [InlineData(V551, "John Smith")]
    [InlineData(V551, "@John Smith@")]
    [InlineData(V551, "@I\u00011@")]
    [InlineData(V551, "@I\u007F1@")]
    [InlineData(V70, "")]
    [InlineData(V70, "I1")]
    [InlineData(V70, "@@")]
    [InlineData(V70, "@I1")]
    [InlineData(V70, "@I@1@")]
    [InlineData(V70, "@John Smith@")]
    [InlineData(V70, "@I\u00011@")]
    [InlineData(V70, "@i1@")]
    [InlineData(V70, "@I-1@")]
    [InlineData(V70, "@\u00C91@")]
    [InlineData(V70, "@I\u06611@")]
    public void AMalformedXrefThrowsFromTheCallThatGetsItAndIsNotShown(GedcomSpecVersion version, string xref)
    {
        var builder = new GedcomBuilder(version);
        var family = builder.AddFamily("@F1@");
        var media = builder.AddMultimedia("@M1@");

        AssertRejected("xref", () => builder.AddIndividual(xref));
        AssertRejected("xref", () => builder.AddFamily(xref));
        AssertRejected("xref", () => builder.AddMultimedia(xref));
        AssertRejected("husbandXref", () => builder.AddFamily("@F2@", xref));
        AssertRejected("wifeXref", () => builder.AddFamily("@F2@", "@I1@", xref));
        AssertRejected("childXref", () => family.WithChild(xref));
        AssertRejected("childXrefs", () => family.WithChildren("@I1@", xref));
        AssertRejected("xref", () => media.LinkTo(xref));

        // A rejected call changes nothing.
        var document = builder.Build();
        Assert.Empty(document.Individuals);
        Assert.Empty(Assert.Single(document.Families).Children);
        Assert.Single(document.Multimedia);

        void AssertRejected(string parameter, Action call)
        {
            var exception = Assert.ThrowsAny<ArgumentException>(call);
            Assert.Equal(parameter, exception.ParamName);

            // The message has @I1@ as an example, so that is taken out first.
            var value = xref.Trim('@');
            if (value.Length > 0)
            {
                Assert.DoesNotContain(value, exception.Message.Replace("@I1@", "", StringComparison.Ordinal), StringComparison.Ordinal);
            }
        }
    }

    [Theory]
    [InlineData(V70, "@A_Z09@")]
    [InlineData(V70, "@_@")]
    [InlineData(V70, "@1@")]
    [InlineData(V551, "@i-1:\u00E9@")]
    public void EveryCallTakesAWellFormedXref(GedcomSpecVersion version, string xref)
    {
        var document = new GedcomBuilder(version)
            .AddIndividual(xref)
            .AddFamily("@F1@", xref, xref).WithChild(xref)
            .AddMultimedia("@M1@").LinkTo(xref)
            .Build();

        WriterTestHelper.WriteAndReread(document);
        Assert.Single(document.Individuals[0].Media);
    }

    [Fact]
    public void AVoidFamilyMemberIsKept()
    {
        var family = new GedcomBuilder().AddFamily("@F1@", "@VOID@", "@VOID@").Build().Families[0];

        Assert.Equal("@VOID@", family.Husband?.Xref);
        Assert.Equal("@VOID@", family.Wife?.Xref);
    }

    [Fact]
    public void NamesAndEventsAreWrittenBeforeTheFamilyLinksAndInListOrder()
    {
        var document = new GedcomBuilder().AddIndividual("@I1@", "John").WithDeath(null).WithBirth(null).AddFamily("@F1@", "@I1@").Build();
        Assert.Equal(["1 NAME John", "1 DEAT Y", "1 BIRT Y", "1 FAMS @F1@"], Lines());

        document.Individuals[0].Names.Insert(0, new PersonalName { Value = "Jack" });
        document.Individuals[0].Events.Insert(1, new IndividualEvent { Kind = IndividualEventKind.Will, Occurred = true });
        Assert.Equal(["1 NAME Jack", "1 NAME John", "1 DEAT Y", "1 WILL Y", "1 BIRT Y", "1 FAMS @F1@"], Lines());

        string[] Lines() =>
            [.. new GedcomExportWriter().WriteToString(document).Split("\r\n").SkipWhile(l => l != "0 @I1@ INDI").Skip(1).TakeWhile(l => l[0] != '0').Where(l => l[0] == '1')];
    }

    [Fact]
    public void ALowerSourceOrderPutsANewNameAndEventFirst()
    {
        var document = new GedcomBuilder().AddIndividual("@I1@", "John").WithBirth("1900").Build();
        var individual = document.Individuals[0];
        individual.Names.Insert(0, new PersonalName { Value = "Jack", SourceOrder = -1 });
        individual.Events.Insert(0, new IndividualEvent { Kind = IndividualEventKind.Birth, Occurred = true, SourceOrder = -1 });

        var (_, _, reread) = WriterTestHelper.WriteAndReread(document);

        Assert.Equal(["Jack", "John"], reread.Individuals[0].Names.Select(n => n.Value));
        Assert.Equal([true, false], reread.Individuals[0].Events.Select(e => e.Occurred));
    }

    [Fact]
    public void RecordsJoinInCallOrderWithoutChaining()
    {
        var builder = new GedcomBuilder();
        var first = builder.AddIndividual("@I2@");
        builder.AddIndividual("@I1@");
        var family = builder.AddFamily("@F1@");
        var media = builder.AddMultimedia("@M1@");
        first.WithBirth("1900");
        family.WithChild("@I1@");
        media.LinkTo("@I2@");

        var document = builder.Build();

        Assert.Equal(["@I2@", "@I1@"], document.Individuals.Select(i => i.Xref));
        Assert.Single(document.Individuals[0].Events);
        Assert.Single(document.Individuals[0].Media);
        Assert.Single(document.Individuals[1].ChildOfFamilies);
        Assert.Single(document.Families);
        Assert.Single(document.Multimedia);
    }

    [Fact]
    public void EveryBuilderCanAddEveryRecordAndBuild()
    {
        var builder = new GedcomBuilder();
        var individual = builder.AddIndividual("@I1@");
        var family = builder.AddFamily("@F1@");
        var media = builder.AddMultimedia("@M1@");

        individual.AddIndividual("@I2@", "A", "B", Sex.Female);
        individual.AddFamily("@F2@", "@I1@", "@I2@");
        individual.AddMultimedia("@M2@", "T", "p", "gif");
        family.AddIndividual("@I3@", "A", "B", Sex.Female);
        family.AddFamily("@F3@", "@I1@", "@I2@");
        family.AddMultimedia("@M3@", "T", "p", "gif");
        media.AddIndividual("@I4@", "A", "B", Sex.Female);
        media.AddFamily("@F4@", "@I1@", "@I2@");
        media.AddMultimedia("@M4@", "T", "p", "gif");

        foreach (var document in new[] { builder.Build(), individual.Build(), family.Build(), media.Build() })
        {
            Assert.Equal(4, document.Individuals.Count);
            Assert.All(document.Individuals.Skip(1), i =>
            {
                Assert.Equal("A /B/", i.Names[0].Value);
                Assert.Equal(Sex.Female, i.Sex?.Known);
            });
            Assert.Equal(4, document.Families.Count);
            Assert.All(document.Families.Skip(1), f => Assert.Equal(("@I1@", "@I2@"), (f.Husband?.Xref, f.Wife?.Xref)));
            Assert.Equal(4, document.Multimedia.Count);
            Assert.All(document.Multimedia.Skip(1), m => AssertFile(m, "p", "T", "image/gif"));
        }
    }

    [Theory]
    [InlineData(V551)]
    [InlineData(V70)]
    public void EachBuildGivesANewIndependentDocument(GedcomSpecVersion version)
    {
        var builder = FullTree(version);
        var first = builder.Build();
        var expected = Write(first);

        Assert.Equal(expected, Write(builder.Build()));

        first.Header.Copyright = "changed";
        first.Header.Format!.Version = "changed";
        foreach (var individual in first.Individuals)
        {
            individual.Xref = "@CHANGED@";
            individual.Names[0].Value = "changed";
            individual.Names[0].Pieces.Givens.Clear();
            individual.Events.ForEach(e => e.Detail.Place = new Place { Name = "changed" });
            individual.SpouseOfFamilies.Clear();
            individual.ChildOfFamilies.Clear();
            individual.Media.Clear();
        }

        first.Families[0].Husband!.Xref = "@CHANGED@";
        first.Families[0].Children[0].Xref = "@CHANGED@";
        first.Families[0].Events[0].Detail.Place!.Name = "changed";
        first.Multimedia[0].Files[0].Path = "changed";
        first.Submitters.Clear();

        Assert.Equal(expected, Write(builder.Build()));
    }

    [Fact]
    public void AContextOverABuiltDocumentFindsTheRelatives()
    {
        var document = FullTree(V70).Build();
        var tree = document.ToContext();
        var john = document.Individuals[0];
        var jane = document.Individuals[1];
        var bobby = document.Individuals[2];

        Assert.Equal(document.Individuals.Skip(2), tree.ChildrenOf(john));
        Assert.Equal([jane], tree.SpousesOf(john));
        Assert.Equal([john, jane], tree.ParentsOf(bobby));
        Assert.Equal([document.Multimedia[0]], tree.MediaFor("@F1@"));
    }

    [Fact]
    public void VoidMembersAreRefusedInA551Build()
    {
        var builder = new GedcomBuilder(V551);
        var family = builder.AddFamily("@F1@", "@I1@");

        Assert.Equal("husbandXref", Assert.Throws<ArgumentException>(() => builder.AddFamily("@F2@", "@VOID@")).ParamName);
        Assert.Equal("wifeXref", Assert.Throws<ArgumentException>(() => builder.AddFamily("@F2@", null, "@VOID@")).ParamName);
        Assert.Equal("childXref", Assert.Throws<ArgumentException>(() => family.WithChild("@VOID@")).ParamName);
        Assert.Equal("childXrefs", Assert.Throws<ArgumentException>(() => family.WithChildren("@I2@", "@VOID@")).ParamName);

        // A refused call changes nothing.
        var document = builder.Build();
        Assert.Equal("@F1@", Assert.Single(document.Families).Xref);
        Assert.Empty(document.Families[0].Children);

        // GEDCOM 7.0 has @VOID@ for a member without a record.
        var seven = new GedcomBuilder(V70).AddFamily("@F1@", "@VOID@", "@VOID@").WithChild("@VOID@").WithChildren("@VOID@").Build();
        Assert.Equal("@VOID@", seven.Families[0].Husband?.Xref);
        Assert.Equal("@VOID@", seven.Families[0].Wife?.Xref);
        Assert.Equal(["@VOID@", "@VOID@"], seven.Families[0].Children.Select(c => c.Xref));
    }

    [Theory]
    [InlineData(V551)]
    [InlineData(V70)]
    public void SurnameSlashesAreRemoved(GedcomSpecVersion version)
    {
        var document = new GedcomBuilder(version)
            .AddIndividual("@I1@", "John", "/Smith/")
            .AddIndividual("@I2@", " /Ann/ ", " / Doe / ")
            .AddIndividual("@I3@", null, "/Smith/Jones/")
            .Build();

        var john = Assert.Single(document.Individuals[0].Names);
        Assert.Equal("John /Smith/", john.Value);
        Assert.Equal(["Smith"], john.Pieces.Surnames);
        Assert.Equal(["John"], john.Pieces.Givens);
        var ann = Assert.Single(document.Individuals[1].Names);
        Assert.Equal("Ann /Doe/", ann.Value);
        Assert.Equal(["Ann"], ann.Pieces.Givens);
        Assert.Equal(["Doe"], ann.Pieces.Surnames);

        // A slash inside the surname stays in the piece.
        var smithJones = Assert.Single(document.Individuals[2].Names);
        Assert.Equal("/Smith Jones/", smithJones.Value);
        Assert.Equal(["Smith/Jones"], smithJones.Pieces.Surnames);

        var lines = Write(document).Split('\n');
        Assert.Contains("1 NAME John /Smith/", lines);
        Assert.Contains("2 SURN Smith", lines);
        Assert.DoesNotContain("2 SURN /Smith/", lines);
    }

    [Theory]
    [InlineData(V551, " jpg ", "jpg")]
    [InlineData(V70, " jpg ", "image/jpeg")]
    [InlineData(V70, "\timage/png\r\n", "image/png")]
    [InlineData(V70, " xyz ", "xyz")]
    public void FormatsAndDatesAreTrimmed(GedcomSpecVersion version, string format, string expected)
    {
        var document = new GedcomBuilder(version)
            .AddIndividual("@I1@")
                .WithBirth(" 1 JAN 1900 ", " Place ")
                .WithDeath("\t2 FEB 1980\n")
                .WithEvent(IndividualEventKind.Burial, " 3 MAR 1980 ")
            .AddFamily("@F1@").WithMarriage("  ABT 1925  ")
            .AddMultimedia("@M1@", format: format)
            .AddMultimedia("@M2@", filePath: "a.jpg").WithFormat(format)
            .Build();

        var events = document.Individuals[0].Events;
        Assert.Equal(["1 JAN 1900", "2 FEB 1980", "3 MAR 1980"], events.Select(e => e.Detail.Date?.Raw));
        Assert.Equal(" Place ", events[0].Detail.Place?.Name);
        Assert.Equal("ABT 1925", document.Families[0].Events[0].Detail.Date?.Raw);
        Assert.Equal(expected, document.Multimedia[0].Files[0].Format);
        Assert.Equal(expected, document.Multimedia[1].Files[0].Format);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public void ABlankFormatOrDateIsNone(string? text)
    {
        var document = new GedcomBuilder()
            .AddIndividual("@I1@").WithBirth(text).WithDeath(text, "Place")
            .AddMultimedia("@M1@", filePath: "a.jpg", format: text)
            .Build();

        var events = document.Individuals[0].Events;
        Assert.Null(events[0].Detail.Date);
        Assert.True(events[0].Occurred);
        Assert.Null(events[1].Detail.Date);
        Assert.False(events[1].Occurred);
        Assert.Null(document.Multimedia[0].Files[0].Format);
    }

    [Fact]
    public void WithChildAndLinkToIgnoreNull()
    {
        var document = new GedcomBuilder()
            .AddIndividual("@I1@")
            .AddFamily("@F1@").WithChild(null).WithChild("@I1@").WithChild(null)
            .AddMultimedia("@M1@").LinkTo(null).LinkTo("@I1@").LinkTo(null)
            .Build();

        Assert.Equal(["@I1@"], document.Families[0].Children.Select(c => c.Xref));
        Assert.Equal(["@M1@"], document.Individuals[0].Media.Select(m => m.MultimediaXref));
        Assert.Empty(document.Families[0].Media);
    }

    private static GedcomBuilder FullTree(GedcomSpecVersion version)
    {
        var builder = new GedcomBuilder(version);
        builder
            .AddIndividual("@I1@", "John", "Doe", Sex.Male)
                .WithBirth("1 JAN 1900", "New York, USA")
                .WithEvent(IndividualEventKind.Christening, "10 JAN 1900", "Church")
                .WithEvent(IndividualEventKind.Census, "1920", "Boston, USA")
                .WithDeath("1 JAN 1980", "Boston, USA")
                .WithEvent(IndividualEventKind.Burial, null)
            .AddIndividual("@I2@", "Jane", "Smith", Sex.Female)
                .WithBirth("ABT 1905")
                .WithDeath(null)
            .AddIndividual("@I3@", "Bobby", null, Sex.Unknown)
            .AddIndividual("@I4@", "Ann", "Doe")
                .WithSex(Sex.Female)
            .AddIndividual("@I5@", null, "Doe")
            .AddFamily("@F1@", "@I1@", "@I2@")
                .WithMarriage("1 JUN 1925", "Chicago, USA")
                .WithChild("@I3@")
                .WithChildren("@I4@", "@I5@")
            .AddMultimedia("@M1@", "Family Portrait", "portrait.jpg", "jpg")
                .LinkTo("@F1@")
                .LinkTo("@I1@")
            .AddMultimedia("@M2@")
                .WithTitle("Will")
                .WithFilePath("will.pdf")
                .WithFormat("pdf")
                .LinkTo("@I1@");
        return builder;
    }

    private static string Write(GedcomDocument document) => new GedcomExportWriter().WriteToString(document, WriterTestHelper.Lf);

    private static void AssertEvent(IndividualEvent actual, IndividualEventKind kind, string? date, string? place)
    {
        Assert.Equal(kind, actual.Kind);
        Assert.Equal(date, actual.Detail.Date?.Raw);
        Assert.Equal(place, actual.Detail.Place?.Name);
        Assert.Null(actual.Value);
    }

    private static void AssertFile(MultimediaRecord record, string? path, string? title, string? format)
    {
        var file = Assert.Single(record.Files);
        Assert.Equal(path, file.Path);
        Assert.Equal(title, file.Title);
        Assert.Equal(format, file.Format);
    }
}
