using Gedcom.Vector.Model;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Writing;

/// <summary>Every rule of an element map writes its content (the writer covers the whole model); a parts rule never does.</summary>
public class WriterCoverageTests
{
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
    public void EveryRuleHasAWriter()
    {
        var missing = new List<string>();
        var rules = 0;
        foreach (var map in MappingRegistry.Maps)
        {
            if (IsPartsMap(map))
            {
                continue;
            }

            foreach (var rule in map.Rules)
            {
                rules++;
                if (!rule.HasWriter)
                {
                    missing.Add(Row(map, rule));
                }
            }
        }

        Assert.True(rules > 300, "Expected the whole registry to be checked, found " + rules + " rules.");
        Assert.True(missing.Count == 0, "Rules without a writer:\n" + string.Join('\n', missing));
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

    [Fact]
    public void ElementMapRuleWithoutWriterIsRefused()
    {
        var map = new StructureMap<SourceText>("TEXT");

        Assert.Throws<InvalidOperationException>(() =>
            map.Add("MIME", "MIME", GedcomVersions.V70, static (_, _, _) => { }, write: null));
    }

    [Fact]
    public void PartsMapRuleWithWriterIsRefused()
    {
        var map = new StructureMap<DateParts>("DATE");

        Assert.Throws<InvalidOperationException>(() =>
            map.Add("TIME", "TIME", GedcomVersions.Both, static (_, _, _) => { }, write: static (_, _) => { }));
    }
}
