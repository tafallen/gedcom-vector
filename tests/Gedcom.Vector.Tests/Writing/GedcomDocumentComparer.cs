using System.Collections;
using System.Globalization;
using System.Reflection;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Tests.Corpus;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>
/// Compares two <see cref="GedcomDocument"/>s by reflection (test-only, Ruling 3), so a model member added later is
/// compared without anyone adding it here. Differences are property paths with record xrefs
/// (<c>INDI @I1@ .Names[0].Pieces.Givens[1]</c>), never values.
/// </summary>
/// <remarks>
/// Compared: every public property with a public setter and every get-only <see cref="List{T}"/> property; a
/// <see cref="GedcomStructure"/> deeply by <c>Tag</c>, <c>Xref</c>, <c>Value</c>, <c>ValueIsPointer</c>,
/// <c>ExtensionUri</c> and <c>Children</c> (not <c>SourceLine</c>); a model class that does not override
/// <see cref="object.Equals(object)"/> member by member; any other value with <see cref="object.Equals(object)"/>.
/// <c>SourceOrder</c> and <see cref="GedcomDocument.Diagnostics"/> are skipped. Instead of the raw <c>SourceOrder</c>
/// numbers, each element's child sequence (its elements and extensions, by property path and index, in source order)
/// is compared (design 6.3). Scalars have no position: the writer emits them first.
/// </remarks>
internal static class GedcomDocumentComparer
{
    private static readonly Dictionary<Type, PropertyInfo[]> PropertyCache = [];

    // Children whose position the writer fixes by design, so their order is not compared: HEAD is written first
    // (Ruling 6) and GEDC first in HEAD (Task 5 ruling).
    private static readonly (Type Owner, string Property)[] FixedPositions =
    [
        (typeof(GedcomDocument), nameof(GedcomDocument.Header)),
        (typeof(Header), nameof(Header.Format)),
    ];

