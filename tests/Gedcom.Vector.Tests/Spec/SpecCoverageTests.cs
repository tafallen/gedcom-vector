using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Spec;

/// <summary>
/// Checks the mapping registry against the FamilySearch GEDCOM 7.0 tables (<c>tests/spec/gedcom70</c>) and the
/// hand-written GEDCOM 5.5.1 table (<c>tests/spec/gedcom551</c>). Every (superstructure, tag) pair is either covered by a
/// rule or listed in the version's pending file, never both, so each area task deletes the rows it maps.
/// </summary>
public class SpecCoverageTests
{
    private const string V7Prefix = "https://gedcom.io/terms/v7/";

    // The model enumeration each enumerated structure parses with, as a "does the tag parse" check.
    private static readonly Dictionary<string, Func<string, bool>> EnumerationParsers = new(StringComparer.Ordinal)
    {
        ["SEX"] = static tag => GedcomEnumValue.Parse<Sex>(tag).IsKnown,
        ["RESN"] = static tag => GedcomEnumValue.Parse<Restriction>(tag).IsKnown,
        ["PEDI"] = static tag => GedcomEnumValue.Parse<Pedigree>(tag).IsKnown,
        ["FAMC-STAT"] = static tag => GedcomEnumValue.Parse<ChildLinkStatus>(tag).IsKnown,
        ["ord-STAT"] = static tag => GedcomEnumValue.Parse<OrdinanceStatus>(tag).IsKnown,
        ["NAME-TYPE"] = static tag => GedcomEnumValue.Parse<NameType>(tag).IsKnown,
        ["ROLE"] = static tag => GedcomEnumValue.Parse<AssociationRole>(tag).IsKnown,
        ["MEDI"] = static tag => GedcomEnumValue.Parse<Medium>(tag).IsKnown,
        ["QUAY"] = static tag => GedcomEnumValue.Parse<DataQuality>(tag).IsKnown,
        ["FAMC-ADOP"] = static tag => GedcomEnumValue.Parse<AdoptingParent>(tag).IsKnown,
        ["DATA-EVEN"] = static tag => GedcomEnumValue.Parse<EventAttributeType>(tag).IsKnown,
        ["SOUR-EVEN"] = static tag => GedcomEnumValue.Parse<EventAttributeType>(tag).IsKnown,
        ["NO"] = static tag => GedcomEnumValue.Parse<EventAttributeType>(tag).IsKnown,

        // 5.5.1 only: MULTIMEDIA_RECORD's FILE.FORM.TYPE holds a SOURCE_MEDIA_TYPE.
        ["g551-FORM-TYPE"] = static tag => GedcomEnumValue.Parse<Medium>(tag).IsKnown,
    };

    private static readonly Dictionary<string, RecordKind> RecordKinds = new(StringComparer.Ordinal)
    {
        ["record-INDI"] = RecordKind.Individual,
        ["record-FAM"] = RecordKind.Family,
        ["record-SOUR"] = RecordKind.Source,
        ["record-REPO"] = RecordKind.Repository,
        ["record-SNOTE"] = RecordKind.SharedNote,
        ["record-OBJE"] = RecordKind.Multimedia,
        ["record-SUBM"] = RecordKind.Submitter,
        ["g551-record-SUBN"] = RecordKind.Submission,
    };

    [Fact]
    public void EveryGedcom70SubstructureIsCoveredOrPending()
    {
        var rows = Gedcom70Substructures();
        Assert.True(rows.Count > 1000, "The 7.0 substructures table did not load.");
        AssertCoveredOrPending(rows, "pending-gedcom70.txt", GedcomVersions.V70);
    }

    [Fact]
    public void EveryGedcom551SubstructureIsCoveredOrPending()
    {
        var rows = Gedcom551Substructures();
        Assert.True(rows.Count > 1000, "The 5.5.1 substructures table did not load.");
        AssertCoveredOrPending(rows, "pending-gedcom551.txt", GedcomVersions.V551);
    }

    [Fact]
    public void EveryGedcom70EnumerationValueParses()
    {
        var sets = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var row in ReadTable("gedcom70", "enumerationsets.tsv", 2))
        {
            var set = StripV7(row[0]);
            if (!sets.TryGetValue(set, out var values))
            {
                values = [];
                sets.Add(set, values);
            }

            values.Add(StripV7(row[1]));
        }

        var failures = new List<string>();
        var checkedValues = 0;
        foreach (var row in ReadTable("gedcom70", "enumerations.tsv", 2))
        {
            var structure = StripV7(row[0]);
            var set = StripV7(row[1]);
            if (!EnumerationParsers.TryGetValue(structure, out var parses))
            {
                failures.Add(structure + ": no model enumeration is paired with this structure");
                continue;
            }

            if (!sets.TryGetValue(set, out var values))
            {
                failures.Add(structure + ": the set " + set + " has no values");
                continue;
            }

            foreach (var value in values)
            {
                var tag = ValueTag(value);
                checkedValues++;
                if (!parses(tag))
                {
                    failures.Add(structure + " " + tag + " (" + value + ") does not parse");
                }
            }
        }

