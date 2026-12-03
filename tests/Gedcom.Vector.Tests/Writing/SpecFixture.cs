using System.Globalization;
using System.Text;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>
/// Generates a GEDCOM document that holds every (superstructure, tag) pair of a version's spec table
/// (<c>tests/spec/gedcom70/substructures.tsv</c> or <c>tests/spec/gedcom551/substructures.tsv</c>) at least once. The
/// structures are emitted depth first from the records, and a structure type's children are emitted on its first
/// occurrence only, which breaks the cycles (<c>NOTE</c>, <c>SOUR</c>). Each payload fits its type, and each pointer
/// names a generated record of the right kind.
/// </summary>
internal static class SpecFixture
{
    private const string V7Prefix = "https://gedcom.io/terms/v7/";

    // The xref of the one generated record of each kind. The 5.5.1 label record-SNOTE names the 5.5.1 NOTE record.
    private static readonly Dictionary<string, string> RecordXrefs = new(StringComparer.Ordinal)
    {
        ["record-INDI"] = "@I1@",
        ["record-FAM"] = "@F1@",
        ["record-OBJE"] = "@O1@",
        ["record-SOUR"] = "@S1@",
        ["record-SNOTE"] = "@N1@",
        ["g551-record-NOTE"] = "@N1@",
        ["record-REPO"] = "@R1@",
        ["record-SUBM"] = "@U1@",
        ["g551-record-SUBN"] = "@B1@",
    };

    // Payloads that a type alone does not settle: the header lines the version detection and Ruling 7 read, and the
    // 5.5.1 structures with no 7.0 id whose grammar takes a number or a fixed word.
    private static readonly Dictionary<string, string> Overrides70 = new(StringComparer.Ordinal)
    {
        ["GEDC-VERS"] = "7.0",
    };

    private static readonly Dictionary<string, string> Overrides551 = new(StringComparer.Ordinal)
    {
        ["GEDC-VERS"] = "5.5.1",
        ["g551-GEDC-FORM"] = "LINEAGE-LINKED",
        ["g551-CHAR"] = "UTF-8",
        ["g551-ANCE"] = "1",
        ["g551-DESC"] = "1",
    };

    // The pairs that share one single slot of the model: the first tag is emitted in variant 0, the second in variant 1.
    private static readonly (string Superstructure, string First, string Second)[] SharedSlots70 =
    [
        ("HEAD", "NOTE", "SNOTE"),
    ];

    // The 5.5.1 FORM medium: MEDI (under a link) and TYPE (under a record) fill the same slot.
    private static readonly (string Superstructure, string First, string Second)[] SharedSlots551 =
    [
        ("FORM", "TYPE", "MEDI"),
    ];

    // The children of a 5.5.1 structure whose payload may be a pointer or not that only its inline form takes: a
    // structure with any is first emitted as a pointer with its other children, then once more inline with these.
    // OBJE has children in its inline form only, so its first occurrence is inline.
    private static readonly Dictionary<string, string[]> InlineOnlyChildren551 = new(StringComparer.Ordinal)
    {
        ["SOUR"] = ["TEXT"],
    };

    private static readonly Dictionary<GedcomSpecVersion, IReadOnlyList<SpecRow>> RowCache = [];

    /// <summary>Gets the rows of the version's substructures table, the 7.0 <c>CONT</c> row excluded (the reader folds it).</summary>
    internal static IReadOnlyList<SpecRow> Rows(GedcomSpecVersion version)
    {
        lock (RowCache)
        {
            if (!RowCache.TryGetValue(version, out var rows))
            {
                rows = version == GedcomSpecVersion.Gedcom70 ? Load70() : Load551();
                RowCache.Add(version, rows);
            }

            return rows;
        }
    }

    /// <summary>Generates the fixture of <paramref name="version"/>; <paramref name="variant"/> 1 swaps the shared single slots.</summary>
    internal static string Build(GedcomSpecVersion version, int variant = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(variant);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(variant, 1);
        var generator = new Generator(version, variant, Rows(version));
        return generator.Build();
    }

    private static List<SpecRow> Load70()
    {
        var payloads = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in ReadTable("gedcom70", "payloads.tsv", 1))
        {
            payloads.Add(StripV7(row[0]), row.Length > 1 ? row[1] : "");
        }

