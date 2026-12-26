using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Gedcom.Vector.Model;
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
            tree => tree.NewXref<SourceRecord>()),
        ["repository"] = new(
            'R',
            xref => new RepositoryRecord { Xref = xref, Name = "Archive" },
            (tree, xref) => tree.GetRepository(xref),
            (tree, record) => tree.AddRepository((RepositoryRecord)record!),
            document => document.Repositories,
            tree => tree.NewXref<RepositoryRecord>()),
        ["sharedNote"] = new(
            'N',
            xref => new SharedNoteRecord { Xref = xref, Text = "Shared" },
            (tree, xref) => tree.GetSharedNote(xref),
            (tree, record) => tree.AddSharedNote((SharedNoteRecord)record!),
            document => document.SharedNotes,
            tree => tree.NewXref<SharedNoteRecord>()),
        ["submitter"] = new(
            'U',
            xref => new SubmitterRecord { Xref = xref, Name = "Sam" },
            (tree, xref) => tree.GetSubmitter(xref),
            (tree, record) => tree.AddSubmitter((SubmitterRecord)record!),
            document => document.Submitters,
            tree => tree.NewXref<SubmitterRecord>()),
    };

    public static TheoryData<string> KindNames => [.. Kinds.Keys];

    // The people @I1@ and @I2@ and the family @F1@.
    private static GedcomTreeContext Tree() =>
        TreeDocuments.Create(["@I1@", "@I2@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@")).ToContext();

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

    private sealed record Kind(
        char Letter,
        Func<string, GedcomRecord> Create,
        Func<GedcomTreeContext, string, GedcomRecord?> Get,
        Action<GedcomTreeContext, GedcomRecord?> Add,
        Func<GedcomDocument, IList> Records,
        Func<GedcomTreeContext, string> NewXref)
    {
        public string Xref(int number) => $"@{Letter}{number}@";
    }
}
