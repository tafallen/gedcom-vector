using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Writing;
using Xunit;

namespace Gedcom.Vector.Tests;

/// <summary>Sources, repositories, shared notes and submitters on the tree context, which all work the same way.</summary>
public class GedcomSourceContextTests
{
    private static readonly Dictionary<string, Kind> Kinds = new(StringComparer.Ordinal)
    {
        ["source"] = new(
            'S',
            xref => new SourceRecord { Xref = xref, Title = "Register" },
            (tree, xref) => tree.GetSource(xref),
            (tree, record) => tree.AddSource((SourceRecord)record!),
            document => document.Sources,
            tree => tree.NewXref<SourceRecord>(),
            (tree, xref) => tree.DeleteSource(xref),
            tree => Person(tree).Citations,
            xref => new SourceCitation { SourceXref = xref }),
        ["repository"] = new(
            'R',
            xref => new RepositoryRecord { Xref = xref, Name = "Archive" },
            (tree, xref) => tree.GetRepository(xref),
            (tree, record) => tree.AddRepository((RepositoryRecord)record!),
            document => document.Repositories,
            tree => tree.NewXref<RepositoryRecord>(),
            (tree, xref) => tree.DeleteRepository(xref),
            tree => Holding(tree).RepositoryCitations,
            xref => new RepositoryCitation { RepositoryXref = xref }),
        ["sharedNote"] = new(
            'N',
            xref => new SharedNoteRecord { Xref = xref, Text = "Shared" },
            (tree, xref) => tree.GetSharedNote(xref),
            (tree, record) => tree.AddSharedNote((SharedNoteRecord)record!),
            document => document.SharedNotes,
            tree => tree.NewXref<SharedNoteRecord>(),
            (tree, xref) => tree.DeleteSharedNote(xref),
            tree => Person(tree).Notes,
            xref => new NoteStructure { SharedNoteXref = xref }),
        ["submitter"] = new(
            'U',
            xref => new SubmitterRecord { Xref = xref, Name = "Sam" },
            (tree, xref) => tree.GetSubmitter(xref),
            (tree, record) => tree.AddSubmitter((SubmitterRecord)record!),
            document => document.Submitters,
            tree => tree.NewXref<SubmitterRecord>(),
            (tree, xref) => tree.DeleteSubmitter(xref),
            tree => Person(tree).SubmitterXrefs,
            xref => xref),
    };

    public static TheoryData<string> KindNames => [.. Kinds.Keys];

    // The people @I1@ and @I2@ and the family @F1@.
    private static GedcomTreeContext Tree() =>
        TreeDocuments.Create(["@I1@", "@I2@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@")).ToContext();

    private static Individual Person(GedcomTreeContext tree) => tree.GetIndividual("@I1@")!;

    // The source whose repository citations the repository tests use.
    private static SourceRecord Holding(GedcomTreeContext tree)
    {
        if (tree.GetSource("@S90@") is not { } source)
        {
            source = new SourceRecord { Xref = "@S90@" };
            tree.AddSource(source);
        }

        return source;
    }

    private static SourceCitation Citation(string xref) => new() { SourceXref = xref };

    private static string Text(GedcomDocument document, GedcomSpecVersion version = GedcomSpecVersion.Gedcom70) =>
        GedcomDocumentWriter.WriteToString(document, new GedcomWriteOptions { TargetVersion = version }, out _);

    private static List<GedcomDiagnosticCode> WriteCodes(GedcomDocument document, GedcomSpecVersion version)
    {
        GedcomDocumentWriter.WriteToString(document, new GedcomWriteOptions { TargetVersion = version }, out var result);
        return [.. result.Diagnostics.Select(d => d.Code)];
    }