        var enumerationSets = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in ReadTable("gedcom70", "enumerations.tsv", 2))
        {
            enumerationSets.Add(StripV7(row[0]), StripV7(row[1]));
        }

        var firstValues = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in ReadTable("gedcom70", "enumerationsets.tsv", 2))
        {
            firstValues.TryAdd(StripV7(row[0]), ValueTag(StripV7(row[1])));
        }

        var rows = new List<SpecRow>();
        foreach (var row in ReadTable("gedcom70", "substructures.tsv", 3))
        {
            var structure = StripV7(row[2]);
            if (row[1] == "CONT")
            {
                continue;
            }

            var payload = payloads.GetValueOrDefault(structure, "");
            var target = payload.StartsWith("@<", StringComparison.Ordinal) ? StripV7(payload[2..^2]) : "";
            var enumeration = enumerationSets.TryGetValue(structure, out var set) ? firstValues[set] : null;
            rows.Add(new SpecRow(StripV7(row[0]), row[1], structure, target, Optional: false, payload, enumeration));
        }

        return rows;
    }

    private static List<SpecRow> Load551()
    {
        var payloads70 = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in ReadTable("gedcom70", "payloads.tsv", 1))
        {
            payloads70.Add(StripV7(row[0]), row.Length > 1 ? row[1] : "");
        }

        var firstValues = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in ReadTable("gedcom551", "enumerations.tsv", 3))
        {
            firstValues.TryAdd(row[0], row[1]);
        }

        var rows = new List<SpecRow>();
        foreach (var row in ReadTable("gedcom551", "substructures.tsv", 4))
        {
            var target = row.Length > 4 ? row[4] : "";
            var optional = target.StartsWith("optional:", StringComparison.Ordinal);
            if (optional)
            {
                target = target["optional:".Length..];
            }

            var payload = payloads70.GetValueOrDefault(row[2], "");
            rows.Add(new SpecRow(row[0], row[1], row[2], target, optional, payload, firstValues.GetValueOrDefault(row[2])));
        }

        return rows;
    }

    private static List<string[]> ReadTable(string folder, string fileName, int minimumColumns)
    {
        var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "spec", folder, fileName));
        var rows = new List<string[]>(lines.Length);
        for (var i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0)
            {
                continue;
            }

            var columns = lines[i].Split('\t');
            if (columns.Length < minimumColumns)
            {
                throw new InvalidDataException(fileName + " line " + (i + 1).ToString(CultureInfo.InvariantCulture) + " has too few columns.");
            }

            rows.Add(columns);
        }

        return rows;
    }

    private static string StripV7(string uri) => uri.StartsWith(V7Prefix, StringComparison.Ordinal) ? uri[V7Prefix.Length..] : uri;

    // The tag of an enumeration value id: the text after "enum-" or after the last '-', whichever is shorter.
    private static string ValueTag(string id)
    {
        var tag = id.StartsWith("enum-", StringComparison.Ordinal) ? id["enum-".Length..] : id;
        var dash = id.LastIndexOf('-');
        return dash >= 0 && id.Length - dash - 1 < tag.Length ? id[(dash + 1)..] : tag;
    }

    /// <summary>One row of a substructures table, with what the generator needs to give it a payload.</summary>
    /// <param name="Superstructure">The parent's structure type id; empty at level 0.</param>
    /// <param name="Tag">The tag.</param>
    /// <param name="Structure">The structure type id.</param>
    /// <param name="PointerTarget">The record type id a pointer payload names, or empty.</param>
    /// <param name="Optional">Whether the 5.5.1 payload may be a pointer or not.</param>
    /// <param name="Payload70">The 7.0 payload type of the structure id, or empty.</param>
    /// <param name="Enumeration">The first value of the structure's enumeration, or null.</param>
    internal sealed record SpecRow(string Superstructure, string Tag, string Structure, string PointerTarget, bool Optional, string Payload70, string? Enumeration);

    private sealed class Generator(GedcomSpecVersion version, int variant, IReadOnlyList<SpecRow> rows)
    {
        private readonly StringBuilder _text = new();
        private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<SpecRow>> _children = Group(rows);
        private readonly bool _is70 = version == GedcomSpecVersion.Gedcom70;
        private int _optionalCount;

        public string Build()
        {
            var level0 = _children[""];
            Emit(0, level0.Single(r => r.Tag == "HEAD"));
            foreach (var row in level0)
            {
                if (row.Tag is not ("HEAD" or "TRLR"))
                {
                    Emit(0, row);
                }
            }

            Emit(0, level0.Single(r => r.Tag == "TRLR"));
            return _text.ToString();
        }

        private static Dictionary<string, List<SpecRow>> Group(IReadOnlyList<SpecRow> rows)
        {
            var children = new Dictionary<string, List<SpecRow>>(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                if (!children.TryGetValue(row.Superstructure, out var list))
                {
                    list = [];
                    children.Add(row.Superstructure, list);
                }

                list.Add(row);
            }

            return children;
        }

        private void Emit(int level, SpecRow row)
        {
            var expand = _expanded.Add(row.Structure);
            // A later occurrence still takes its required children (an event HUSB without its AGE is invalid).
            var all = _children.GetValueOrDefault(row.Structure) ?? [];
            var children = expand ? all : all.Where(c => Required70.Value.Contains((row.Structure, c.Structure))).ToList();
            if (level == 0 && RecordXrefs.TryGetValue(row.Structure, out var recordXref))
            {
                Line(level, recordXref, row.Tag, Payload(row));
                EmitChildren(level, row, children);
                return;
            }

            if (row.Optional && !_is70)
            {
                EmitOptional(level, row, children);
                return;
            }

            Line(level, null, row.Tag, Payload(row));
            EmitChildren(level, row, children);
        }

        // A 5.5.1 structure that may be a pointer or not. OBJE with children is inline (its pointer form has none); a
        // structure with inline-only children is a pointer with the rest, then inline with those; otherwise pointer and
        // text alternate, so both forms are read.
        private void EmitOptional(int level, SpecRow row, List<SpecRow> children)
        {
            var xref = RecordXrefs[row.PointerTarget];
            if (row.Tag == "OBJE" && children.Count > 0)
            {
                Line(level, null, row.Tag, null);
                EmitChildren(level, row, children);
                return;
            }

            if (InlineOnlyChildren551.TryGetValue(row.Tag, out var inlineOnly) && children.Count > 0)
            {
                Line(level, null, row.Tag, xref);
                EmitChildren(level, row, children.Where(c => !inlineOnly.Contains(c.Tag)).ToList());
                Line(level, null, row.Tag, row.Tag == "SOUR" ? "Inline source" : "Text");
                EmitChildren(level, row, children.Where(c => inlineOnly.Contains(c.Tag)).ToList());
                return;
            }

            // OBJE is a pointer; REPO a pointer or bare; NOTE and SOUR a pointer or text, alternately.
            var pointer = row.Tag == "OBJE" || _optionalCount++ % 2 == 0;
            Line(level, null, row.Tag, pointer ? xref : row.Tag == "REPO" ? null : "Text");
            EmitChildren(level, row, children);
        }

        private void EmitChildren(int level, SpecRow parent, List<SpecRow> children)
        {
            foreach (var child in children)
            {
                if (IsSkippedBySharedSlot(parent.Structure, child.Tag))
                {
                    continue;
                }

                Emit(level + 1, child);
            }
        }

        private bool IsSkippedBySharedSlot(string superstructure, string tag)
        {
            foreach (var (parent, first, second) in _is70 ? SharedSlots70 : SharedSlots551)
            {
                if (parent == superstructure && tag == (variant == 0 ? second : first))
                {
                    return true;
                }
            }

            return false;
        }

        private string? Payload(SpecRow row)
        {
            var overrides = _is70 ? Overrides70 : Overrides551;
            if (overrides.TryGetValue(row.Structure, out var value))
            {
                return value;
            }

            if (row.PointerTarget.Length > 0)
            {
                return RecordXrefs[row.PointerTarget];
            }

            var payload = StripV7(row.Payload70);
            if (payload.Length == 0)
            {
                // No 7.0 payload: an empty 7.0 structure, or a 5.5.1 structure with no 7.0 id.
                if (_is70 || row.Structure == "g551-record-SUBN" || IsKnown70(row.Structure))
                {
                    return null;
                }

                return row.Enumeration ?? "Text";
            }

            return payload switch
            {
                "type-Enum" or "type-List#Enum" => row.Enumeration ?? "Text",
                "Y|<NULL>" => "Y",
                "type-Date" => "1 JAN 2000",
                "type-Date#exact" => "1 JAN 2000",
                "type-Date#period" => "FROM 1900 TO 2000",
                "type-Time" => "12:00:00",
                "type-Age" => "30y",
                "type-Name" => "John /Smith/",
                "type-FilePath" => "media/photo.jpg",
                "type-Latitude" => "N10.5",
                "type-Longitude" => "W20.5",
                "type-TagDef" => "_EXT https://example.com/_EXT",
                "type-List#Text" => "Town, County, Country",
                "http://www.w3.org/2001/XMLSchema#nonNegativeInteger" => "1",
                "http://www.w3.org/2001/XMLSchema#Language" => "en",
                "http://www.w3.org/2001/XMLSchema#anyURI" => "https://example.com/id",
                "http://www.w3.org/ns/dcat#mediaType" => row.Structure == "MIME" ? "text/plain" : "image/jpeg",
                "http://www.w3.org/2001/XMLSchema#string" => "Text",
                _ => throw new InvalidOperationException("No payload for the type " + payload + " of " + row.Structure + "."),
            };
        }

        // Whether the 7.0 payloads table has a row for the id: the 5.5.1 rows read the 7.0 payload of a shared id, and an
        // empty one means an empty structure.
        private static bool IsKnown70(string structure) => Payloads70Ids.Value.Contains(structure);

        private void Line(int level, string? xref, string tag, string? value)
        {
            _text.Append(level.ToString(CultureInfo.InvariantCulture));
            if (xref is not null)
            {
                _text.Append(' ').Append(xref);
            }

            _text.Append(' ').Append(tag);
            if (value is not null)
            {
                _text.Append(' ').Append(value);
            }

            _text.Append('\n');
        }
    }

    // The (superstructure, structure) pairs the 7.0 cardinalities make required ({1:1} or {1:M}); the 5.5.1 rows share them.
    private static readonly Lazy<HashSet<(string, string)>> Required70 = new(() =>
    {
        var required = new HashSet<(string, string)>();
        foreach (var row in ReadTable("gedcom70", "cardinalities.tsv", 3))
        {
            if (row[2].StartsWith("{1:", StringComparison.Ordinal))
            {
                required.Add((StripV7(row[0]), StripV7(row[1])));
            }
        }

        return required;
    });

    private static readonly Lazy<HashSet<string>> Payloads70Ids = new(() =>
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in ReadTable("gedcom70", "payloads.tsv", 1))
        {
            ids.Add(StripV7(row[0]));
        }

        return ids;
    });
}
