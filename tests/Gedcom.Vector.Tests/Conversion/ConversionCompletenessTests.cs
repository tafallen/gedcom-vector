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
        (GedcomSpecVersion.Gedcom551, "LANG", "record-SNOTE", "5.5.1 note records have no language (spec 6.6, Ruling 15)"),
        (GedcomSpecVersion.Gedcom70, "NOTE", "g551-ROMN", "7.0 name translations have no notes"),
        (GedcomSpecVersion.Gedcom70, "NOTE", "g551-FONE", "7.0 name translations have no notes"),
        (GedcomSpecVersion.Gedcom70, "SOUR", "g551-ROMN", "7.0 name translations have no citations"),
        (GedcomSpecVersion.Gedcom70, "SOUR", "g551-FONE", "7.0 name translations have no citations"),
        (GedcomSpecVersion.Gedcom551, "NOTE-TRAN", null, "5.5.1 notes have no translations (spec 6.6, Ruling 15)"),
        (GedcomSpecVersion.Gedcom551, "CROP", null, "5.5.1 has no crop (spec 6.6)"),
        (GedcomSpecVersion.Gedcom551, "FILE-TRAN", null, "5.5.1 files have no translations (spec 6.6)"),
        (GedcomSpecVersion.Gedcom551, "SCHMA", null, "5.5.1 has no schema; extension tags stay as written"),
        (GedcomSpecVersion.Gedcom551, "TIME", "DATE", "5.5.1 has a time on exact dates only"),
        (GedcomSpecVersion.Gedcom551, "REFN", "record-SUBM", "5.5.1 submitters have no user reference"),
        (GedcomSpecVersion.Gedcom551, "RESN", "record-OBJE", "5.5.1 multimedia records have no restriction"),
        (GedcomSpecVersion.Gedcom551, "FAM-FACT", null, "5.5.1 families have no attribute; FAM.EVEN is an event, not equivalent"),
        (GedcomSpecVersion.Gedcom551, "ASSO", null, "5.5.1 has associations on individuals only; moving one there loses its event"),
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
        (GedcomSpecVersion.Gedcom551, "EXID-TYPE", "EXID", "exid-551"),
        (GedcomSpecVersion.Gedcom551, "LANG", "NAME-TRAN", "name-tran-551"),
        (GedcomSpecVersion.Gedcom551, "LANG", "PLAC-TRAN", "plac-tran-551"),
        (GedcomSpecVersion.Gedcom70, "g551-ROMN-TYPE", "g551-ROMN", "romn-70"),
        (GedcomSpecVersion.Gedcom70, "g551-FONE-TYPE", "g551-FONE", "fone-70"),
        (GedcomSpecVersion.Gedcom70, "g551-ROMN-TYPE", "g551-PLAC-ROMN", "plac-romn-70"),
        (GedcomSpecVersion.Gedcom70, "g551-FONE-TYPE", "g551-PLAC-FONE", "plac-fone-70"),
        (GedcomSpecVersion.Gedcom551, "SOUR", "NOTE", "inline-note-551"),
    ];

    /// <summary>
    /// Version-only parent types that a row changes: the parent, the type ids its row makes of it in the target, and what
    /// the row does. Their substructures are checked under each of those type ids, since the row may make any of them. An
    /// empty list means the row removes the parent, keeps it whole as an extension, or only rewrites its value while the
    /// sweep drops it: its substructures go with it.
    /// </summary>
    private static readonly (GedcomSpecVersion Target, string TypeId, string[] Becomes, string Row)[] RenamedParents =
    [
        (GedcomSpecVersion.Gedcom70, "g551-record-NOTE", ["record-SNOTE"], "record-note-70 renames it"),
        (GedcomSpecVersion.Gedcom70, "g551-ROMN", ["NAME-TRAN"], "romn-70 renames it"),
        (GedcomSpecVersion.Gedcom70, "g551-FONE", ["NAME-TRAN"], "fone-70 renames it"),
        (GedcomSpecVersion.Gedcom70, "g551-PLAC-ROMN", ["PLAC-TRAN"], "plac-romn-70 renames it"),
        (GedcomSpecVersion.Gedcom70, "g551-PLAC-FONE", ["PLAC-TRAN"], "plac-fone-70 renames it"),
        (GedcomSpecVersion.Gedcom70, "g551-AFN", ["EXID"], "afn-70 makes it an EXID"),
        (GedcomSpecVersion.Gedcom70, "g551-RFN", ["EXID"], "rfn-70 makes it an EXID"),
        (GedcomSpecVersion.Gedcom70, "g551-RIN", ["EXID"], "rin-70 makes it an EXID"),
        (GedcomSpecVersion.Gedcom70, "g551-CHAR", [], "head-char-70 removes it with its VERS (UTF-8 is implied)"),
        (GedcomSpecVersion.Gedcom70, "g551-GEDC-FORM", [], "gedc-form-70 removes LINEAGE-LINKED; another form is swept"),
        (GedcomSpecVersion.Gedcom551, "record-SNOTE", ["g551-record-NOTE"], "record-snote-551 renames it"),
        (GedcomSpecVersion.Gedcom551, "SNOTE", ["NOTE"], "snote-pointer-551 renames it where 5.5.1 has a NOTE pointer"),
        (GedcomSpecVersion.Gedcom551, "NAME-TRAN", ["g551-ROMN", "g551-FONE"], "name-tran-551 makes it ROMN or FONE"),
        (GedcomSpecVersion.Gedcom551, "PLAC-TRAN", ["g551-PLAC-ROMN", "g551-PLAC-FONE"], "plac-tran-551 makes it ROMN or FONE"),
        (GedcomSpecVersion.Gedcom551, "EXID", ["g551-AFN", "g551-RFN", "g551-RIN"], "exid-551 makes it AFN, RFN or RIN by TYPE, else _EXID"),
        (GedcomSpecVersion.Gedcom551, "UID", [], "uid-551 keeps it whole as _UID"),
        (GedcomSpecVersion.Gedcom551, "SDATE", [], "date-551 rewrites its value; the sweep drops it (spec 6.6)"),
        (GedcomSpecVersion.Gedcom551, "NO-DATE", [], "date-551 rewrites its value; it goes with NO, a plain drop"),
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
                    var targetParents = TargetParents(parentTypeId, target);
                    if (targetParents is not { Length: > 0 })
                    {
                        // A parent the target lacks that no row renames goes with its substructures (the parent itself is
                        // checked as a child of its own parent). A parent with a row must be listed in RenamedParents.
                        if (targetParents is null && HasRow(parentTypeId, target))
                        {
                            missing.Add(target + " parent " + parentTypeId + " has a row: list what it becomes in RenamedParents");
                        }

                        continue;
                    }

                    foreach (var rule in map.Rules)
                    {
                        if (rule.Versions != source
                            || !rule.AppliesTo(source, parentTypeId)
                            || targetParents.All(targetParent => MappingRegistry.Covers(targetParent, rule.Tag, targetVersions, out _))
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
    public void EveryRenamedParentIsRenamedByItsRow()
    {
        foreach (var (target, typeId, becomes, row) in RenamedParents)
        {
            Assert.False(string.IsNullOrWhiteSpace(row), typeId);
            Assert.True(HasRow(typeId, target), target + " " + typeId + " has no row.");
            Assert.False(ExistsIn(typeId, Versions(target)), target + " " + typeId + " exists in the target; it needs no entry.");
            Assert.All(becomes, renamed => Assert.True(ExistsIn(renamed, Versions(target)), renamed));
        }
    }

    // The type ids a parent's substructures are checked under in the target: its own when the target has it, what its
    // row renames it to when listed, or null when it is dropped (or, with a row, unlisted).
    private static string[]? TargetParents(string parentTypeId, GedcomSpecVersion target)
    {
        if (ExistsIn(parentTypeId, Versions(target)))
        {
            return [parentTypeId];
        }

        foreach (var (entryTarget, typeId, becomes, _) in RenamedParents)
        {
            if (entryTarget == target && typeId == parentTypeId)
            {
                return becomes;
            }
        }

        return null;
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
        || PositionRows.Any(entry => entry.Target == target && entry.TypeId == typeId && entry.Under == parentTypeId);

    // Whether a rule of the versions has the type id.
    private static bool ExistsIn(string typeId, GedcomVersions versions) =>
        typeId.Length == 0 || MappingRegistry.Maps.SelectMany(map => map.Rules).Any(rule => rule.TypeId == typeId && (rule.Versions & versions) != 0);

    private static bool HasRow(string typeId, GedcomSpecVersion target) =>
        ConversionTable.Rows.Any(row => row.Target == target && row.SourceTypeIds.Contains(typeId, StringComparer.Ordinal));
}
