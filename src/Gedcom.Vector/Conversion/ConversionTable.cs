using System.Diagnostics.CodeAnalysis;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Conversion;

/// <summary>Converts one structure; see <see cref="ConversionScope"/> for what it may change.</summary>
/// <param name="scope">The structure's place in the document and the conversion's tools.</param>
/// <param name="node">
/// The structure, a source-version structure whose substructures are already converted (or not yet, for a row that runs
/// <see cref="ConversionRow.BeforeChildren"/>).
/// </param>
internal delegate void ConversionRowAction(ConversionScope scope, GedcomStructure node);

/// <summary>
/// One row of the conversion table: what converting a structure of one of its source types to one target version does.
/// </summary>
/// <param name="Id">The row's id; its worked example in the tests carries the same id.</param>
/// <param name="SourceTypeIds">The structure type ids in the source version, as <c>MappingRegistry.Covers</c> gives them.</param>
/// <param name="Target">The version converted to.</param>
/// <param name="Apply">The conversion.</param>
/// <param name="BeforeChildren">
/// Whether the row runs before the structure's substructures are visited rather than after (the default). A row that
/// drops its structure runs first, so no entry is reported for a substructure that goes with it; when such a row
/// removes the structure, its substructures are not visited and its after-children row does not run.
/// </param>
internal sealed record ConversionRow(string Id, IReadOnlyList<string> SourceTypeIds, GedcomSpecVersion Target, ConversionRowAction Apply, bool BeforeChildren = false)
{
    /// <summary>Creates a row for one source type id.</summary>
    public ConversionRow(string id, string sourceTypeId, GedcomSpecVersion target, ConversionRowAction apply, bool beforeChildren = false)
        : this(id, [sourceTypeId], target, apply, beforeChildren)
    {
    }
}

/// <summary>
/// The conversion rows, looked up by source structure type id and target version. A structure with no row is copied
/// unchanged; the <see cref="LossSweep"/> then removes what the target version cannot hold.
/// </summary>
internal static class ConversionTable
{
    private const string Gedcom70Version = "7.0";
    private const string Gedcom551Version = "5.5.1";

