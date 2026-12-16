using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using Gedcom.Vector.Diagnostics;
using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Mapping;

/// <summary>
/// Proves model accounting: every raw structure is recorded exactly once, as Modelled (and then every child is
/// recorded too) or as Extension (and then no descendant is recorded, and the structure is reachable from the model
/// as an extension or an extension record). Failure messages name tag paths and line numbers, never values.
/// </summary>
internal static class ModelAssert
{
    private const int MaxReported = 20;

    /// <summary>Asserts that every raw record of <paramref name="result"/> is fully accounted for.</summary>
    public static void FullyAccounted(GedcomReadResult result)
    {
        var failure = Failure(result);
        Assert.True(failure is null, failure);
    }

    /// <summary>What <see cref="FullyAccounted(GedcomReadResult)"/> fails with, or null when everything is accounted for.</summary>
    public static string? Failure(GedcomReadResult result)
    {
        var accounting = result.ModelAccounting;
        Assert.NotNull(accounting);
        var problems = new List<string>();
        var visited = 0;
        foreach (var record in accounting.Records)
        {
            visited += Check(record, accounting, problems);
        }

        if (visited != accounting.Count)
        {
            problems.Add(
                "accounting holds " + Number(accounting.Count) + " structures but the raw records reach "
                + Number(visited) + " of them");
        }

        CheckExtensionsAreReachable(result.Document, accounting, problems);
        return Describe(problems);
    }

    /// <summary>Asserts that <paramref name="root"/> and its subtree are fully accounted for.</summary>
    public static void FullyAccounted(GedcomStructure root, MappingAccounting accounting)
    {
        var problems = new List<string>();
        Check(root, accounting, problems);
        Assert.True(problems.Count == 0, Describe(problems));
    }

    private static string? Describe(List<string> problems)
    {
        if (problems.Count == 0)
        {
            return null;
        }

        var text = new StringBuilder();
        text.Append(Number(problems.Count)).Append(" accounting problems. First ")
            .Append(Number(Math.Min(MaxReported, problems.Count))).Append(':');
        foreach (var problem in problems.Take(MaxReported))
        {
            text.Append("\n  ").Append(problem);
        }

        return text.ToString();
    }

    // Returns the number of recorded structures visited.
    private static int Check(GedcomStructure record, MappingAccounting accounting, List<string> problems)
    {
        var visited = 0;
        var stack = new Stack<(GedcomStructure Structure, string Path)>();
        stack.Push((record, Tag(record)));
        while (stack.Count > 0)
        {
            var (structure, path) = stack.Pop();
            if (!accounting.TryGet(structure, out var disposition))
            {
                problems.Add(Describe(structure, path, "is not accounted for"));
                continue;
            }

            visited++;
            if (disposition == MappingDisposition.Extension)
            {
                foreach (var (descendant, descendantPath) in Descendants(structure, path))
                {
                    if (accounting.TryGet(descendant, out _))
                    {
                        problems.Add(Describe(descendant, descendantPath, "is recorded inside an extension"));
                    }
                }

                continue;
            }

            foreach (var child in structure.Children)
            {
                stack.Push((child, path + "." + Tag(child)));
            }
        }

        return visited;
    }

    private static IEnumerable<(GedcomStructure Structure, string Path)> Descendants(GedcomStructure root, string rootPath)
    {
        var stack = new Stack<(GedcomStructure, string)>();
        foreach (var child in root.Children)
        {
            stack.Push((child, rootPath + "." + Tag(child)));
        }

        while (stack.Count > 0)
        {
            var (structure, path) = stack.Pop();
            yield return (structure, path);
            foreach (var child in structure.Children)
            {
                stack.Push((child, path + "." + Tag(child)));
            }
        }
    }

    // Every structure recorded as Extension must be held by the model: in a GedcomExtension somewhere under the
    // document, or as an ExtensionRecord. The walk uses reflection over the public model (test code only).
    private static void CheckExtensionsAreReachable(GedcomDocument document, MappingAccounting accounting, List<string> problems)
    {
        var held = new HashSet<GedcomStructure>(ReferenceEqualityComparer.Instance);
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        Walk(document, held, seen);

        foreach (var record in accounting.Records)
        {
            var stack = new Stack<(GedcomStructure Structure, string Path)>();
            stack.Push((record, Tag(record)));
            while (stack.Count > 0)
            {
                var (structure, path) = stack.Pop();
                if (!accounting.TryGet(structure, out var disposition))
                {
                    continue;
                }

                if (disposition == MappingDisposition.Extension)
                {
                    if (!held.Contains(structure))
                    {
                        problems.Add(Describe(structure, path, "is recorded as an extension but the model does not hold it"));
                    }

                    continue;
                }

                foreach (var child in structure.Children)
                {
                    stack.Push((child, path + "." + Tag(child)));
                }
            }
        }
    }

    /// <summary>Returns every raw structure the model of <paramref name="document"/> holds: its extensions and extension records.</summary>
    public static HashSet<GedcomStructure> HeldStructures(GedcomDocument document)
    {
        var held = new HashSet<GedcomStructure>(ReferenceEqualityComparer.Instance);
        Walk(document, held, new HashSet<object>(ReferenceEqualityComparer.Instance));
        return held;
    }

    private static void Walk(object node, HashSet<GedcomStructure> held, HashSet<object> seen)
    {
        if (!seen.Add(node))
        {
            return;
        }

        switch (node)
        {
            case GedcomExtension extension:
                held.Add(extension.Structure);
                return;
            case ExtensionRecord record:
                held.Add(record.Structure);
                break;
            case GedcomStructure or GedcomDiagnostic:
                return;
        }

        foreach (var property in node.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length != 0 || property.PropertyType == typeof(string) || property.PropertyType.IsValueType)
            {
                continue;
            }

            var value = property.GetValue(node);
            if (value is IEnumerable items and not string)
            {
                foreach (var item in items)
                {
                    if (item is not null && !item.GetType().IsValueType && item is not string)
                    {
                        Walk(item, held, seen);
                    }
                }
            }
            else if (value is not null && value.GetType().Namespace == typeof(GedcomDocument).Namespace)
            {
                Walk(value, held, seen);
            }
        }
    }

    private static string Tag(GedcomStructure structure) => DiagnosticArguments.SafeTag(structure.Tag) ?? "?";

    private static string Describe(GedcomStructure structure, string path, string what) =>
        path + " (line " + (structure.SourceLine is { } line ? Number(line) : "?") + ") " + what;

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
