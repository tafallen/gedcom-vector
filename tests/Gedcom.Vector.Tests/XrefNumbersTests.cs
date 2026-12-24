using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests;

public class XrefNumbersTests
{
    private const string Pointer = "@I77@";

    [Theory]
    [InlineData("@I7@", 7)]
    [InlineData("@I0005@", 5)]
    [InlineData("@I312345678901@", 312345678901)]
    [InlineData("@I999999999999999999@", 999999999999999999)]
    [InlineData("@I9999999999999999999@", 0)] // 19 digits: does not count
    [InlineData("@i7@", 0)]
    [InlineData("@I@", 0)]
    [InlineData("@I7A@", 0)]
    [InlineData("@I 7@", 0)]
    [InlineData("@I-7@", 0)]
    [InlineData("@I\u0667@", 0)]
    [InlineData("@VOID@", 0)]
    [InlineData("@@", 0)]
    [InlineData("I7", 0)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void NoteCountsOnlyALetterAndDigits(string? xref, long expected)
    {
        var numbers = new XrefNumbers();
        numbers.Note(xref);
        Assert.Equal(expected, numbers.Highest('I'));
    }

    [Fact]
    public void NextIsOneAboveTheHighestOfItsLetter()
    {
        var numbers = new XrefNumbers();
        numbers.Note("@I9@");
        numbers.Note("@I3@");
        Assert.Equal("@I10@", numbers.Next('I'));
        Assert.Equal("@I11@", numbers.Next('I'));
        Assert.Equal("@F1@", numbers.Next('F'));
    }

    // Walks the model by reflection, so that a pointer property added later fails here until the scan covers it.
    [Fact]
    public void ScanFindsEveryPointerOfTheModel()
    {
        var missed = new List<string>();
        var pointers = 0;
        var elements = 0;
        Visit([], typeof(GedcomDocument));

        Assert.Empty(missed);
        Assert.InRange(pointers, 41, int.MaxValue);
        Assert.InRange(elements, 41, int.MaxValue);

        void Visit(List<PropertyInfo> path, Type type)
        {
            if (typeof(GedcomElement).IsAssignableFrom(type))
            {
                elements++;
                Check(path, "Extensions", owner =>
                    ((GedcomElement)owner).Extensions.Add(new GedcomExtension { Structure = new GedcomStructure { Tag = "_X", Xref = Pointer } }));
            }

            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var element = ElementType(property);
                if (element == typeof(string) && property.Name.EndsWith("Xref", StringComparison.Ordinal))
                {
                    pointers++;
                    Check(path, property.Name, owner => property.SetValue(owner, Pointer));
                }
                else if (element == typeof(string) && property.Name.EndsWith("Xrefs", StringComparison.Ordinal))
                {
                    pointers++;
                    Check(path, property.Name, owner => ((List<string>)property.GetValue(owner)!).Add(Pointer));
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
            var document = new GedcomDocument();
            object owner = document;
            foreach (var step in path)
            {
                var value = Create(ElementType(step));
                if (IsList(step.PropertyType))
                {
                    ((IList)step.GetValue(owner)!).Add(value);
                }
                else
                {
                    step.SetValue(owner, value);
                }

                owner = value;
            }

            set(owner);
            var numbers = new XrefNumbers();
            numbers.Scan(document);
            if (numbers.Highest('I') != 77)
            {
                missed.Add(string.Join('.', path.Select(step => step.Name).Append(name)));
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScanFindsTheXrefsAndPointersOfExtensions(bool asRecord)
    {
        Assert.Equal(77, Highest(new GedcomStructure { Tag = "_X", Xref = Pointer }));
        Assert.Equal(77, Highest(new GedcomStructure { Tag = "_X", Value = Pointer, ValueIsPointer = true }));
        Assert.Equal(77, Highest(Parent(new GedcomStructure { Tag = "_Y", Xref = Pointer })));
        Assert.Equal(77, Highest(Parent(new GedcomStructure { Tag = "_Y", Value = Pointer, ValueIsPointer = true })));
        Assert.Equal(0, Highest(new GedcomStructure { Tag = "_X", Value = Pointer }));

        static GedcomStructure Parent(GedcomStructure child)
        {
            var parent = new GedcomStructure { Tag = "_X" };
            parent.Children.Add(child);
            return parent;
        }

        long Highest(GedcomStructure structure) => HighestOf(structure, asRecord);
    }

    [Fact]
    public void ScanWalksADeepExtension()
    {
        var structure = new GedcomStructure { Tag = "_X", Xref = Pointer };
        for (var i = 0; i < 200_000; i++)
        {
            var parent = new GedcomStructure { Tag = "_X" };
            parent.Children.Add(structure);
            structure = parent;
        }

        Assert.Equal(77, HighestOf(structure, asRecord: true));
    }

    [Fact]
    public void ScanAgainDoesNotLowerANumber()
    {
        var numbers = new XrefNumbers();
        numbers.Note("@I9@");
        numbers.Scan(TreeDocuments.Create(["@I2@"]));
        Assert.Equal(9, numbers.Highest('I'));
    }

    private static long HighestOf(GedcomStructure structure, bool asRecord)
    {
        var document = new GedcomDocument();
        if (asRecord)
        {
            document.ExtensionRecords.Add(new ExtensionRecord { Structure = structure });
        }
        else
        {
            var individual = new Individual { Xref = "@P1@" };
            individual.Extensions.Add(new GedcomExtension { Structure = structure });
            document.Individuals.Add(individual);
        }

        var numbers = new XrefNumbers();
        numbers.Scan(document);
        return numbers.Highest('I');
    }

    private static bool IsList(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>);

    private static Type ElementType(PropertyInfo property) =>
        IsList(property.PropertyType) ? property.PropertyType.GetGenericArguments()[0] : property.PropertyType;

    // An extension and its structure have cases of their own.
    private static bool IsModelClass(Type type) =>
        type.IsClass && type.Namespace == typeof(GedcomDocument).Namespace
        && type != typeof(GedcomExtension) && type != typeof(GedcomStructure);

    private static object Create(Type type)
    {
        var value = type.GetConstructor(Type.EmptyTypes) is null
            ? RuntimeHelpers.GetUninitializedObject(type)
            : Activator.CreateInstance(type)!;
        if (value is ExtensionRecord record)
        {
            record.Structure = new GedcomStructure();
        }

        return value;
    }
}