    private static readonly ConversionRow[] AllRows =
    [
        new("header-version-70", "GEDC-VERS", GedcomSpecVersion.Gedcom70, static (_, node) => SetHeaderVersion(node, GedcomSpecVersion.Gedcom70)),
        new("header-version-551", "GEDC-VERS", GedcomSpecVersion.Gedcom551, static (_, node) => SetHeaderVersion(node, GedcomSpecVersion.Gedcom551)),
        new("head-char-70", "g551-CHAR", GedcomSpecVersion.Gedcom70, HeaderRows.RemoveCharacterSet),
        new("gedc-form-70", "g551-GEDC-FORM", GedcomSpecVersion.Gedcom70, HeaderRows.RemoveLineageLinkedForm),
        new("gedc-form-551", "GEDC", GedcomSpecVersion.Gedcom551, HeaderRows.AddLineageLinkedForm),

        // Before the header's substructures, since subm-missing-551 holds its after-children slot. The walk then meets
        // the added CHAR, which the 7.0 rules do not know, and leaves it as written.
        new("head-char-551", "HEAD", GedcomSpecVersion.Gedcom551, HeaderRows.AddCharacterSet, beforeChildren: true),
        new("head-lang-70", "HEAD-LANG", GedcomSpecVersion.Gedcom70, HeaderRows.ConvertLanguage),
        new("head-lang-551", "HEAD-LANG", GedcomSpecVersion.Gedcom551, HeaderRows.ConvertLanguage),
        new("subm-lang-70", "SUBM-LANG", GedcomSpecVersion.Gedcom70, HeaderRows.ConvertLanguage),
        new("subm-lang-551", "SUBM-LANG", GedcomSpecVersion.Gedcom551, HeaderRows.ConvertLanguage),
        new("subm-missing-551", "HEAD", GedcomSpecVersion.Gedcom551, HeaderRows.EnsureSubmitter),
        new("afn-70", "g551-AFN", GedcomSpecVersion.Gedcom70, IdentifierRows.AfnToExid),
        new("rfn-70", "g551-RFN", GedcomSpecVersion.Gedcom70, IdentifierRows.RfnToExid),
        new("rin-70", "g551-RIN", GedcomSpecVersion.Gedcom70, IdentifierRows.RinToExid),
        new("exid-551", "EXID", GedcomSpecVersion.Gedcom551, IdentifierRows.ExidTo551),
        new("uid-551", "UID", GedcomSpecVersion.Gedcom551, IdentifierRows.UidTo551),
        new("record-note-70", "g551-record-NOTE", GedcomSpecVersion.Gedcom70, NoteSourceMediaRows.RenameNote),
        new("record-snote-551", "record-SNOTE", GedcomSpecVersion.Gedcom551, NoteSourceMediaRows.RenameNote),
        new("note-pointer-70", "NOTE", GedcomSpecVersion.Gedcom70, NoteSourceMediaRows.NotePointerToShared),
        new("snote-pointer-551", "SNOTE", GedcomSpecVersion.Gedcom551, NoteSourceMediaRows.SharedPointerToNote),
        new("inline-note-551", "NOTE", GedcomSpecVersion.Gedcom551, NoteSourceMediaRows.InlineNoteToRecord),
        new("inline-sour-70", "SOUR", GedcomSpecVersion.Gedcom70, NoteSourceMediaRows.InlineSourceToRecord),
        new("embedded-obje-70", "OBJE", GedcomSpecVersion.Gedcom70, NoteSourceMediaRows.EmbeddedMediaToRecord),
        new("rela-70", "g551-RELA", GedcomSpecVersion.Gedcom70, AssociationVariantRows.RelaToRole),
        new("role-551", "ROLE", GedcomSpecVersion.Gedcom551, AssociationVariantRows.RoleToRela),
        new("romn-70", "g551-ROMN", GedcomSpecVersion.Gedcom70, AssociationVariantRows.RomnToTran),
        new("fone-70", "g551-FONE", GedcomSpecVersion.Gedcom70, AssociationVariantRows.FoneToTran),
        new("plac-romn-70", "g551-PLAC-ROMN", GedcomSpecVersion.Gedcom70, AssociationVariantRows.RomnToTran),
        new("plac-fone-70", "g551-PLAC-FONE", GedcomSpecVersion.Gedcom70, AssociationVariantRows.FoneToTran),
        new("name-tran-551", "NAME-TRAN", GedcomSpecVersion.Gedcom551, AssociationVariantRows.TranTo551),
        new("plac-tran-551", "PLAC-TRAN", GedcomSpecVersion.Gedcom551, AssociationVariantRows.TranTo551),
        new("name-type-70", "NAME-TYPE", GedcomSpecVersion.Gedcom70, EnumRows.NameTypeTo70),
        new("name-type-551", "NAME-TYPE", GedcomSpecVersion.Gedcom551, EnumRows.NameTypeTo551),
        new("pedi-70", "PEDI", GedcomSpecVersion.Gedcom70, EnumRows.PedigreeTo70),
        new("pedi-551", "PEDI", GedcomSpecVersion.Gedcom551, EnumRows.PedigreeTo551),
        new("medi-70", "MEDI", GedcomSpecVersion.Gedcom70, EnumRows.MediumTo70),
        new("medi-551", "MEDI", GedcomSpecVersion.Gedcom551, EnumRows.MediumTo551),
        new("form-type-70", "g551-FORM-TYPE", GedcomSpecVersion.Gedcom70, EnumRows.FormTypeTo70),

        // A FILE.TRAN, which only 7.0 defines, in a 5.5.1 file.
        new("file-70", ["FILE", "FILE-TRAN"], GedcomSpecVersion.Gedcom70, NoteSourceMediaRows.FileTo70),
        new("file-551", "FILE", GedcomSpecVersion.Gedcom551, NoteSourceMediaRows.FileTo551),
        new("form-70", "FORM", GedcomSpecVersion.Gedcom70, EnumRows.FormTo70),
        new("form-551", "FORM", GedcomSpecVersion.Gedcom551, EnumRows.FormTo551),
        new("sex-70", "SEX", GedcomSpecVersion.Gedcom70, EnumRows.SexTo70),
        new("quay-70", "QUAY", GedcomSpecVersion.Gedcom70, EnumRows.QualityTo70),
        new("count-70", ["INDI-NCHI", "FAM-NCHI", "NMR"], GedcomSpecVersion.Gedcom70, EnumRows.CountTo70),
        new("famc-stat-70", "FAMC-STAT", GedcomSpecVersion.Gedcom70, EnumRows.LinkStatusTo70),
        new("famc-stat-551", "FAMC-STAT", GedcomSpecVersion.Gedcom551, EnumRows.LinkStatusTo551),
        new("adop-70", "FAMC-ADOP", GedcomSpecVersion.Gedcom70, EnumRows.AdopterTo70),
        new("ord-stat-70", "ord-STAT", GedcomSpecVersion.Gedcom70, EnumRows.OrdinanceStatusTo70),
        new("ord-stat-551", "ord-STAT", GedcomSpecVersion.Gedcom551, EnumRows.OrdinanceStatusTo551),
        new("resn-70", "RESN", GedcomSpecVersion.Gedcom70, EnumRows.RestrictionTo70),
        new("resn-551", "RESN", GedcomSpecVersion.Gedcom551, EnumRows.RestrictionTo551),
        new("sour-even-70", "SOUR-EVEN", GedcomSpecVersion.Gedcom70, EnumRows.CitedEventTo70),
        new("data-even-70", "DATA-EVEN", GedcomSpecVersion.Gedcom70, EnumRows.RecordedEventsTo70),
        new("even-role-70", "ROLE", GedcomSpecVersion.Gedcom70, EnumRows.EventRoleTo70),
        new("event-text-70", EventTextRows.TypeIds(), GedcomSpecVersion.Gedcom70, EventTextRows.TextToNote),
        new("type-required-70", RequiredTypeRows.TypeIds(), GedcomSpecVersion.Gedcom70, RequiredTypeRows.AddType),
        new("date-70", DateRows.DateTypeIds(), GedcomSpecVersion.Gedcom70, DateRows.DateTo70),
        new("date-551", DateRows.DateTypeIds(), GedcomSpecVersion.Gedcom551, DateRows.DateTo551),
        new("time-70", DateRows.TimeTypeIds(), GedcomSpecVersion.Gedcom70, DateRows.TimeToTarget),
        new("time-551", DateRows.TimeTypeIds(), GedcomSpecVersion.Gedcom551, DateRows.TimeToTarget),
        new("age-70", DateRows.AgeTypeIds(), GedcomSpecVersion.Gedcom70, DateRows.AgeTo70),
        new("age-551", DateRows.AgeTypeIds(), GedcomSpecVersion.Gedcom551, DateRows.AgeTo551),
        new("spouse-age-551", ["HUSB", "WIFE"], GedcomSpecVersion.Gedcom551, DateRows.SpouseAgeTo551, BeforeChildren: true),
        new("void-pointer-551", NoteSourceMediaRows.VoidPointerTypeIds(), GedcomSpecVersion.Gedcom551, NoteSourceMediaRows.DropVoidPointer, BeforeChildren: true),
    ];

