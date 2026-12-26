using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Gedcom.Vector.Model;
using Xunit;
using static Gedcom.Vector.Tests.ModelReflection;

namespace Gedcom.Vector.Tests;

public class GedcomLinkCountTests
{
    // The people @I1@ and @I2@ and the family @F1@.
    private static GedcomTreeContext Tree() =>
        TreeDocuments.Create(["@I1@", "@I2@"], TreeDocuments.NewFamily("@F1@", "@I1@", "@I2@")).ToContext();

    private static SourceCitation Citation(string xref = "@S1@") => new() { SourceXref = xref };

    // Walks the model by reflection, so that a pointer property added later fails here until the count covers it.
    [Fact]
    public void CountFindsEveryPointerOfTheModel()
    {
        var wrong = new List<string>();
        var pointers = 0;
        Visit([], typeof(GedcomDocument));

        Assert.Empty(wrong);
        Assert.InRange(pointers, 41, int.MaxValue);

        void Visit(List<PropertyInfo> path, Type type)
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var element = ElementType(property);
                // A record's own xref is no pointer; the xref of an individual reference is one.
                if (element == typeof(string) && property.Name.EndsWith("Xref", StringComparison.Ordinal)
                    && property.DeclaringType != typeof(GedcomRecord))
                {
                    Check(path, property.Name, owner => property.SetValue(owner, "@Z1@"));
                }
                else if (element == typeof(string) && property.Name.EndsWith("Xrefs", StringComparison.Ordinal))
                {
                    Check(path, property.Name, owner => ((List<string>)property.GetValue(owner)!).Add("@Z1@"));
                }
                else if (IsModelClass(element) && property.Name != nameof(GedcomDocument.Diagnostics)
                    && path.Count(step => ElementType(step) == element) < 2)
                {
                    Visit([.. path, property], element);
                }
            }
        }

        void Check(List<PropertyInfo> path, string name, Action<object> set)
        {
            pointers++;
            var (document, owner) = ModelReflection.Build(path);
            var tree = document.ToContext();
            set(owner);
            if (tree.CountLinksTo("@Z1@") != 1)
            {
                wrong.Add(string.Join('.', path.Select(step => step.Name).Append(name)));
            }
        }
    }

    [Fact]
    public void CountAddsUpLinksOfDifferentKinds()
    {
        var tree = Tree();
        tree.AddSource(new SourceRecord { Xref = "@S1@" });
        var person = tree.GetIndividual("@I1@")!;
        var birth = new IndividualEvent { Kind = IndividualEventKind.Birth };
        birth.Detail.Citations.AddRange([Citation(), Citation()]);
        person.Events.Add(birth);
        var other = Citation("@S2@");
        other.Notes.Add(new NoteStructure { Text = "See", Citations = { Citation() } });
        person.Citations.AddRange([Citation(), other]);

        Assert.Equal(4, tree.CountLinksTo("@S1@"));
        Assert.Equal(1, tree.CountLinksTo("@S2@"));
    }

    [Fact]
    public void CountLeavesOutTheRecordItself()
    {
        var tree = Tree();
        tree.AddSource(new SourceRecord { Xref = "@S1@" });
        tree.AddMultimedia(new MultimediaRecord { Xref = "@O1@" });

        Assert.Equal(0, tree.CountLinksTo("@S1@"));
        Assert.Equal(0, tree.CountLinksTo("@O1@"));
    }

    [Fact]
    public void CountLeavesOutExtensions()
    {
        var tree = Tree();
        tree.AddSource(new SourceRecord { Xref = "@S1@" });
        var structure = new GedcomStructure { Tag = "_X", Value = "@S1@", ValueIsPointer = true };
        tree.GetIndividual("@I1@")!.Extensions.Add(new GedcomExtension { Structure = structure });
        tree.Document.ExtensionRecords.Add(new ExtensionRecord { Structure = structure });

        Assert.Equal(0, tree.CountLinksTo("@S1@"));
    }

    [Fact]
    public void CountOfAnIndividual()
    {
        var tree = Tree();
        tree.GetIndividual("@I2@")!.Associations.Add(new Association { IndividualXref = "@I1@" });

        Assert.Equal(2, tree.CountLinksTo("@I1@"));
        Assert.Equal(1, tree.CountLinksTo("@I2@"));
    }

    [Fact]
    public void CountOfAnXrefWithoutARecord()
    {
        var tree = Tree();
        tree.GetIndividual("@I1@")!.Citations.AddRange([Citation("@S9@"), Citation("@VOID@"), Citation("")]);

        Assert.Equal(1, tree.CountLinksTo("@S9@"));
        Assert.Equal(0, tree.CountLinksTo("@S8@"));
        Assert.Equal(0, tree.CountLinksTo("@VOID@"));
        Assert.Equal(0, tree.CountLinksTo(""));
    }

    [Fact]
    public void CountWorksOnAHalfBuiltDocument()
    {
        var tree = Tree();
        var person = tree.GetIndividual("@I1@")!;
        person.Events.Add(null!);
        person.Notes.Add(null!);
        person.Media.Add(null!);
        person.Citations.AddRange([null!, Citation()]);
        tree.Document.Sources.Add(null!);

        Assert.Equal(1, tree.CountLinksTo("@S1@"));
    }

    [Fact]
    public void CountChangesNothing()
    {
        var tree = Tree();
        tree.CountLinksTo("@S1@");

        var person = tree.GetIndividual("@I1@")!;
        Assert.Null(person.NotesOrNull);
        Assert.Null(person.CitationsOrNull);
        Assert.Null(person.EventsOrNull);
        Assert.Equal("@S1@", tree.NewXref<SourceRecord>());
    }

    [Fact]
    public void CountThrowsForNull() =>
        Assert.Equal("xref", Assert.Throws<ArgumentNullException>(() => Tree().CountLinksTo(null!)).ParamName);
}
