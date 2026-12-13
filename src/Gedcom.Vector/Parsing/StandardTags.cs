using Gedcom.Vector.Parsing.Mapping;

namespace Gedcom.Vector.Parsing;

/// <summary>
/// The tags of GEDCOM 5.5.1 and 7.0, taken from the mapping rules, which cover both grammars, and the two continuation
/// tags. Built when first asked for: only a line with the form of an xref with spaces needs them.
/// </summary>
internal static class StandardTags
{
    private static readonly HashSet<string> Tags = Build();
    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> Lookup = Tags.GetAlternateLookup<ReadOnlySpan<char>>();

    /// <summary>Gets every standard tag.</summary>
    internal static IReadOnlySet<string> All => Tags;

    /// <summary>True when <paramref name="word"/> is a standard tag, or a well-formed tag that starts with <c>_</c>.</summary>
    internal static bool IsStandardOrExtension(ReadOnlySpan<char> word) =>
        word.StartsWith('_') ? word.Length > 1 && GedcomLineTokenizer.IsValidTag(word) : Lookup.Contains(word);

    private static HashSet<string> Build()
    {
        var tags = new HashSet<string>(StringComparer.Ordinal) { "CONC", "CONT" };
        foreach (var map in MappingRegistry.Maps)
        {
            foreach (var rule in map.Rules)
            {
                tags.Add(rule.Tag);
            }
        }

        return tags;
    }
}