        Assert.True(checkedValues > 100, "The 7.0 enumeration tables did not load.");
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void EveryGedcom551EnumerationValueParses()
    {
        var failures = new List<string>();
        var checkedValues = 0;
        foreach (var row in ReadTable("gedcom551", "enumerations.tsv", 3))
        {
            var structure = row[0];
            var value = row[1];
            if (!EnumerationParsers.TryGetValue(structure, out var parses))
            {
                failures.Add(structure + ": no model enumeration is paired with this structure");
                continue;
            }

            checkedValues++;
            if (!parses(value))
            {
                failures.Add(structure + " " + value + " (" + row[2] + ") does not parse");
            }
        }

        Assert.True(checkedValues > 100, "The 5.5.1 enumeration table did not load.");
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void PointerPayloadsMatchTheSpec()
    {
        var payloads = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in ReadTable("gedcom70", "payloads.tsv", 1))
        {
            payloads.Add(StripV7(row[0]), row.Length > 1 ? StripV7(row[1]) : "");
        }

        var failures = new List<string>();
        foreach (var row in Gedcom70Substructures())
        {
            if (!MappingRegistry.Covers(row.Superstructure, row.Tag, GedcomVersions.V70, out var rule))
            {
                continue;
            }

            if (!payloads.TryGetValue(rule.TypeId, out var payload))
            {
                failures.Add(Pair(row) + ": the rule's type id " + rule.TypeId + " has no 7.0 payload row");
                continue;
            }

            var isPointer = payload.StartsWith("@<", StringComparison.Ordinal) && payload.EndsWith(">@", StringComparison.Ordinal);
            if (isPointer)
            {
                var record = payload[2..^2];
                if (rule.Pointer == PointerShape.None || !RecordKinds.TryGetValue(record, out var kind) || rule.Target != kind)
                {
                    failures.Add(Pair(row) + ": the spec payload is " + payload + " but the rule is " + rule.Pointer + " to " + rule.Target);
                }
            }
            else if (rule.Pointer == PointerShape.Required)
            {
                failures.Add(Pair(row) + ": the rule requires a pointer but the spec payload is '" + payload + "'");
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void Gedcom551PointerPayloadsMatchTheTable()
    {
        var failures = new List<string>();
        foreach (var row in Gedcom551Substructures())
        {
            if (!MappingRegistry.Covers(row.Superstructure, row.Tag, GedcomVersions.V551, out var rule))
            {
                continue;
            }

            var target = row.PointerTarget;
            var expectedShape = PointerShape.None;
            if (target.StartsWith("optional:", StringComparison.Ordinal))
            {
                expectedShape = PointerShape.Optional;
                target = target["optional:".Length..];
            }
            else if (target.Length > 0)
            {
                expectedShape = PointerShape.Required;
            }

            RecordKind? expectedTarget = null;
            if (target.Length > 0)
            {
                if (!RecordKinds.TryGetValue(target, out var kind))
                {
                    failures.Add(Pair(row) + ": the table names an unknown pointer target " + target);
                    continue;
                }

                expectedTarget = kind;
            }

            if (rule.Pointer != expectedShape || rule.Target != expectedTarget)
            {
                failures.Add(Pair(row) + ": the table says " + expectedShape + " to " + expectedTarget + " but the rule is " + rule.Pointer + " to " + rule.Target);
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void CardinalityMatchesTheSpec()
    {
        var cardinalities = new Dictionary<(string, string), string>();
        foreach (var row in ReadTable("gedcom70", "cardinalities.tsv", 3))
        {
            cardinalities.Add((StripV7(row[0]), StripV7(row[1])), row[2]);
        }

        var failures = new List<string>();
        foreach (var row in Gedcom70Substructures())
        {
            if (!MappingRegistry.Covers(row.Superstructure, row.Tag, GedcomVersions.V70, out var rule))
            {
                continue;
            }

            if (!cardinalities.TryGetValue((row.Superstructure, row.Structure), out var cardinality))
            {
                // cardinalities.tsv has no level-0 rows; the 7.0 dataset grammar gives HEAD and TRLR {1:1}, records {0:M}.
                if (row.Superstructure.Length != 0)
                {
                    failures.Add(Pair(row) + ": no 7.0 cardinality row");
                    continue;
                }

                cardinality = row.Tag is "HEAD" or "TRLR" ? "{1:1}" : "{0:M}";
            }

            var single = cardinality is "{0:1}" or "{1:1}";
            if (rule.Single != single)
            {
                failures.Add(Pair(row) + ": the spec cardinality is " + cardinality + " but the rule's Single is " + rule.Single);
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void Gedcom551CardinalityMatchesTheTable()
    {
        var failures = new List<string>();
        foreach (var row in Gedcom551Substructures())
        {
            if (MappingRegistry.Covers(row.Superstructure, row.Tag, GedcomVersions.V551, out var rule) && rule.Single != row.Single)
            {
                failures.Add(Pair(row) + ": the table's single is " + row.Single + " but the rule's Single is " + rule.Single);
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    // A covered pair must not be pending and must use the table's structure type id; an uncovered pair must be pending.
    private static void AssertCoveredOrPending(IReadOnlyList<SpecRow> rows, string pendingFile, GedcomVersions version)
    {
        var pending = ReadPending(pendingFile, out var failures);
        var spec = new HashSet<(string, string)>();
        foreach (var row in rows)
        {
            var pair = (row.Superstructure, row.Tag);
            if (row.Tag == "CONT" || !spec.Add(pair))
            {
                continue;
            }

            var isPending = pending.Contains(pair);
            if (MappingRegistry.Covers(row.Superstructure, row.Tag, version, out var rule))
            {
                if (isPending)
                {
                    failures.Add(Pair(row) + ": covered but still listed in " + pendingFile + " (stale row; delete it)");
                }

                if (!string.Equals(rule.TypeId, row.Structure, StringComparison.Ordinal))
                {
                    failures.Add(Pair(row) + ": covered with type id " + rule.TypeId + " but the spec structure is " + row.Structure);
                }
            }
            else if (!isPending)
            {
                failures.Add(Pair(row) + ": not covered by any rule and not listed in " + pendingFile);
            }
        }

        foreach (var pair in pending)
        {
            if (!spec.Contains(pair))
            {
                failures.Add(pair.Item1 + "\t" + pair.Item2 + ": listed in " + pendingFile + " but not a row of the spec table");
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private static HashSet<(string, string)> ReadPending(string fileName, out List<string> failures)
    {
        failures = [];
        var pending = new HashSet<(string, string)>();
        foreach (var line in File.ReadAllLines(SpecPath(fileName)))
        {
            if (line.Length == 0)
            {
                continue;
            }

            var columns = line.Split('\t');
            if (columns.Length != 2 || !pending.Add((columns[0], columns[1])))
            {
                failures.Add(fileName + ": malformed or repeated row '" + line + "'");
            }
        }

        return pending;
    }

    private static List<SpecRow> Gedcom70Substructures()
    {
        var rows = new List<SpecRow>();
        foreach (var row in ReadTable("gedcom70", "substructures.tsv", 3))
        {
            rows.Add(new SpecRow(StripV7(row[0]), row[1], StripV7(row[2]), Single: false, PointerTarget: ""));
        }

        return rows;
    }

    private static List<SpecRow> Gedcom551Substructures()
    {
        var rows = new List<SpecRow>();
        foreach (var row in ReadTable("gedcom551", "substructures.tsv", 4))
        {
            var single = row[3] switch
            {
                "true" => true,
                "false" => false,
                _ => throw new InvalidDataException("The 5.5.1 single column holds '" + row[3] + "'."),
            };
            rows.Add(new SpecRow(row[0], row[1], row[2], single, row.Length > 4 ? row[4] : ""));
        }

        return rows;
    }

    // Reads a tab separated table, skipping the header row; trailing empty columns may be absent.
    private static List<string[]> ReadTable(string folder, string fileName, int minimumColumns)
    {
        var lines = File.ReadAllLines(SpecPath(Path.Combine(folder, fileName)));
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
                throw new InvalidDataException(fileName + " line " + (i + 1) + " has " + columns.Length + " columns.");
            }

            rows.Add(columns);
        }

        return rows;
    }

    private static string SpecPath(string relative) => Path.Combine(AppContext.BaseDirectory, "spec", relative);

    private static string StripV7(string uri) => uri.StartsWith(V7Prefix, StringComparison.Ordinal) ? uri[V7Prefix.Length..] : uri;

    // The tag of an enumeration value id: the text after "enum-" or after the last '-', whichever is shorter.
    private static string ValueTag(string id)
    {
        var tag = id;
        if (id.StartsWith("enum-", StringComparison.Ordinal))
        {
            tag = id["enum-".Length..];
        }

        var dash = id.LastIndexOf('-');
        if (dash >= 0 && id.Length - dash - 1 < tag.Length)
        {
            tag = id[(dash + 1)..];
        }

        return tag;
    }

    private static string Pair(SpecRow row) => (row.Superstructure.Length == 0 ? "(level 0)" : row.Superstructure) + "\t" + row.Tag;

    private sealed record SpecRow(string Superstructure, string Tag, string Structure, bool Single, string PointerTarget);
}
