using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Spec;

/// <summary>
/// Checks the mapping registry against the FamilySearch GEDCOM 7.0 tables (<c>tests/spec/gedcom70</c>) and the
/// hand-written GEDCOM 5.5.1 table (<c>tests/spec/gedcom551</c>). Every (superstructure, tag) pair must be covered by a
/// rule, with the table's structure type id, in the version that has it.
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
    public void EveryGedcom70SubstructureIsCovered()
    {
        var rows = Gedcom70Substructures();
        Assert.True(rows.Count > 1000, "The 7.0 substructures table did not load.");
        AssertCovered(rows, GedcomVersions.V70);
    }

    [Fact]
    public void EveryGedcom551SubstructureIsCovered()
    {
        var rows = Gedcom551Substructures();
        Assert.True(rows.Count > 1000, "The 5.5.1 substructures table did not load.");
        AssertCovered(rows, GedcomVersions.V551);
    }

    [Fact]
    public void AllPendingRowsAreGone()
    {
        // Plan 3 finished mapping every record, so the pending lists no longer exist in the source tree. The root is the
        // first ancestor with a .git entry (a folder, or a file in a worktree).
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !Directory.Exists(Path.Combine(root.FullName, ".git")) && !File.Exists(Path.Combine(root.FullName, ".git")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        Assert.True(Directory.Exists(Path.Combine(root.FullName, "tests", "spec")), "The spec folder was not found under the repository root.");
        foreach (var name in new[] { "pending-gedcom70.txt", "pending-gedcom551.txt" })
        {
            Assert.False(File.Exists(Path.Combine(root.FullName, "tests", "spec", name)), name + " must not exist: every spec pair is covered.");
        }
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
    public void PayloadTableParsesPointerTargets()
    {
        var payloads = Gedcom70Payloads();
        Assert.Equal("record-FAM", PointerRecordId(payloads["ADOP-FAMC"]));
        Assert.True(RecordKinds.TryGetValue(PointerRecordId(payloads["ADOP-FAMC"])!, out var kind));
        Assert.Equal(RecordKind.Family, kind);
        Assert.Null(PointerRecordId(payloads["NOTE"]));
    }

    [Fact]
    public void EverySuperstructureIdIsTheStructureOfARow()
    {
        var failures = new List<string>();
        CheckSuperstructuresAreReached(Gedcom70Substructures(), "gedcom70", failures);
        CheckSuperstructuresAreReached(Gedcom551Substructures(), "gedcom551", failures);
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void EveryRuleMatchesASpecPair()
    {
        var tables = new[]
        {
            (Version: GedcomVersions.V70, Name: "7.0", Pairs: PairStructures(Gedcom70Substructures())),
            (Version: GedcomVersions.V551, Name: "5.5.1", Pairs: PairStructures(Gedcom551Substructures())),
        };

        var failures = new List<string>();
        var checkedRules = 0;
        foreach (var map in MappingRegistry.Maps)
        {
            checkedRules += CheckRulesMatchSpecPairs(map, tables, failures);
        }

        Assert.True(checkedRules > 0, "The registry has no rules that are not placeholders.");
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    // Every record type id, including records whose maps later tasks register.
    private static readonly string[] RecordTypeIds =
    [
        "record-INDI", "record-FAM", "record-OBJE", "record-SOUR", "record-SNOTE", "g551-record-NOTE",
        "g551-record-SUBN", "record-SUBM", "record-REPO",
    ];

    private static readonly string[] RecordBaseTags = ["REFN", "UID", "EXID", "RIN", "AFN", "RFN", "CHAN", "CREA", "NOTE", "SNOTE"];

    private sealed class ProbeRecord : GedcomRecord
    {
    }

    [Fact]
    public void SharedRecordRulesMatchTheSpecForEveryRecord()
    {
        // A throwaway map with the shared record rules for every record type id, so the rows for records not mapped
        // yet are proven against both tables rather than checked by hand.
        var map = new StructureMap<ProbeRecord>(RecordTypeIds);
        foreach (var recordTypeId in RecordTypeIds)
        {
            map.AddRecordRules(recordTypeId);
        }

        var tables = new[]
        {
            (Version: GedcomVersions.V70, Name: "7.0", Rows: Gedcom70Substructures()),
            (Version: GedcomVersions.V551, Name: "5.5.1", Rows: Gedcom551Substructures()),
        };

        var failures = new List<string>();
        var checkedRules = CheckRulesMatchSpecPairs(
            map,
            [(tables[0].Version, tables[0].Name, PairStructures(tables[0].Rows)), (tables[1].Version, tables[1].Name, PairStructures(tables[1].Rows))],
            failures);

        // The reverse: every identifier, CHAN, CREA, NOTE and SNOTE pair a table lists under a record has a rule with its type id.
        var checkedRows = 0;
        foreach (var (version, name, rows) in tables)
        {
            foreach (var row in rows)
            {
                if (Array.IndexOf(RecordTypeIds, row.Superstructure) < 0 || Array.IndexOf(RecordBaseTags, row.Tag) < 0)
                {
                    continue;
                }

                checkedRows++;
                var rule = map.FindRule(row.Tag, version, row.Superstructure);
                if (rule is null)
                {
                    failures.Add(Pair(row) + ": the " + name + " table lists it but the shared record rules have none");
                }
                else if (!string.Equals(rule.TypeId, row.Structure, StringComparison.Ordinal))
                {
                    failures.Add(Pair(row) + ": the rule's type id is " + rule.TypeId + " but the " + name + " structure is " + row.Structure);
                }
            }
        }

        Assert.True(checkedRules > 40, "Too few shared record rules were checked: " + checkedRules);
        Assert.True(checkedRows > 40, "Too few record rows were checked: " + checkedRows);
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    // Checks every rule of map against the tables; returns how many rules it checked.
    private static int CheckRulesMatchSpecPairs(
        StructureMap map,
        (GedcomVersions Version, string Name, Dictionary<(string, string), string> Pairs)[] tables,
        List<string> failures)
    {
        var checkedRules = 0;
        foreach (var rule in map.Rules)
        {
            checkedRules++;
            foreach (var (version, name, pairs) in tables)
            {
                if ((rule.Versions & version) == 0)
                {
                    continue;
                }

                foreach (var parent in rule.Under ?? (IEnumerable<string>)map.ServedTypeIds)
                {
                    var where = (parent.Length == 0 ? "(level 0)" : parent) + "\t" + rule.Tag;
                    if (!pairs.TryGetValue((parent, rule.Tag), out var structure))
                    {
                        failures.Add(where + ": the rule (" + rule.TypeId + ") applies in " + name + " but the " + name + " table has no such pair");
                    }
                    else if (!string.Equals(structure, rule.TypeId, StringComparison.Ordinal))
                    {
                        failures.Add(where + ": the rule's type id is " + rule.TypeId + " but the " + name + " structure is " + structure);
                    }
                }
            }
        }

        return checkedRules;
    }

    [Fact]
    public void PointerPayloadsMatchTheSpec()
    {
        var payloads = Gedcom70Payloads();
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

            var record = PointerRecordId(payload);
            if (record is not null)
            {
                if (!TakesAPointer(rule.Pointer) || !RecordKinds.TryGetValue(record, out var kind) || rule.Target != kind)
                {
                    failures.Add(Pair(row) + ": the spec payload is a pointer to " + record + " but the rule is " + rule.Pointer + " to " + rule.Target);
                }
            }
            else if (TakesAPointer(rule.Pointer))
            {
                // Required or Optional: an Optional rule must not accept a 7.0 pointer where 7.0 has text (NOTE @N1@).
                failures.Add(Pair(row) + ": the rule accepts a pointer (" + rule.Pointer + ") but the spec payload is '" + StripV7(payload) + "'");
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private static bool TakesAPointer(PointerShape shape) => shape is PointerShape.Required or PointerShape.Optional or PointerShape.PointerOrEmpty;

    [Fact]
    public void EmptyPayloadsMatchTheSpec()
    {
        // Every covered 7.0 pair whose structure has an empty payload row uses the Empty shape, and every Empty rule's
        // structure has an empty payload row. Level-0 rows (HEAD, TRLR, the records) are included.
        var payloads = Gedcom70Payloads();
        var failures = new List<string>();
        var empty = 0;
        foreach (var row in Gedcom70Substructures())
        {
            if (!MappingRegistry.Covers(row.Superstructure, row.Tag, GedcomVersions.V70, out var rule)
                || !payloads.TryGetValue(rule.TypeId, out var payload))
            {
                continue;
            }

            if ((payload.Length == 0) != (rule.Pointer == PointerShape.Empty))
            {
                failures.Add(Pair(row) + ": the spec payload is '" + StripV7(payload) + "' but the rule's shape is " + rule.Pointer);
            }

            empty += rule.Pointer == PointerShape.Empty ? 1 : 0;
        }

        Assert.True(empty > 40, "Too few empty-payload pairs were checked: " + empty);
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    // The 5.5.1 structures with a g551 id whose grammar gives no payload; every other g551 structure has one.
    private static readonly string[] Gedcom551EmptyPayloadIds = ["g551-record-SUBN"];

    [Fact]
    public void Gedcom551EmptyPayloadsFollowThe70Rows()
    {
        // The 5.5.1 table does not record payloads. A 5.5.1 structure that shares a 7.0 id has an empty payload exactly
        // when the 7.0 row does (the two grammars agree for every such structure the model covers: CHAN, DATA, MAP,
        // the ordinances, the event spouses, GEDC, HEAD-PLAC, HEAD, TRLR and the records); a g551 id is listed above.
        var payloads = Gedcom70Payloads();
        var failures = new List<string>();
        foreach (var row in Gedcom551Substructures())
        {
            if (!MappingRegistry.Covers(row.Superstructure, row.Tag, GedcomVersions.V551, out var rule))
            {
                continue;
            }

            var expected = payloads.TryGetValue(rule.TypeId, out var payload)
                ? payload.Length == 0
                : Array.IndexOf(Gedcom551EmptyPayloadIds, rule.TypeId) >= 0;
            if (expected != (rule.Pointer == PointerShape.Empty))
            {
                failures.Add(Pair(row) + ": the payload should " + (expected ? "" : "not ") + "be empty but the rule's shape is " + rule.Pointer);
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void OnlyRecordRulesTakeAnXref()
    {
        var failures = new List<string>();
        var records = 0;
        foreach (var map in MappingRegistry.Maps)
        {
            var level0 = map.ServedTypeIds.Count == 1 && map.ServedTypeIds[0].Length == 0;
            foreach (var rule in map.Rules)
            {
                var isRecord = level0 && Array.IndexOf(RecordTypeIds, rule.TypeId) >= 0;
                records += isRecord ? 1 : 0;
                if (rule.TakesXref != isRecord)
                {
                    failures.Add(rule.Tag + " (" + rule.TypeId + "): TakesXref is " + rule.TakesXref + " but it is " + (isRecord ? "" : "not ") + "a record rule");
                }
            }
        }

        Assert.Equal(RecordTypeIds.Length, records);
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void OnlyTheFiveFiveOneListMembersOverflow()
    {
        // A 5.5.1 single rule that maps into a list the model shares with the repeatable 7.0 rule (spec 6.2 step 4).
        var overflowing = new List<string>();
        foreach (var map in MappingRegistry.Maps)
        {
            foreach (var rule in map.Rules)
            {
                if (rule.OverflowsToList)
                {
                    Assert.True(rule.Single && rule.Versions == GedcomVersions.V551, rule.Tag + " (" + rule.TypeId + ") overflows but is not a 5.5.1 single rule");
                    overflowing.Add(rule.TypeId);
                }
            }
        }

        Assert.Equal(["FAM-NCHI", "GIVN", "NICK", "NPFX", "NSFX", "SPFX", "SURN"], overflowing.Distinct().Order(StringComparer.Ordinal));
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
                // The table does not say which inline forms take text: the note's and the citation's do.
                expectedShape = row.Tag is "NOTE" or "SOUR" ? PointerShape.Optional : PointerShape.PointerOrEmpty;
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

            // The table records pointers only; an Empty rule (no payload) is a non-pointer rule here.
            var shape = rule.Pointer == PointerShape.Empty ? PointerShape.None : rule.Pointer;
            if (shape != expectedShape || rule.Target != expectedTarget)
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

    // Every pair must be covered by a rule that uses the table's structure type id.
    private static void AssertCovered(IReadOnlyList<SpecRow> rows, GedcomVersions version)
    {
        var failures = new List<string>();
        var spec = new HashSet<(string, string)>();
        foreach (var row in rows)
        {
            if (row.Tag == "CONT" || !spec.Add((row.Superstructure, row.Tag)))
            {
                continue;
            }

            if (!MappingRegistry.Covers(row.Superstructure, row.Tag, version, out var rule))
            {
                failures.Add(Pair(row) + ": not covered by any rule");
            }
            else if (!string.Equals(rule.TypeId, row.Structure, StringComparison.Ordinal))
            {
                failures.Add(Pair(row) + ": covered with type id " + rule.TypeId + " but the spec structure is " + row.Structure);
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    // A table is closed: every superstructure id (other than level 0) is the structure id of some row.
    private static void CheckSuperstructuresAreReached(List<SpecRow> rows, string table, List<string> failures)
    {
        var structures = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            structures.Add(row.Structure);
        }

        var reported = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row.Superstructure.Length != 0 && !structures.Contains(row.Superstructure) && reported.Add(row.Superstructure))
            {
                failures.Add(table + ": the superstructure id " + row.Superstructure + " is not the structure of any row");
            }
        }
    }

    private static Dictionary<(string, string), string> PairStructures(List<SpecRow> rows)
    {
        var pairs = new Dictionary<(string, string), string>();
        foreach (var row in rows)
        {
            pairs.TryAdd((row.Superstructure, row.Tag), row.Structure);
        }

        return pairs;
    }

    // Structure id to payload, both as written in payloads.tsv except the structure's prefix.
    private static Dictionary<string, string> Gedcom70Payloads()
    {
        var payloads = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in ReadTable("gedcom70", "payloads.tsv", 1))
        {
            payloads.Add(StripV7(row[0]), row.Length > 1 ? row[1] : "");
        }

        return payloads;
    }

    // The record id a pointer payload (@<https://gedcom.io/terms/v7/record-FAM>@) names, or null for another payload.
    private static string? PointerRecordId(string payload) =>
        payload.Length > 4 && payload.StartsWith("@<", StringComparison.Ordinal) && payload.EndsWith(">@", StringComparison.Ordinal)
            ? StripV7(payload[2..^2])
            : null;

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

    /// <summary>Gets every tag of the 5.5.1 and 7.0 substructure tables, records and continuation tags included.</summary>
    internal static HashSet<string> Tags() =>
        Gedcom70Substructures().Concat(Gedcom551Substructures()).Select(r => r.Tag).Concat(["CONC", "CONT"]).ToHashSet(StringComparer.Ordinal);

    [Fact]
    public void StandardTagsAreTheTagsOfBothTables()
    {
        var tags = Tags();
        Assert.True(tags.Count > 100, "The substructure tables did not load.");
        Assert.Equal(tags.Order(StringComparer.Ordinal), StandardTags.All.Order(StringComparer.Ordinal));

        Assert.True(StandardTags.IsStandardOrExtension("NOTE"));
        Assert.True(StandardTags.IsStandardOrExtension("_LOC"));
        Assert.False(StandardTags.IsStandardOrExtension("note"));
        Assert.False(StandardTags.IsStandardOrExtension("_"));
        Assert.False(StandardTags.IsStandardOrExtension("_A!"));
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
