using System.Collections;
using System.Reflection;
using Gedcom.Vector.Conversion;
using Gedcom.Vector.Gedzip;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;
using Xunit;
using static Gedcom.Vector.Tests.ModelReflection;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>
/// A null entry in a list of the model: a write names the list and the index. A null in a list of strings is no value,
/// and is skipped.
/// </summary>
public class NullEntryTests
{
    private static readonly GedcomSpecVersion[] Versions = [GedcomSpecVersion.Gedcom551, GedcomSpecVersion.Gedcom70];

    public static TheoryData<GedcomSpecVersion> BothVersions() => [.. Versions];

    [Fact]
    public void EveryListNamesItsNullEntry()
    {
        var wrong = new List<string>();
        var found = new HashSet<string>();
        var thrown = new HashSet<string>();
        VisitLists(
            static type => type.IsClass && type != typeof(string) && type != typeof(GedcomStructure),
            (path, property) =>
            {
                var member = property.DeclaringType!.Name + "." + property.Name;
                found.Add(member);
                foreach (var version in Versions)
                {
                    var where = string.Join('.', path.Append(property).Select(step => step.Name)) + " in " + version;
                    var start = $"{(path.Count == 0 ? typeof(GedcomDocument) : ElementType(path[^1])).Name}.{property.Name} has a null entry at index ";
                    var unchanged = Save(path, property, version);
                    if (unchanged.Error is not null)
                    {
                        wrong.Add($"{where}: the document without the entry: {unchanged.Error.Message}");
                        continue;
                    }

                    object?[][] cases = [[null], [Entry(property), null]];
                    foreach (var entries in cases)
                    {
                        var (output, error) = Save(path, property, version, entries);
                        if (error is InvalidOperationException && error.Message.StartsWith(start + (entries.Length - 1), StringComparison.Ordinal))
                        {
                            thrown.Add(member);
                        }
                        else if (error is not null)
                        {
                            wrong.Add($"{where}: {error.GetType().Name}: {error.Message}");
                        }
                        else if (output != unchanged.Output || Save(path, property, version, Entry(property)).Output != unchanged.Output)
                        {
                            wrong.Add($"{where}: a list that is written took a null");
                        }
                    }
                }
            });

        Assert.Empty(wrong);
        Assert.Empty(found.Except(thrown));
        Assert.InRange(found.Count, 71, int.MaxValue);
    }

    [Fact]
    public void TheMessageNamesTheRecord()
    {
        Assert.Equal("MultimediaRecord.Files has a null entry at index 1, in record @O1@.", Message(NullFile(GedcomSpecVersion.Gedcom70)));
    }

