using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// Every <see cref="StructureMap"/> of the library, listed explicitly (no reflection or assembly scanning, so it is
/// AOT safe), indexed by the structure type ids each map serves. Each area task adds its maps to <see cref="AllMaps"/>.
/// </summary>
internal static class MappingRegistry
{
    private static readonly StructureMap[] AllMaps =
    [
        RecordMaps.DocumentMap,
        RecordMaps.SubmitterMap,
        RecordMaps.RepositoryMap,
        CommonMaps.AddressMap,
        CommonMaps.IdentifierMap,
        CommonMaps.ChangeDateMap,
        CommonMaps.CreationDateMap,
        CommonMaps.DatePartsMap,
        NoteCitationMediaMaps.NoteMap,
        NoteCitationMediaMaps.NoteTranslationMap,
        NoteCitationMediaMaps.CitationMap,
        NoteCitationMediaMaps.CitationDataMap,
        NoteCitationMediaMaps.SourceTextMap,
        NoteCitationMediaMaps.CitedEventMap,
        NoteCitationMediaMaps.PhrasePartsMap,
        NoteCitationMediaMaps.MediaLinkMap,
        NoteCitationMediaMaps.CropMap,
        NoteCitationMediaMaps.FileMap,
        NoteCitationMediaMaps.FileTranslationMap,
        NoteCitationMediaMaps.MediumPartsMap,
        HeaderMaps.HeaderMap,
        HeaderMaps.SourceMap,
        HeaderMaps.SourceDataMap,
        HeaderMaps.CorporationMap,
        HeaderMaps.FormatMap,
        HeaderMaps.FormMap,
        HeaderMaps.CharMap,
        HeaderMaps.PlaceMap,
        HeaderMaps.SchemaMap,
        HeaderMaps.SubmissionMap,
        IndividualMaps.IndividualMap,
        IndividualMaps.NameMap,
        IndividualMaps.NameVariantMap,
        IndividualMaps.ChildFamilyLinkMap,
        IndividualMaps.SpouseFamilyLinkMap,
        IndividualMaps.IndividualReferenceMap,
        IndividualMaps.AssociationMap,
        EventMaps.AdoptionFamilyMap,
        EventMaps.IndividualEventMap,
        EventMaps.IndividualAttributeMap,
        EventMaps.NonEventMap,
        PlaceMaps.PlaceMap,
        PlaceMaps.PlaceVariantMap,
        PlaceMaps.CoordinatesMap,
        FamilyMaps.FamilyMap,
        FamilyMaps.FamilyEventMap,
        FamilyMaps.FamilyAttributeMap,
        LdsMaps.OrdinanceMap,
        LdsMaps.InitiatoryMap,
        LdsMaps.OrdinanceStatusMap,
        SourceMaps.SourceRecordMap,
        SourceMaps.SourceDataMap,
        SourceMaps.DataEventMap,
        SourceMaps.CallNumberMap,
        SourceMaps.RepositoryCitationMap,
        SharedNoteMaps.SharedNoteMap,
        MultimediaMaps.MultimediaMap,
    ];

    private static readonly FrozenDictionary<string, StructureMap> ByTypeId = Index(AllMaps);

    /// <summary>Gets every registered map.</summary>
    internal static IReadOnlyList<StructureMap> Maps => AllMaps;

    /// <summary>Gets the map that serves <paramref name="typeId"/> (the document map serves <c>""</c>).</summary>
    internal static bool TryGetMap(string typeId, [NotNullWhen(true)] out StructureMap? map) => ByTypeId.TryGetValue(typeId, out map);

    /// <summary>
    /// Returns whether the mapping reads the children of a structure of type <paramref name="typeId"/> as elements, with
    /// <see cref="StructureMap{T}.MapChildren"/>, where <see cref="MapContext.MaxModelledLevel"/> applies: false for a
    /// scalar whose children are parts of its value (a <c>DATE</c> with its <c>TIME</c>), and for a type without a map.
    /// </summary>
    internal static bool MapsChildrenAsElements(string typeId) => TryGetMap(typeId, out var map) && !map.IsPartsMap;

    /// <summary>
    /// Returns whether a registered rule models the child <paramref name="tag"/> under a structure of type
    /// <paramref name="superstructureId"/> in <paramref name="version"/>, for the spec coverage tests.
    /// </summary>
    /// <param name="superstructureId">The parent's structure type id (<c>""</c> for a level-0 record).</param>
    /// <param name="tag">The child tag.</param>
    /// <param name="version">The one version to check.</param>
    /// <param name="rule">The covering rule, or null when the pair is not covered.</param>
    /// <returns>Whether a rule covers the pair.</returns>
    internal static bool Covers(string superstructureId, string tag, GedcomVersions version, [NotNullWhen(true)] out ChildRule? rule)
    {
        rule = TryGetMap(superstructureId, out var map) ? map.FindRule(tag, version, superstructureId) : null;
        return rule is not null;
    }

    private static FrozenDictionary<string, StructureMap> Index(StructureMap[] maps)
    {
        var byTypeId = new Dictionary<string, StructureMap>(StringComparer.Ordinal);
        foreach (var map in maps)
        {
            foreach (var typeId in map.ServedTypeIds)
            {
                if (!byTypeId.TryAdd(typeId, map))
                {
                    throw new InvalidOperationException("Two structure maps serve the type id '" + typeId + "'.");
                }
            }
        }

        return byTypeId.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
