using Gedcom.Vector.Conversion;
using Gedcom.Vector.Parsing.Mapping;
using Xunit;

namespace Gedcom.Vector.Tests.Conversion;

/// <summary>
/// Proves the conversion table complete: every structure only one version defines, at a position where the other
/// version has no rule for its tag, is either converted by a row or dropped by the loss sweep on purpose.
/// </summary>
public class ConversionCompletenessTests
{
    /// <summary>
    /// The version-only structures with no row that the loss sweep drops (or keeps as an extension, by the strategy)
    /// on purpose, per target version: the type id, the parent type id it applies under (null for every parent) and the
    /// reason in a few words. A row that rewrites values of a type id the target also has (a date, a role) does not
    /// account for the type id at a position the target lacks, so such positions are listed here too.
    /// </summary>
    private static readonly (GedcomSpecVersion Target, string TypeId, string? Under, string Reason)[] PlainDrops =
    [
        (GedcomSpecVersion.Gedcom70, "g551-HEAD-FILE", "HEAD", "7.0 has no file name (spec 6.6)"),
        (GedcomSpecVersion.Gedcom70, "g551-HEAD-SUBN", "HEAD", "7.0 has no submission (spec 6.6)"),
        (GedcomSpecVersion.Gedcom70, "g551-record-SUBN", "", "7.0 has no submission record (spec 6.6)"),

        (GedcomSpecVersion.Gedcom551, "PHRASE", null, "5.5.1 has no PHRASE; date, age, NAME.TYPE and ROLE rows merge it where 5.5.1 has free text (spec 6.6)"),
        (GedcomSpecVersion.Gedcom551, "CREA", null, "5.5.1 has no creation date (spec 6.6)"),
        (GedcomSpecVersion.Gedcom551, "NO", null, "5.5.1 has no non-event (spec 6.6)"),
        (GedcomSpecVersion.Gedcom551, "INIL", null, "5.5.1 has no initiatory ordinance (spec 6.6)"),
        (GedcomSpecVersion.Gedcom551, "MIME", null, "5.5.1 notes and extracts have no media type (spec 6.6, Ruling 15)"),
        (GedcomSpecVersion.Gedcom551, "LANG", "NOTE", "5.5.1 notes have no language (spec 6.6, Ruling 15)"),
        (GedcomSpecVersion.Gedcom551, "LANG", "TEXT", "5.5.1 extracts have no language"),
        (GedcomSpecVersion.Gedcom551, "LANG", "PLAC", "5.5.1 places have no language"),
        (GedcomSpecVersion.Gedcom551, "NOTE-TRAN", null, "5.5.1 notes have no translations (spec 6.6, Ruling 15)"),
        (GedcomSpecVersion.Gedcom551, "CROP", null, "5.5.1 has no crop (spec 6.6)"),
        (GedcomSpecVersion.Gedcom551, "FILE-TRAN", null, "5.5.1 files have no translations (spec 6.6)"),
        (GedcomSpecVersion.Gedcom551, "SCHMA", null, "5.5.1 has no schema; extension tags stay as written"),
        (GedcomSpecVersion.Gedcom551, "TIME", "DATE", "5.5.1 has a time on exact dates only"),
        (GedcomSpecVersion.Gedcom551, "REFN", "record-SUBM", "5.5.1 submitters have no user reference"),
        (GedcomSpecVersion.Gedcom551, "RESN", "record-OBJE", "5.5.1 multimedia records have no restriction"),
        (GedcomSpecVersion.Gedcom551, "FAM-FACT", null, "5.5.1 families have no generic attribute"),
        (GedcomSpecVersion.Gedcom551, "ASSO", null, "5.5.1 has associations on individuals only"),
        (GedcomSpecVersion.Gedcom551, "ADDR", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "AGNC", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "CAUS", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "DATE", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "EMAIL", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "FAX", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "HUSB", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "NOTE", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "OBJE", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "PHON", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "PLAC", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "RELI", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "RESN", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "SOUR", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "TYPE", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "WIFE", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
        (GedcomSpecVersion.Gedcom551, "WWW", "FAM-NCHI", "5.5.1 FAM.NCHI is a bare count"),
    ];

    /// <summary>
    /// Version-only positions a row converts although the target has the type id elsewhere, so the row alone does not
    /// account for them: the type id, the parent type id and the row's id. The row serves the type id (it renames the
    /// structure) or the parent (it moves the structure).
    /// </summary>
    private static readonly (GedcomSpecVersion Target, string TypeId, string Under, string RowId)[] PositionRows =
    [
        (GedcomSpecVersion.Gedcom70, "FILE", "OBJE", "embedded-obje-70"),
        (GedcomSpecVersion.Gedcom70, "TEXT", "SOUR", "inline-sour-70"),
        (GedcomSpecVersion.Gedcom551, "ROLE", "ASSO", "role-551"),
    ];

    /// <summary>
    /// Version-only positions dropped today where a conversion may exist, listed for a decision rather than called
    /// plain drops: the type id, the parent type id and the candidate conversion.
    /// </summary>
    private static readonly (GedcomSpecVersion Target, string TypeId, string Under, string Candidate)[] OpenGaps =
    [
        (GedcomSpecVersion.Gedcom551, "SOUR", "NOTE", "5.5.1 NOTE records take citations: the note could become a NOTE record with them"),
    ];

    [Fact]
    public void EveryVersionOnlyStructureHasARowOrIsAPlainDrop()
    {
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (source, target) in new[] { (GedcomVersions.V551, GedcomSpecVersion.Gedcom70), (GedcomVersions.V70, GedcomSpecVersion.Gedcom551) })
        {
            var targetVersions = source ^ GedcomVersions.Both;
            foreach (var map in MappingRegistry.Maps)
            {
                foreach (var parentTypeId in map.ServedTypeIds)
                {
                    foreach (var rule in map.Rules)
                    {
                        if (rule.Versions != source
                            || !rule.AppliesTo(source, parentTypeId)
                            || !ExistsIn(parentTypeId, targetVersions)
                            || map.FindRule(rule.Tag, targetVersions, parentTypeId) is not null
                            || (HasRow(rule.TypeId, target) && !ExistsIn(rule.TypeId, targetVersions))
                            || IsListed(rule.TypeId, parentTypeId, target))
                        {
                            continue;
                        }

                        missing.Add(target + " " + rule.TypeId + " (" + rule.Tag + " under " + parentTypeId + ")");
                    }
                }
            }
        }

        Assert.True(missing.Count == 0, "No row and no plain drop for:" + Environment.NewLine + string.Join(Environment.NewLine, missing));
    }