    /// <summary>Returns the differences between <paramref name="expected"/> and <paramref name="actual"/>, as paths.</summary>
    internal static List<string> Compare(GedcomDocument expected, GedcomDocument actual)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        var differences = new List<string>();
        CompareMembers(expected, actual, "", differences);
        return differences;
    }

    /// <summary>Returns the path of every non-empty <c>Extensions</c> list and every extension record in <paramref name="document"/>.</summary>
    internal static List<string> ExtensionPaths(GedcomDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var paths = new List<string>();
        FindExtensions(document, "", paths);
        return paths;
    }

    private static void FindExtensions(object owner, string path, List<string> paths)
    {
        foreach (var property in Properties(owner.GetType()))
        {
            var value = property.GetValue(owner);
            var name = Join(path, property.Name);
            if (value is List<GedcomExtension> extensions)
            {
                if (extensions.Count > 0)
                {
                    paths.Add(name);
                }
            }
            else if (value is List<ExtensionRecord> records)
            {
                if (records.Count > 0)
                {
                    paths.Add(name);
                }
            }
            else if (value is IList list && IsChildList(property.PropertyType))
            {
                for (var i = 0; i < list.Count; i++)
                {
                    var item = list[i]!;
                    FindExtensions(item, ItemPath(name, i, item), paths);
                }
            }
            else if (value is not null and not GedcomStructure and not IList && IsDeep(value.GetType()))
            {
                FindExtensions(value, name, paths);
            }
        }
    }

    /// <summary>Formats at most <paramref name="limit"/> differences, one per line, with the total.</summary>
    internal static string Describe(IReadOnlyList<string> differences, int limit = 20)
    {
        var shown = differences.Take(limit).ToList();
        var text = differences.Count.ToString(CultureInfo.InvariantCulture) + " difference(s):" + Environment.NewLine + string.Join(Environment.NewLine, shown);
        return differences.Count > limit ? text + Environment.NewLine + "..." : text;
    }

    private static void CompareValue(object? expected, object? actual, Type declared, string path, List<string> differences)
    {
        if (expected is null || actual is null)
        {
            if (expected is not null || actual is not null)
            {
                differences.Add(path + (expected is null ? " is set but was not expected" : " is missing"));
            }

            return;
        }

        if (expected.GetType() != actual.GetType())
        {
            differences.Add(path + " has type " + actual.GetType().Name + " instead of " + expected.GetType().Name);
            return;
        }

        if (expected is GedcomStructure expectedStructure)
        {
            CompareStructure(expectedStructure, (GedcomStructure)actual, path, differences);
        }
        else if (expected is IList expectedList && declared.IsGenericType && declared.GetGenericTypeDefinition() == typeof(List<>))
        {
            CompareList(expectedList, (IList)actual, path, differences);
        }
        else if (IsDeep(expected.GetType()))
        {
            CompareMembers(expected, actual, path, differences);
        }
        else if (!expected.Equals(actual))
        {
            differences.Add(path);
        }
    }

    private static void CompareList(IList expected, IList actual, string path, List<string> differences)
    {
        if (expected.Count != actual.Count)
        {
            differences.Add(path + " count " + expected.Count.ToString(CultureInfo.InvariantCulture) + " became " + actual.Count.ToString(CultureInfo.InvariantCulture));
        }

        var count = Math.Min(expected.Count, actual.Count);
        for (var i = 0; i < count; i++)
        {
            var item = expected[i];
            var itemPath = ItemPath(path, i, item);
            CompareValue(item, actual[i], item?.GetType() ?? typeof(object), itemPath, differences);
        }
    }

    private static void CompareMembers(object expected, object actual, string path, List<string> differences)
    {
        foreach (var property in Properties(expected.GetType()))
        {
            CompareValue(property.GetValue(expected), property.GetValue(actual), property.PropertyType, Join(path, property.Name), differences);
        }

        if (expected is GedcomElement or GedcomDocument)
        {
            CompareChildSequence(expected, actual, path, differences);
        }
    }

    private static void CompareStructure(GedcomStructure expected, GedcomStructure actual, string path, List<string> differences)
    {
        var label = path + " (" + LineAccountingTests.TagOf(expected) + ")";
        if (!string.Equals(expected.Tag, actual.Tag, StringComparison.Ordinal))
        {
            differences.Add(label + " tag became " + LineAccountingTests.TagOf(actual));
            return;
        }

        if (!string.Equals(expected.Xref, actual.Xref, StringComparison.Ordinal))
        {
            differences.Add(label + ".Xref");
        }

        if (!string.Equals(expected.Value, actual.Value, StringComparison.Ordinal))
        {
            differences.Add(label + ".Value");
        }

        if (expected.ValueIsPointer != actual.ValueIsPointer)
        {
            differences.Add(label + ".ValueIsPointer");
        }

        if (!string.Equals(expected.ExtensionUri, actual.ExtensionUri, StringComparison.Ordinal))
        {
            differences.Add(label + ".ExtensionUri");
        }

        if (expected.Children.Count != actual.Children.Count)
        {
            differences.Add(label + ".Children count " + expected.Children.Count.ToString(CultureInfo.InvariantCulture) + " became " + actual.Children.Count.ToString(CultureInfo.InvariantCulture));
        }

        var count = Math.Min(expected.Children.Count, actual.Children.Count);
        for (var i = 0; i < count; i++)
        {
            CompareStructure(expected.Children[i], actual.Children[i], label + ".Children[" + i.ToString(CultureInfo.InvariantCulture) + "]", differences);
        }
    }

    // The child sequence of an element: its elements and extensions in source order, by property path. Only children
    // with a SourceOrder on the expected side are compared (a child created in code has no position to keep), and only
    // those the actual side also has (a missing one is reported by the member comparison).
    private static void CompareChildSequence(object expected, object actual, string path, List<string> differences)
    {
        var expectedChildren = new List<(int Order, string Label)>();
        var actualChildren = new List<(int Order, string Label)>();
        GatherChildren(expected, "", expectedChildren);
        GatherChildren(actual, "", actualChildren);
        NumberRepeats(expectedChildren);
        NumberRepeats(actualChildren);
        var actualOrders = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (order, label) in actualChildren)
        {
            actualOrders[label] = order;
        }

        var expectedSequence = expectedChildren.Where(c => actualOrders.ContainsKey(c.Label)).OrderBy(c => c.Order).Select(c => c.Label).ToList();
        var actualSequence = expectedSequence.OrderBy(label => actualOrders[label]).ToList();
        for (var i = 0; i < expectedSequence.Count; i++)
        {
            if (!string.Equals(expectedSequence[i], actualSequence[i], StringComparison.Ordinal))
            {
                differences.Add(Join(path, "(child order)") + " " + actualSequence[i] + " is where " + expectedSequence[i] + " was");
                return;
            }
        }
    }

    // Two records of one tag can have one xref; the second is another child.
    private static void NumberRepeats(List<(int Order, string Label)> children)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < children.Count; i++)
        {
            var (order, label) = children[i];
            var count = seen[label] = seen.GetValueOrDefault(label) + 1;
            if (count > 1)
            {
                children[i] = (order, label + "#" + count.ToString(CultureInfo.InvariantCulture));
            }
        }
    }

    private static void GatherChildren(object owner, string prefix, List<(int Order, string Label)> children)
    {
        foreach (var property in Properties(owner.GetType()))
        {
            if (Array.IndexOf(FixedPositions, (owner.GetType(), property.Name)) >= 0)
            {
                continue;
            }

            var value = property.GetValue(owner);
            var label = prefix + property.Name;
            switch (value)
            {
                case GedcomElement element:
                    Add(children, element.SourceOrder, label);
                    break;
                case IList list when IsChildList(property.PropertyType):
                    for (var i = 0; i < list.Count; i++)
                    {
                        var itemLabel = ItemPath(label, i, list[i]);
                        Add(children, list[i] switch
                        {
                            GedcomElement item => item.SourceOrder,
                            GedcomExtension extension => extension.SourceOrder,
                            _ => null,
                        }, itemLabel);
                    }

                    break;
                case not null when value is not GedcomStructure && value is not IList && IsDeep(value.GetType()) && value is not GedcomExtension:
                    // A wrapper that is not an element (EventDetail, Contact, NamePieces): its members are the owner's children.
                    GatherChildren(value, label + ".", children);
                    break;
            }
        }
    }

    private static void Add(List<(int Order, string Label)> children, int? order, string label)
    {
        if (order is { } value)
        {
            children.Add((value, label));
        }
    }

    private static bool IsChildList(Type type)
    {
        if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(List<>))
        {
            return false;
        }

        var item = type.GetGenericArguments()[0];
        return typeof(GedcomElement).IsAssignableFrom(item) || item == typeof(GedcomExtension);
    }

    /// <summary>
    /// The path of an item of the list at <paramref name="path"/>: a record by its label, anything else by its index. So is
    /// a record whose xref a diagnostic would not show: an xref with spaces can be a person's name.
    /// </summary>
    internal static string ItemPath(string path, int index, object? item) =>
        item is GedcomRecord record && DiagnosticArguments.SafeXref(record.Xref) is not null
            ? RecordLabel(record)
            : path + "[" + index.ToString(CultureInfo.InvariantCulture) + "]";

    /// <summary>The label of a record in a list: its tag, its xref and a space (<c>INDI @I1@ </c>).</summary>
    internal static string RecordLabel(GedcomRecord record)
    {
        var tag = record switch
        {
            Individual => "INDI",
            Family => "FAM",
            SourceRecord => "SOUR",
            RepositoryRecord => "REPO",
            SharedNoteRecord => "SNOTE",
            MultimediaRecord => "OBJE",
            SubmitterRecord => "SUBM",
            SubmissionRecord => "SUBN",
            _ => record.GetType().Name,
        };
        return tag + " " + record.Xref + " ";
    }

    private static string Join(string path, string name) => path.Length == 0 ? name : path + "." + name;

    // A model class compared member by member: a reference type of the model that keeps object's Equals.
    private static bool IsDeep(Type type) =>
        !type.IsValueType
        && type != typeof(string)
        && type.Namespace?.StartsWith("Gedcom.Vector.Model", StringComparison.Ordinal) == true
        && type.GetMethod(nameof(Equals), [typeof(object)])?.DeclaringType == typeof(object);

    private static PropertyInfo[] Properties(Type type)
    {
        lock (PropertyCache)
        {
            if (!PropertyCache.TryGetValue(type, out var properties))
            {
                properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(p => p.GetIndexParameters().Length == 0)
                    .Where(p => p.Name != nameof(GedcomElement.SourceOrder))
                    .Where(p => !(type == typeof(GedcomDocument) && p.Name == nameof(GedcomDocument.Diagnostics)))
                    .Where(p => p.SetMethod is { IsPublic: true }
                        || (p.SetMethod is null && p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(List<>)))
                    .OrderBy(p => p.MetadataToken)
                    .ToArray();
                PropertyCache.Add(type, properties);
            }

            return properties;
        }
    }
}
