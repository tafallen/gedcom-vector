using System.Collections;
using System.Reflection;
using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>
/// The order of a list that was changed in code. The writer orders elements by <see cref="GedcomElement.SourceOrder"/>,
/// not by their place in the list, so a change of order is undone by a write unless the code numbers the list.
/// </summary>
public class ListOrderTests
{
    private const string Text =
        "0 @I1@ INDI\n1 NAME Ann /Lee/\n1 NAME Ann /Married/\n1 BIRT\n2 DATE 1900\n1 DEAT\n2 DATE 1980\n1 SUBM @U1@\n1 SUBM @U2@\n"
        + "0 @I2@ INDI\n1 FAMC @F1@\n0 @I3@ INDI\n1 FAMC @F1@\n0 @F1@ FAM\n1 CHIL @I2@\n1 MARR\n2 DATE 1920\n1 CHIL @I3@\n0 @U1@ SUBM\n1 NAME A\n0 @U2@ SUBM\n1 NAME B\n";

    // The loop that the README and the XML documentation give.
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

    [Theory]
    [InlineData(false, GedcomSpecVersion.Gedcom551)]
    [InlineData(true, GedcomSpecVersion.Gedcom551)]
    [InlineData(true, GedcomSpecVersion.Gedcom70)]
    public void AChangedListOrderIsWrittenOnlyWhenTheListIsNumbered(bool number, GedcomSpecVersion target)
    {
        var document = new GedcomImportAdapter().Parse(GedcomTestData.ToStream(Text));
        var tree = document.ToContext();
        var person = document.Individuals[0];
        var family = document.Families[0];

        person.Names.Insert(0, new PersonalName { Value = "Anna /New/" });
        person.Events.Reverse();
        person.SubmitterXrefs.Reverse();
        family.Children.Reverse();
        document.Individuals.Reverse();
        if (number)
        {
            Number(person.Names);
            Number(person.Events);
            Number(family.Children);
            Number(document.Individuals);
        }

        tree.UpdateFamily(family);
        var reread = Reread(document, target);

        var names = reread.Individuals.Single(i => i.Xref == "@I1@").Names.Select(n => n.Value);
        var events = reread.Individuals.Single(i => i.Xref == "@I1@").Events.Select(e => e.Kind);

        // A list of strings is written in its own order.
        Assert.Equal(["@U2@", "@U1@"], reread.Individuals.Single(i => i.Xref == "@I1@").SubmitterXrefs);
        var children = reread.Families[0].Children.Select(c => c.Xref);
        var individuals = reread.Individuals.Select(i => i.Xref);
        if (number)
        {
            Assert.Equal(["Anna /New/", "Ann /Lee/", "Ann /Married/"], names);
            Assert.Equal([IndividualEventKind.Death, IndividualEventKind.Birth], events);
            Assert.Equal(["@I3@", "@I2@"], children);
            Assert.Equal(["@I3@", "@I2@", "@I1@"], individuals);
        }
        else
        {
            // The documented limit.
            Assert.Equal(["Ann /Lee/", "Ann /Married/", "Anna /New/"], names);
            Assert.Equal([IndividualEventKind.Birth, IndividualEventKind.Death], events);
            Assert.Equal(["@I2@", "@I3@"], children);
            Assert.Equal(["@I1@", "@I2@", "@I3@"], individuals);
        }
    }

    [Fact]
    public void EventsWithoutANumberAreWrittenLastAndGroupedByKind()
    {
        var document = new GedcomImportAdapter().Parse(GedcomTestData.ToStream(Text));
        document.Individuals[0].Events.AddRange(
            [new IndividualEvent { Kind = IndividualEventKind.Burial }, new IndividualEvent { Kind = IndividualEventKind.Birth }]);

        Assert.Equal(
            [IndividualEventKind.Birth, IndividualEventKind.Death, IndividualEventKind.Birth, IndividualEventKind.Burial],
            Reread(document).Individuals[0].Events.Select(e => e.Kind));
    }

    [Theory]
    [InlineData(GedcomSpecVersion.Gedcom551, 0)]
    [InlineData(GedcomSpecVersion.Gedcom551, 1)]
    [InlineData(GedcomSpecVersion.Gedcom70, 0)]
    [InlineData(GedcomSpecVersion.Gedcom70, 1)]
    public void NumberingKeepsTheOrderOfTheListsOfTheSpecFixture(GedcomSpecVersion version, int variant)
    {
        var document = WriterTestHelper.Read(SpecFixture.Build(version, variant));
        var reversed = new HashSet<string>();
        ReverseAndNumber(document, reversed);
        Assert.Contains("Individual.Events", reversed);
        Assert.Contains("Individual.Attributes", reversed);

        var reread = WriterTestHelper.Read(new GedcomExportWriter().WriteToString(document));

        // Where a list stands among its parent's other children can change.
        var differences = GedcomDocumentComparer.Compare(document, reread).Where(d => !d.Contains("(child order)", StringComparison.Ordinal)).ToList();
        Assert.True(differences.Count == 0, GedcomDocumentComparer.Describe(differences));
    }

    // Reverses every list under the owner and numbers the elements. Lists of strings have no numbers to set.
    private static void ReverseAndNumber(object owner, HashSet<string> reversed)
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
                    if (items[i] is GedcomElement element)
                    {
                        element.SourceOrder = i;
                    }
                    else if (items[i] is GedcomExtension extension)
                    {
                        extension.SourceOrder = i;
                    }

                    if (items[i] is GedcomElement and not ExtensionRecord)
                    {
                        ReverseAndNumber(items[i]!, reversed);
                    }
                }
            }
            else if (value is not null and not GedcomStructure && value.GetType() is { IsClass: true } type
                && type != typeof(string) && type.Namespace == typeof(GedcomDocument).Namespace)
            {
                ReverseAndNumber(value, reversed);
            }
        }
    }
}
