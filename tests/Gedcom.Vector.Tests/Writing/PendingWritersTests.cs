using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>
/// Tracks the rules still without a writer while Tasks 5 to 7 add them. Each area task deletes its maps' rows from
/// <c>PendingWriters.txt</c>; Task 7 replaces this class with <c>EveryRuleHasAWriter</c>.
/// </summary>
public class PendingWritersTests
{
    private static readonly string PendingFile = FindPendingFile();

    // A parts map reads the substructures of one scalar (its T is not a GedcomElement); the document map is not one.
    private static bool IsPartsMap(StructureMap map)
    {
        var modelType = map.GetType().GetGenericArguments()[0];
        return !typeof(GedcomElement).IsAssignableFrom(modelType) && modelType != typeof(GedcomDocument);
    }

    private static string Row(StructureMap map, ChildRule rule) => string.Join(
        '\t',
        map.ServedTypeIds[0],
        rule.Tag,
        rule.TypeId,
        rule.Versions.ToString(),
        rule.Under is null ? "-" : string.Join(',', rule.Under));

    [Fact]
    public void PendingWritersMatchRulesWithoutWriter()
    {
        var expected = new HashSet<string>(StringComparer.Ordinal);
        foreach (var map in MappingRegistry.Maps)
        {
            if (IsPartsMap(map))
            {
                continue;
            }

            foreach (var rule in map.Rules)
            {
                if (!rule.HasWriter)
                {
                    Assert.True(expected.Add(Row(map, rule)), "Duplicate row: " + Row(map, rule));
                }
            }
        }

        var listed = File.ReadAllLines(PendingFile).Where(line => line.Length > 0).ToList();
        var listedSet = new HashSet<string>(listed, StringComparer.Ordinal);

        Assert.True(listed.Count == listedSet.Count, "PendingWriters.txt has duplicate rows.");
        var missing = expected.Except(listedSet, StringComparer.Ordinal).ToList();
        var stale = listedSet.Except(expected, StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0, "Rules without a writer missing from PendingWriters.txt:\n" + string.Join('\n', missing));
        Assert.True(stale.Count == 0, "Rows in PendingWriters.txt whose rule has a writer or no longer exists:\n" + string.Join('\n', stale));
    }

    [Fact]
    public void PartRulesHaveNoWriter()
    {
        var partsMaps = 0;
        foreach (var map in MappingRegistry.Maps)
        {
            if (!IsPartsMap(map))
            {
                continue;
            }

            partsMaps++;
            foreach (var rule in map.Rules)
            {
                Assert.False(rule.HasWriter, "The parts rule " + Row(map, rule) + " has a writer.");
            }
        }

        Assert.True(partsMaps == 7, "Expected exactly the 7 parts maps (dates, phrases, media, CHAR, header PLAC, SCHMA, ADOP), found " + partsMaps + ".");
    }

    [Fact]
    public void LevelZeroRulesHaveWriters()
    {
        foreach (var rule in RecordMaps.DocumentMap.Rules)
        {
            Assert.True(rule.HasWriter, "The level-0 rule " + rule.Tag + " has no writer.");
        }
    }

    private static string FindPendingFile()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Gedcom.Vector.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "tests", "Gedcom.Vector.Tests", "Writing", "PendingWriters.txt");
    }
}
