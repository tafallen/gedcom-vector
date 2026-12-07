using System;
using System.Linq;
using Gedcom.Vector;
using Gedcom.Vector.Builder;
using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary>Tests of the 1.x builder, kept until it is ported.</summary>
public class LegacyGedcomBuilderTests
{
    [Fact]
    public void FamilyBuilderEdgeCasesHandledCorrectly()
    {
        var result = new GedcomBuilder()
            .AddFamily("@F1@", "@I1@", "@I2@")
                .WithMarriage("12 JUN 1990")
                .WithMarriage(null, "London")
                .WithChild("@I3@")
                .WithChildren("@I4@", null!, "@I5@")
                .WithChildren(null!)
            .AddPerson("@I1@", "Father", "Doe")
            .AddFamily("@F2@")
            .AddMedia("@M1@", "Photo")
            .Build();

        Assert.Equal(2, result.Families.Count);
        var f1 = result.Families.First(f => f.XrefId == "@F1@");
        Assert.Equal("London", f1.MarriagePlace);
        Assert.Contains("@I3@", f1.ChildXrefs);
        Assert.Contains("@I4@", f1.ChildXrefs);
        Assert.Contains("@I5@", f1.ChildXrefs);
    }

    [Fact]
    public void MediaBuilderMimeTypeResolutionAndEdgeCases()
    {
        var result = new GedcomBuilder()
            .AddMedia("@M1@", "Photo 1", "image.png", "png")
                .LinkTo("@I1@")
                .LinkTo(null!)
            .AddMedia("@M2@")
                .WithTitle("Doc")
                .WithFilePath("file.pdf")
                .WithFormat("pdf")
            .AddMedia("@M3@")
                .WithFormat("gif")
            .AddMedia("@M4@")
                .WithFormat("xyz")
            .AddPerson("@I1@", "John", "Doe")
            .Build();

        Assert.Equal(4, result.Media.Count);
        Assert.Equal("image/png", result.Media[0].MimeType);
        Assert.Single(result.Media[0].LinkedXrefIds);

        Assert.Equal("application/pdf", result.Media[1].MimeType);
        Assert.Equal("image/gif", result.Media[2].MimeType);
        Assert.Equal("xyz", result.Media[3].MimeType);
    }

    [Fact]
    public void PersonBuilderEdgeCasesAndEvents()
    {
        var result = new GedcomBuilder()
            .AddPerson("@I1@", "John", "Doe", PersonSex.Male)
                .WithBirth("1 JAN 1900")
                .WithBirth(null, "New York")
                .WithDeath("1 JAN 1980")
                .WithDeath(null, "Boston")
                .WithSex(PersonSex.Female)
                .WithEvent(FamTreeEventType.Christening, "10 JAN 1900", "Church")
            .AddPerson("@I2@")
                .AddMedia("@M1@", "Doc")
            .Build();

        var person = result.Persons.First(p => p.XrefId == "@I1@");
        Assert.Equal(PersonSex.Female, person.Sex);
        Assert.Equal("New York", person.BirthPlace);
        Assert.Equal("Boston", person.DeathPlace);

        Assert.Single(result.Events);
        Assert.Equal(FamTreeEventType.Christening, result.Events[0].EventType);
    }

    [Fact]
    public void BuilderConstructsValidGedcomParseResult()
    {
        var result = new GedcomBuilder()
            .AddPerson("@I1@", "John", "Doe", PersonSex.Male)
                .WithBirth("1 JAN 1900", "New York, USA")
                .WithDeath("1 JAN 1980", "Boston, USA")
                .WithEvent(FamTreeEventType.Census, "1920", "Boston, USA")
            .AddPerson("@I2@", "Jane", "Smith", PersonSex.Female)
                .WithBirth("1 JUN 1905")
            .AddPerson("@I3@", "Bobby", "Doe", PersonSex.Male)
            .AddFamily("@F1@", "@I1@", "@I2@")
                .WithMarriage("1 JUN 1925", "Chicago, USA")
                .WithChild("@I3@")
            .AddMedia("@M1@", "Family Portrait", "portrait.jpg", "jpg")
                .LinkTo("@F1@")
            .Build();

        Assert.Equal(3, result.Persons.Count);
        Assert.Single(result.Families);
        Assert.Single(result.Events);
        Assert.Single(result.Media);

        var john = result.Persons.FirstOrDefault(p => p.XrefId == "@I1@");
        Assert.NotNull(john);
        Assert.Equal("John", john.FirstName);
        Assert.Equal("Doe", john.LastName);
        Assert.Equal(PersonSex.Male, john.Sex);
        Assert.Equal("1 JAN 1900", john.BirthDate);
        Assert.Equal("New York, USA", john.BirthPlace);
        Assert.Equal("1 JAN 1980", john.DeathDate);

        var censusEvent = result.Events.FirstOrDefault(e => e.EventType == FamTreeEventType.Census);
        Assert.NotNull(censusEvent);
        Assert.Equal("@I1@", censusEvent.PersonXrefId);
        Assert.Equal("1920", censusEvent.Date);

        var family = result.Families.FirstOrDefault(f => f.XrefId == "@F1@");
        Assert.NotNull(family);
        Assert.Equal("@I1@", family.HusbandXref);
        Assert.Equal("@I2@", family.WifeXref);
        Assert.Contains("@I3@", family.ChildXrefs);
        Assert.Equal("1 JUN 1925", family.MarriageDate);

        var media = result.Media.FirstOrDefault(m => m.XrefId == "@M1@");
        Assert.NotNull(media);
        Assert.Equal("Family Portrait", media.Title);
        Assert.Equal("portrait.jpg", media.FilePath);
        Assert.Equal("image/jpeg", media.MimeType);
        Assert.Contains("@F1@", media.LinkedXrefIds);
    }

    [Fact]
    public void BuildersValidationAndChainingBranchCoverage()
    {
        Assert.Throws<ArgumentNullException>(() => new PersonBuilder(null!, "@I1@", "John", "Doe", PersonSex.Male));
        Assert.Throws<ArgumentNullException>(() => new FamilyBuilder(null!, "@F1@", "@I1@", "@I2@"));
        Assert.Throws<ArgumentNullException>(() => new MediaBuilder(null!, "@M1@", "Test", null, null));

        var result = new GedcomBuilder()
            .AddPerson("@I1@", "John", "Doe", PersonSex.Male)
                .WithBirth("1 JAN 1900")
                .WithDeath("1 JAN 1980")
            .AddFamily("@F1@", "@I1@", "@I2@")
                .WithMarriage("1 JUN 1920")
            .AddMedia("@M1@", "Test", null, null)
                .WithTitle("Test")
            .Build();

        Assert.Single(result.Persons);
        Assert.Single(result.Families);
        Assert.Single(result.Media);
    }
}