    private static GedcomDocument Reopen(string text)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return GedcomDocumentReader.Read(stream, new GedcomReadOptions { MapModel = true }).Document;
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void AddIsFoundAtOnce(string name)
    {
        var kind = Kinds[name];
        var tree = Tree();
        kind.Add(tree, kind.Create(kind.Xref(7)));
        var record = kind.Create(kind.Xref(1));
        kind.Add(tree, record);

        var list = kind.Records(tree.Document);
        Assert.Equal(2, list.Count);
        Assert.Same(record, list[1]);
        Assert.Same(record, kind.Get(tree, kind.Xref(1)));
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void GetFindsTheRecordsOfADocument(string name)
    {
        var kind = Kinds[name];
        var document = Tree().Document;
        var first = kind.Create(kind.Xref(1));
        kind.Records(document).Add(first);
        kind.Records(document).Add(kind.Create(kind.Xref(1)));
        kind.Records(document).Add(kind.Create(""));
        document.Multimedia.Add(new MultimediaRecord { Xref = "@O1@" });
        var tree = document.ToContext();

        Assert.Same(first, kind.Get(tree, kind.Xref(1)));
        Assert.Null(kind.Get(tree, kind.Xref(2)));
        Assert.Null(kind.Get(tree, "@I1@"));
        Assert.Null(kind.Get(tree, "@O1@"));
        Assert.Null(kind.Get(tree, ""));
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void RefreshSeesADirectChange(string name)
    {
        var kind = Kinds[name];
        var tree = Tree();
        var record = kind.Create(kind.Xref(1));
        kind.Records(tree.Document).Add(record);

        Assert.Null(kind.Get(tree, kind.Xref(1)));
        tree.Refresh();
        Assert.Same(record, kind.Get(tree, kind.Xref(1)));
    }

    [Fact]
    public void AddCountsItsPointers()
    {
        var tree = Tree();
        Assert.Equal("@O1@", tree.NewXref<MultimediaRecord>());

        tree.AddSource(new SourceRecord { Xref = "@S1@", Media = { new MultimediaLink { MultimediaXref = "@O5@" } } });
        Assert.Equal("@O6@", tree.NewXref<MultimediaRecord>());
        tree.AddSubmitter(new SubmitterRecord { Xref = "@U1@", Media = { new MultimediaLink { MultimediaXref = "@O15@" } } });
        Assert.Equal("@O16@", tree.NewXref<MultimediaRecord>());
        tree.AddSharedNote(new SharedNoteRecord { Xref = "@N1@", Citations = { new SourceCitation { SourceXref = "@S5@" } } });
        Assert.Equal("@S6@", tree.NewXref<SourceRecord>());
        tree.AddRepository(new RepositoryRecord { Xref = "@R1@", Notes = { new NoteStructure { SharedNoteXref = "@N5@" } } });
        Assert.Equal("@N6@", tree.NewXref<SharedNoteRecord>());
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void AddThrowsForAnXrefInUse(string name)
    {
        var kind = Kinds[name];
        var document = Tree().Document;
        foreach (var other in Kinds.Values)
        {
            other.Records(document).Add(other.Create(other.Xref(1)));
        }

        document.Multimedia.Add(new MultimediaRecord { Xref = "@O1@" });
        document.Submission = new SubmissionRecord { Xref = "@B1@" };
        document.ExtensionRecords.Add(new ExtensionRecord { Structure = new GedcomStructure { Tag = "_X", Xref = "@X1@" } });
        var tree = document.ToContext();

        foreach (var xref in new[] { "@I1@", "@F1@", "@O1@", "@S1@", "@R1@", "@N1@", "@U1@", "@B1@", "@X1@" })
        {
            Assert.Equal(name, Assert.Throws<ArgumentException>(() => kind.Add(tree, kind.Create(xref))).ParamName);
        }

        Assert.Single(kind.Records(document));
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void AddThrowsForAnUnusableXref(string name)
    {
        var kind = Kinds[name];
        var tree = Tree();
        foreach (var xref in new[] { "", "@VOID@" })
        {
            Assert.Equal(name, Assert.Throws<ArgumentException>(() => kind.Add(tree, kind.Create(xref))).ParamName);
        }

        Assert.Empty(kind.Records(tree.Document));
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void AddAndGetThrowForNull(string name)
    {
        var kind = Kinds[name];
        Assert.Equal(name, Assert.Throws<ArgumentNullException>(() => kind.Add(Tree(), null)).ParamName);
        Assert.Equal("xref", Assert.Throws<ArgumentNullException>(() => kind.Get(Tree(), null!)).ParamName);
    }

    [Fact]
    public void MediaForServesAnAddedSourceAndSubmitter()
    {
        var tree = Tree();
        var scan = new MultimediaRecord { Xref = "@O1@" };
        tree.AddMultimedia(scan);
        tree.AddSource(new SourceRecord { Xref = "@S1@", Media = { new MultimediaLink { MultimediaXref = "@O1@" } } });
        tree.AddSubmitter(new SubmitterRecord { Xref = "@U1@", Media = { new MultimediaLink { MultimediaXref = "@O1@" } } });

        Assert.Same(scan, Assert.Single(tree.MediaFor("@S1@")));
        Assert.Same(scan, Assert.Single(tree.MediaFor("@U1@")));
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void DeleteRemovesTheRecordAndItsLinks(string name)
    {
        var kind = Kinds[name];
        var tree = Tree();
        kind.Add(tree, kind.Create(kind.Xref(1)));
        kind.Add(tree, kind.Create(kind.Xref(2)));
        kind.Links(tree).Add(kind.NewLink(kind.Xref(1)));
        var others = kind.Records(tree.Document).Count - 1;

        Assert.True(kind.Delete(tree, kind.Xref(1)));
        Assert.Null(kind.Get(tree, kind.Xref(1)));
        Assert.NotNull(kind.Get(tree, kind.Xref(2)));
        Assert.Equal(others, kind.Records(tree.Document).Count);
        Assert.Empty(kind.Links(tree));
        Assert.False(kind.Delete(tree, kind.Xref(1)));
    }

    // Walks the model by reflection, so that a place for a link added later fails here until the delete covers it.
    [Theory]
    [InlineData(
        "source", "Individuals.Citations", "Families.Citations", "Individuals.Names.Citations",
        "Individuals.Names.Translations.Citations", "Individuals.Notes.Citations", "Individuals.Associations.Citations",
        "Individuals.LdsOrdinances.Citations", "Individuals.NonEvents.Citations", "Individuals.Events.Detail.Citations",
        "Individuals.Attributes.Detail.Citations", "Families.Events.Detail.Citations", "SharedNotes.Citations",
        "Multimedia.Citations")]
    [InlineData("repository", "Sources.RepositoryCitations")]
    [InlineData(
        "sharedNote", "Header.Note", "Individuals.Notes", "Individuals.Change.Notes", "Individuals.Events.Detail.Place.Notes",
        "Individuals.Citations.Notes", "Sources.Data.Notes", "Sources.RepositoryCitations.Notes")]
    [InlineData(
        "submitter", "Header.SubmitterXref", "Submission.SubmitterXref", "Individuals.SubmitterXrefs",
        "Individuals.AncestorInterestXrefs", "Individuals.DescendantInterestXrefs", "Families.SubmitterXrefs")]
    public void DeleteRemovesTheLinkFromEveryPlaceInTheModel(string name, params string[] expected)
    {
        var kind = Kinds[name];
        var visited = new List<string>();
        var missed = new List<string>();
        Visit([], typeof(GedcomDocument));

        Assert.Empty(missed);
        Assert.Empty(expected.Except(visited));

        void Visit(List<PropertyInfo> path, Type type)
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var element = ModelReflection.ElementType(property);
                if (IsPlace(property, element))
                {
                    Check(path, property);
                }

                if (ModelReflection.IsModelClass(element) && property.Name != nameof(GedcomDocument.Diagnostics)
                    && path.Count(step => ModelReflection.ElementType(step) == element) < 2)
                {
                    Visit([.. path, property], element);
                }
            }
        }

        bool IsPlace(PropertyInfo property, Type element) => name == "submitter"
            ? element == typeof(string) && (property.Name.StartsWith("SubmitterXref", StringComparison.Ordinal)
                || property.Name.EndsWith("InterestXrefs", StringComparison.Ordinal))
            : element == kind.NewLink("").GetType();

        void Check(List<PropertyInfo> path, PropertyInfo property)
        {
            var place = string.Join('.', path.Append(property).Select(step => step.Name));
            visited.Add(place);
            var (document, owner) = ModelReflection.Build(path);
            var link = kind.NewLink(kind.Xref(1));
            if (property.PropertyType.IsGenericType)
            {
                ((IList)property.GetValue(owner)!).Add(link);
            }
            else
            {
                property.SetValue(owner, link);
            }

            var tree = document.ToContext();
            kind.Add(tree, kind.Create(kind.Xref(1)));
            var counted = tree.CountLinksTo(kind.Xref(1));
            if (counted != 1 || !kind.Delete(tree, kind.Xref(1)) || tree.CountLinksTo(kind.Xref(1)) != 0
                || property.GetValue(owner) is not (null or IList { Count: 0 }))
            {
                missed.Add(place);
            }
        }
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void DeleteKeepsTheOtherLinks(string name)
    {
        var kind = Kinds[name];
        var tree = Tree();
        foreach (var number in new[] { 1, 2, 3 })
        {
            kind.Add(tree, kind.Create(kind.Xref(number)));
        }

        var second = kind.NewLink(kind.Xref(2));
        var third = kind.NewLink(kind.Xref(3));
        var links = kind.Links(tree);
        foreach (var link in new[] { kind.NewLink(kind.Xref(1)), second, kind.NewLink(kind.Xref(1)), third })
        {
            links.Add(link);
        }

        kind.Delete(tree, kind.Xref(1));

        Assert.Equal(2, links.Count);
        Assert.Same(second, links[0]);
        Assert.Same(third, links[1]);
        Assert.Equal(1, tree.CountLinksTo(kind.Xref(2)));
        Assert.Equal(1, tree.CountLinksTo(kind.Xref(3)));
    }

    [Fact]
    public void CountEqualsWhatDeleteRemoves()
    {
        var tree = Tree();
        tree.AddSource(new SourceRecord { Xref = "@S1@" });
        tree.AddSource(new SourceRecord { Xref = "@S2@" });
        var first = Citation("@S2@");
        first.Notes.Add(new NoteStructure { Text = "See", Citations = { Citation("@S1@"), Citation("@S1@") } });
        var second = Citation("@S1@");
        second.Notes.Add(new NoteStructure { Text = "See", Citations = { Citation("@S1@") } });
        Person(tree).Citations.AddRange([first, second]);

        Assert.Equal(4, tree.CountLinksTo("@S1@"));
        tree.DeleteSource("@S1@");
        Assert.Equal(0, tree.CountLinksTo("@S1@"));
        Assert.Same(first, Assert.Single(Person(tree).Citations));
        Assert.Empty(Assert.Single(first.Notes).Citations);
    }

    [Fact]
    public void DeleteKeepsOtherRecords()
    {
        var tree = Tree();
        tree.AddSource(new SourceRecord { Xref = "@S1@" });
        tree.AddMultimedia(new MultimediaRecord { Xref = "@O1@" });
        tree.AddSharedNote(new SharedNoteRecord { Xref = "@N1@" });
        var citation = Citation("@S1@");
        citation.Media.Add(new MultimediaLink { MultimediaXref = "@O1@" });
        citation.Notes.Add(new NoteStructure { SharedNoteXref = "@N1@" });
        Person(tree).Citations.Add(citation);
        tree.DeleteSource("@S1@");

        Assert.NotNull(tree.GetMultimedia("@O1@"));
        Assert.NotNull(tree.GetSharedNote("@N1@"));
        Assert.Single(tree.Document.Multimedia);
        Assert.Single(tree.Document.SharedNotes);
    }

    [Fact]
    public void DeleteSubmitterClearsTheHeaderAndTheSubmission()
    {
        var tree = Tree();
        tree.AddSubmitter(new SubmitterRecord { Xref = "@U1@", Name = "Sam" });
        tree.Document.Header.SubmitterXref = "@U1@";
        tree.Document.Submission = new SubmissionRecord { Xref = "@B1@", SubmitterXref = "@U1@" };
        Assert.Contains("SUBM @U1@", Text(tree.Document, GedcomSpecVersion.Gedcom551), StringComparison.Ordinal);
        tree.DeleteSubmitter("@U1@");

        Assert.Null(tree.Document.Header.SubmitterXref);
        Assert.Null(tree.Document.Submission.SubmitterXref);
        Assert.DoesNotContain("@U1@", Text(tree.Document, GedcomSpecVersion.Gedcom551), StringComparison.Ordinal);
    }

    [Fact]
    public void AnotherHeaderSubmitterAfterADeleteRoundTrips()
    {
        var document = Tree().Document;
        document.Submitters.Add(new SubmitterRecord { Xref = "@U9@", Name = "Header" });
        document.Header.SubmitterXref = "@U9@";
        var start = Reopen(Text(document, GedcomSpecVersion.Gedcom551));
        var writeCodes = WriteCodes(start, GedcomSpecVersion.Gedcom551);
        var tree = start.ToContext();
        tree.DeleteSubmitter("@U9@");
        tree.AddSubmitter(new SubmitterRecord { Xref = "@U10@", Name = "Next" });
        start.Header.SubmitterXref = "@U10@";
        var reopened = Reopen(Text(start, GedcomSpecVersion.Gedcom551));

        Assert.Equal(writeCodes, WriteCodes(start, GedcomSpecVersion.Gedcom551));
        Assert.Equal(start.Diagnostics.Select(d => d.Code), reopened.Diagnostics.Select(d => d.Code));
        Assert.Equal("@U10@", reopened.Header.SubmitterXref);
        Assert.Equal("Next", Assert.Single(reopened.Submitters).Name);
    }

    [Fact]
    public void DeleteDoesNotChangeTheRemovedRecord()
    {
        var tree = Tree();
        var source = new SourceRecord { Xref = "@S1@" };
        source.Notes.Add(new NoteStructure { Text = "See", Citations = { Citation("@S1@") } });
        tree.AddSource(source);
        tree.DeleteSource("@S1@");

        Assert.Equal("@S1@", Assert.Single(Assert.Single(source.Notes).Citations).SourceXref);
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void DeleteOfNoRecordChangesNothing(string name)
    {
        var kind = Kinds[name];
        var tree = Tree();
        kind.Add(tree, kind.Create(kind.Xref(1)));
        foreach (var xref in new[] { kind.Xref(1), kind.Xref(9), "@I2@" })
        {
            kind.Links(tree).Add(kind.NewLink(xref));
        }

        var before = Text(tree.Document);

        Assert.False(kind.Delete(tree, kind.Xref(9)));
        Assert.False(kind.Delete(tree, "@I2@"));
        Assert.False(kind.Delete(tree, ""));
        Assert.Equal(before, Text(tree.Document));
        Assert.Equal(3, kind.Links(tree).Count);
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void DeleteLeavesARecordOfAnotherTypeWithTheXref(string name)
    {
        var kind = Kinds[name];
        var document = Tree().Document;
        kind.Records(document).Add(kind.Create("@I1@"));
        var tree = document.ToContext();

        Assert.True(kind.Delete(tree, "@I1@"));
        Assert.Null(kind.Get(tree, "@I1@"));
        Assert.Same(document.Individuals[0], tree.GetIndividual("@I1@"));
        Assert.Equal("@I1@", tree.GetFamily("@F1@")!.Husband!.Xref);
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void DeleteLeavesPointersInExtensions(string name)
    {
        var kind = Kinds[name];
        var tree = Tree();
        kind.Add(tree, kind.Create(kind.Xref(1)));
        var structure = new GedcomStructure { Tag = "_X", Value = kind.Xref(1), ValueIsPointer = true };
        Person(tree).Extensions.Add(new GedcomExtension { Structure = structure });
        kind.Delete(tree, kind.Xref(1));

        Assert.Equal(kind.Xref(1), structure.Value);
        Assert.Single(Person(tree).Extensions);
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void DeleteWithADuplicateXref(string name)
    {
        var kind = Kinds[name];
        var document = Tree().Document;
        var second = kind.Create(kind.Xref(1));
        kind.Records(document).Add(kind.Create(kind.Xref(1)));
        kind.Records(document).Add(second);
        var tree = document.ToContext();
        kind.Links(tree).Add(kind.NewLink(kind.Xref(1)));
        kind.Delete(tree, kind.Xref(1));

        Assert.Same(second, kind.Get(tree, kind.Xref(1)));
        Assert.Same(second, Assert.Single(kind.Records(document).Cast<GedcomRecord>()));
        Assert.Empty(kind.Links(tree));
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void DeletedRecordCanBeAddedAgain(string name)
    {
        var kind = Kinds[name];
        var tree = Tree();
        var record = kind.Create(kind.Xref(1));
        kind.Add(tree, record);
        kind.Links(tree).Add(kind.NewLink(kind.Xref(1)));
        kind.Delete(tree, kind.Xref(1));
        kind.Add(tree, record);

        Assert.Same(record, kind.Get(tree, kind.Xref(1)));
        Assert.Equal(0, tree.CountLinksTo(kind.Xref(1)));
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void NewXrefDoesNotReuseADeletedXref(string name)
    {
        var kind = Kinds[name];
        foreach (var scanFirst in new[] { false, true })
        {
            var tree = Tree();
            kind.Add(tree, kind.Create(kind.Xref(2)));
            if (scanFirst)
            {
                Assert.Equal(kind.Xref(3), kind.NewXref(tree));
            }

            kind.Delete(tree, kind.Xref(2));
            Assert.Equal(kind.Xref(scanFirst ? 4 : 3), kind.NewXref(tree));
        }
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void DeleteWorksOnAHalfBuiltDocument(string name)
    {
        var kind = Kinds[name];
        var tree = Tree();
        kind.Add(tree, kind.Create(kind.Xref(1)));
        var links = kind.Links(tree);
        links.Add(null);
        links.Add(kind.NewLink(kind.Xref(1)));
        kind.Records(tree.Document).Insert(0, null);
        Person(tree).Events.Add(null!);
        Person(tree).Media.Add(null!);

        Assert.True(kind.Delete(tree, kind.Xref(1)));
        Assert.Null(kind.Records(tree.Document)[0]);
        Assert.Null(Assert.Single(links.Cast<object?>()));
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void DeleteCreatesNoLists(string name)
    {
        var kind = Kinds[name];
        var tree = Tree();
        Assert.False(kind.Delete(tree, kind.Xref(1)));
        Assert.Null(tree.Document.SourcesOrNull);
        Assert.Null(tree.Document.RepositoriesOrNull);
        Assert.Null(tree.Document.SharedNotesOrNull);
        Assert.Null(tree.Document.SubmittersOrNull);

        kind.Add(tree, kind.Create(kind.Xref(1)));
        kind.Delete(tree, kind.Xref(1));
        Assert.Null(Person(tree).CitationsOrNull);
        Assert.Null(Person(tree).NotesOrNull);
        Assert.Null(Person(tree).EventsOrNull);
        Assert.Null(Person(tree).SubmitterXrefsOrNull);
    }

    [Theory]
    [MemberData(nameof(KindNames))]
    public void DeleteThrowsForNull(string name) =>
        Assert.Equal("xref", Assert.Throws<ArgumentNullException>(() => Kinds[name].Delete(Tree(), null!)).ParamName);

    [Theory]
    [MemberData(nameof(KindNames))]
    public void AddAndDeleteRoundTrip(string name)
    {
        var kind = Kinds[name];
        foreach (var version in new[] { GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70 })
        {
            var document = Tree().Document;
            document.Submitters.Add(new SubmitterRecord { Xref = "@U9@", Name = "Header" });
            document.Header.SubmitterXref = "@U9@";
            document.Sources.Add(new SourceRecord { Xref = "@S90@", Title = "Holding" });
            var start = Reopen(Text(document, version));
            var before = Text(start, version);
            var writeCodes = WriteCodes(start, version);
            var tree = start.ToContext();
            kind.Add(tree, kind.Create(kind.Xref(1)));
            kind.Links(tree).Add(kind.NewLink(kind.Xref(1)));
            var added = Reopen(Text(start, version));

            Assert.Equal(writeCodes, WriteCodes(start, version));
            Assert.Equal(start.Diagnostics.Select(d => d.Code), added.Diagnostics.Select(d => d.Code));
            Assert.NotNull(kind.Get(added.ToContext(), kind.Xref(1)));
            Assert.Equal(1, added.ToContext().CountLinksTo(kind.Xref(1)));

            kind.Delete(tree, kind.Xref(1));
            Assert.Equal(before, Text(start, version));
            Assert.Equal(writeCodes, WriteCodes(start, version));
        }
    }

    private sealed record Kind(
        char Letter,
        Func<string, GedcomRecord> Create,
        Func<GedcomTreeContext, string, GedcomRecord?> Get,
        Action<GedcomTreeContext, GedcomRecord?> Add,
        Func<GedcomDocument, IList> Records,
        Func<GedcomTreeContext, string> NewXref,
        Func<GedcomTreeContext, string, bool> Delete,
        Func<GedcomTreeContext, IList> Links,
        Func<string, object> NewLink)
    {
        public string Xref(int number) => $"@{Letter}{number}@";
    }
}