    [Fact]
    public void EveryListedPositionIsAVersionOnlyStructureWithoutARow()
    {
        foreach (var (target, typeId, under, reason) in PlainDrops)
        {
            Assert.False(string.IsNullOrWhiteSpace(reason), typeId);
            Assert.False(HasRow(typeId, target) && !ExistsIn(typeId, Versions(target)), target + " " + typeId + " has a row; it is not a plain drop.");
            AssertVersionOnly(target, typeId, under);
        }

        foreach (var (target, typeId, under, rowId) in PositionRows)
        {
            Assert.Contains(
                ConversionTable.Rows,
                row => row.Id == rowId && row.Target == target
                    && (row.SourceTypeIds.Contains(typeId, StringComparer.Ordinal) || row.SourceTypeIds.Contains(under, StringComparer.Ordinal)));
            AssertVersionOnly(target, typeId, under);
        }

        foreach (var (target, typeId, under, candidate) in OpenGaps)
        {
            Assert.False(string.IsNullOrWhiteSpace(candidate), typeId);
            AssertVersionOnly(target, typeId, under);
        }
    }

    private static GedcomVersions Versions(GedcomSpecVersion target) => target == GedcomSpecVersion.Gedcom70 ? GedcomVersions.V70 : GedcomVersions.V551;

    // The entry names a rule of the source version only, under the parent when one is given.
    private static void AssertVersionOnly(GedcomSpecVersion target, string typeId, string? under)
    {
        var source = Versions(target) ^ GedcomVersions.Both;
        Assert.Contains(
            MappingRegistry.Maps.SelectMany(map => map.Rules),
            rule => rule.TypeId == typeId && rule.Versions == source && (under is null || rule.AppliesTo(source, under)));
    }

    private static bool IsListed(string typeId, string parentTypeId, GedcomSpecVersion target) =>
        PlainDrops.Any(drop => drop.Target == target && drop.TypeId == typeId && (drop.Under is null || drop.Under == parentTypeId))
        || PositionRows.Any(entry => entry.Target == target && entry.TypeId == typeId && entry.Under == parentTypeId)
        || OpenGaps.Any(gap => gap.Target == target && gap.TypeId == typeId && gap.Under == parentTypeId);

    // A parent type the target version does not define is accounted for itself (a row or a plain drop), with its
    // substructures: they go with it, or its row re-parents them under a type id this test checks in turn.
    private static bool ExistsIn(string typeId, GedcomVersions versions) =>
        typeId.Length == 0 || MappingRegistry.Maps.SelectMany(map => map.Rules).Any(rule => rule.TypeId == typeId && (rule.Versions & versions) != 0);

    private static bool HasRow(string typeId, GedcomSpecVersion target) =>
        ConversionTable.Rows.Any(row => row.Target == target && row.SourceTypeIds.Contains(typeId, StringComparer.Ordinal));

}