    private static readonly Dictionary<(string SourceTypeId, GedcomSpecVersion Target, bool BeforeChildren), ConversionRow> ByKey = Index(AllRows);

    /// <summary>Gets every row, in declaration order.</summary>
    public static IReadOnlyList<ConversionRow> Rows => AllRows;

    /// <summary>
    /// Returns the row for a structure of type <paramref name="sourceTypeId"/> converted to <paramref name="target"/> that
    /// runs before its substructures (<paramref name="beforeChildren"/> true) or after them, if any.
    /// </summary>
    public static bool TryGetRow(string sourceTypeId, GedcomSpecVersion target, bool beforeChildren, [NotNullWhen(true)] out ConversionRow? row) =>
        ByKey.TryGetValue((sourceTypeId, target, beforeChildren), out row);

    // HEAD.GEDC.VERS names the target version. A value the writer would keep for that version (any 7.x for 7.0,
    // exactly 5.5.1 for 5.5.1) is left alone, so converting to the same version changes nothing. Not reported: naming
    // the target version is the conversion itself.
    private static void SetHeaderVersion(GedcomStructure node, GedcomSpecVersion target)
    {
        var value = node.Value;
        var keep = target == GedcomSpecVersion.Gedcom70
            ? value is not null && value.StartsWith("7.", StringComparison.Ordinal)
            : value == Gedcom551Version;
        if (!keep)
        {
            node.Value = target == GedcomSpecVersion.Gedcom70 ? Gedcom70Version : Gedcom551Version;
        }
    }

    private static Dictionary<(string SourceTypeId, GedcomSpecVersion Target, bool BeforeChildren), ConversionRow> Index(ConversionRow[] rows)
    {
        var byKey = new Dictionary<(string SourceTypeId, GedcomSpecVersion Target, bool BeforeChildren), ConversionRow>();
        foreach (var row in rows)
        {
            foreach (var typeId in row.SourceTypeIds)
            {
                if (!byKey.TryAdd((typeId, row.Target, row.BeforeChildren), row))
                {
                    throw new InvalidOperationException("Two conversion rows serve the type id '" + typeId + "' for one target version and walk order.");
                }
            }
        }

        return byKey;
    }
}