    [Theory]
    [MemberData(nameof(BothVersions))]
    public void TheMessageNamesThePathOfADeepElement(GedcomSpecVersion version)
    {
        var birth = new IndividualEvent { Kind = IndividualEventKind.Birth };
        birth.Detail.Citations.Add(new SourceCitation { SourceXref = "@S1@", Notes = { null! } });
        var document = new GedcomDocument { SourceVersion = version, Individuals = { new Individual { Xref = "@I1@", Events = { birth } } } };

        Assert.Equal("SourceCitation.Notes has a null entry at index 0, under INDI.BIRT.SOUR in record @I1@.", Message(document));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANullRecordNamesNoRecord(bool withHead)
    {
        foreach (var version in Versions)
        {
            foreach (var property in ListProperties().Where(property => property.DeclaringType == typeof(GedcomDocument)))
            {
                var document = new GedcomDocument { SourceVersion = version };
                if (withHead)
                {
                    document.ExtensionRecords.Add(new ExtensionRecord { Structure = new GedcomStructure { Tag = "HEAD", Xref = "@H1@" } });
                }

                var list = (IList)property.GetValue(document)!;
                var entry = Entry(property);
                if (entry is GedcomRecord record)
                {
                    record.Xref = "@X1@";
                }

                list.Add(entry);
                list.Add(null);

                Assert.Equal($"GedcomDocument.{property.Name} has a null entry at index {list.Count - 1}.", Message(document));
            }
        }
    }

    [Theory]
    [MemberData(nameof(BothVersions))]
    public void ANullInAnExtensionNamesItsPath(GedcomSpecVersion version)
    {
        const string Expected = "GedcomStructure.Children has a null entry at index 1, at _X._Y.";
        var individual = new Individual { Xref = "@I1@", Extensions = { new GedcomExtension { Structure = Extension() } } };

        Assert.Equal(
            "An extension under INDI in record @I1@ cannot be written. " + Expected,
            Message(new GedcomDocument { SourceVersion = version, Individuals = { individual } }));
        Assert.Equal(
            "An extension at level 0 cannot be written. " + Expected,
            Message(new GedcomDocument { SourceVersion = version, ExtensionRecords = { new ExtensionRecord { Structure = Extension() } } }));

        var structure = Extension();
        structure.Children.RemoveAt(0);
        Assert.Equal(Expected, Assert.Throws<InvalidOperationException>(() => structure.ToGedcomText(version)).Message);

        // The pointer flag on text makes the write look up a path before it reaches the null.
        static GedcomStructure Extension() => new()
        {
            Tag = "_X",
            Children =
            {
                new GedcomStructure { Tag = "_P", Value = "text", ValueIsPointer = true },
                new GedcomStructure { Tag = "_Y", Children = { new GedcomStructure { Tag = "_Z" }, null! } },
            },
        };
    }

    [Fact]
    public void ANullStringIsSkipped()
    {
        var wrong = new List<string>();
        var lists = 0;
        VisitLists(static type => type == typeof(string), (path, property) =>
        {
            lists++;
            foreach (var version in Versions)
            {
                if (Save(path, property, version, null, "@Z1@", null) != Save(path, property, version, "@Z1@")
                    || Save(path, property, version, [null]) != Save(path, property, version))
                {
                    wrong.Add(string.Join('.', path.Append(property).Select(step => step.Name)) + " in " + version);
                }
            }
        });

        Assert.Empty(wrong);
        Assert.NotEqual(0, lists);
    }

    [Theory]
    [MemberData(nameof(BothVersions))]
    public void AConversionThrowsBeforeItWrites(GedcomSpecVersion source)
    {
        var target = source == GedcomSpecVersion.Gedcom70 ? GedcomSpecVersion.Gedcom551 : GedcomSpecVersion.Gedcom70;
        var document = NullFile(source);
        using var stream = new MemoryStream();
        var written = Assert.Throws<InvalidOperationException>(() => GedcomDocumentWriter.Write(document, stream, new GedcomWriteOptions { TargetVersion = target }));
        var converted = Assert.Throws<InvalidOperationException>(() => GedcomVersionConverter.Convert(document, target));

        Assert.Equal("MultimediaRecord.Files has a null entry at index 1, in record @O1@.", written.Message);
        Assert.Equal(written.Message, converted.Message);
        Assert.Equal(0, stream.Length);
    }

    [Fact]
    public void A70WriteLeavesTheStreamEmpty()
    {
        using var stream = new MemoryStream();
        Assert.Throws<InvalidOperationException>(() => GedcomDocumentWriter.Write(NullFile(GedcomSpecVersion.Gedcom70), stream));
        Assert.Equal(0, stream.Length);
    }

    [Theory]
    [MemberData(nameof(BothVersions))]
    public void GedzipThrowsToo(GedcomSpecVersion version)
    {
        var document = NullFile(version);
        using var stream = new MemoryStream();
        var writer = new GedcomExportWriter();
        var plain = Assert.Throws<InvalidOperationException>(() => GedzipAdapter.CreateGedzip(document, writer, stream));
        Assert.Equal(0, stream.Length);
        var withMedia = Assert.Throws<InvalidOperationException>(
            () => GedzipAdapter.CreateGedzipWithMedia(document, writer, stream, new GedzipMediaOptions { Open = static _ => null }));

        Assert.Equal("MultimediaRecord.Files has a null entry at index 1, in record @O1@.", plain.Message);
        Assert.Equal(plain.Message, withMedia.Message);
    }

    private static GedcomDocument NullFile(GedcomSpecVersion version) => new()
    {
        SourceVersion = version,
        Multimedia = { new MultimediaRecord { Xref = "@O1@", Files = { new MultimediaFile { Path = "a.jpg" }, null! } } },
    };

    private static string Message(GedcomDocument document) =>
        Assert.Throws<InvalidOperationException>(() => GedcomDocumentWriter.WriteToString(document, null, out _)).Message;

    // The text and the diagnostics of the document at the path, with the entries in the list; or what the write threw.
    private static (string? Output, Exception? Error) Save(List<PropertyInfo> path, PropertyInfo property, GedcomSpecVersion version, params object?[] entries)
    {
        var (document, owner) = Build(path);
        document.SourceVersion = version;
        foreach (var record in document.ExtensionRecords)
        {
            record.Structure.Tag = "_R";
        }

        var list = (IList)property.GetValue(owner)!;
        foreach (var entry in entries)
        {
            list.Add(entry);
        }

        try
        {
            var text = GedcomDocumentWriter.WriteToString(document, null, out var result);
            return (text + string.Join('\n', result.Diagnostics.Select(d => $"{d}")), null);
        }
        catch (Exception exception)
        {
            return (null, exception);
        }
    }

    private static object Entry(PropertyInfo property)
    {
        var type = ElementType(property);
        if (type == typeof(SchemaTag))
        {
            return new SchemaTag("_X", "https://example.com/x");
        }

        var structure = new GedcomStructure { Tag = "_X" };
        return type == typeof(GedcomExtension) ? new GedcomExtension { Structure = structure }
            : type == typeof(ExtensionRecord) ? new ExtensionRecord { Structure = structure }
            : Activator.CreateInstance(type)!;
    }

    // Every such list of the model once, by the class that declares it.
    private static List<PropertyInfo> ListProperties()
    {
        var all = new List<PropertyInfo>();
        VisitLists(static type => type.IsClass && type != typeof(string) && type != typeof(GedcomStructure), (_, property) =>
        {
            if (!all.Any(known => known.DeclaringType == property.DeclaringType && known.Name == property.Name))
            {
                all.Add(property);
            }
        });
        return all;
    }

    // Goes to each list of the model whose entries have a type that is wanted, by every path with at most two of one type.
    private static void VisitLists(Func<Type, bool> wanted, Action<List<PropertyInfo>, PropertyInfo> visit)
    {
        Visit([], typeof(GedcomDocument));

        void Visit(List<PropertyInfo> path, Type type)
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.Name == nameof(GedcomDocument.Diagnostics))
                {
                    continue;
                }

                var element = ElementType(property);
                if (element != property.PropertyType && wanted(element))
                {
                    visit(path, property);
                }

                if (IsModelClass(element) && element != typeof(SchemaTag) && path.Count(step => ElementType(step) == element) < 2)
                {
                    Visit([.. path, property], element);
                }
            }
        }
    }
}
