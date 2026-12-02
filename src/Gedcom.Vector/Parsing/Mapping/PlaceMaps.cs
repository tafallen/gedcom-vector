using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// The maps of places (<c>PLAC</c>), their name variants (7.0 <c>TRAN</c>, 5.5.1 <c>FONE</c> and <c>ROMN</c>) and their
/// map coordinates (<c>MAP</c>). A place appears under every event and attribute (Task 12 adds the family ones).
/// </summary>
internal static class PlaceMaps
{
    // Maps are declared after the maps their rules' delegates name, so each field is set before a delegate reads it.

    /// <summary>
    /// The children of a place name variant: the 7.0 <c>PLAC-TRAN</c> (<c>LANG</c>) and the 5.5.1 <c>FONE</c> and
    /// <c>ROMN</c> (<c>TYPE</c>, the method).
    /// </summary>
    internal static readonly StructureMap<PlaceVariant> PlaceVariantMap = new StructureMap<PlaceVariant>("PLAC-TRAN", "g551-PLAC-FONE", "g551-PLAC-ROMN")
        .Add("LANG", "LANG", GedcomVersions.V70, static (variant, child, scope) =>
        {
            if (scope.Context.Leaf(child, variant, scope))
            {
                variant.Language = child.Value ?? "";
            }
        }, single: true, under: ["PLAC-TRAN"])
        .Add("TYPE", "g551-FONE-TYPE", GedcomVersions.V551, MapMethod, single: true, under: ["g551-PLAC-FONE"])
        .Add("TYPE", "g551-ROMN-TYPE", GedcomVersions.V551, MapMethod, single: true, under: ["g551-PLAC-ROMN"]);

    /// <summary>The children of <c>MAP</c>: <c>LATI</c> and <c>LONG</c>, both single leaves kept as written.</summary>
    internal static readonly StructureMap<PlaceCoordinates> CoordinatesMap = new StructureMap<PlaceCoordinates>("MAP")
        .Add("LATI", "LATI", GedcomVersions.Both, static (coordinates, child, scope) =>
        {
            if (scope.Context.Leaf(child, coordinates, scope))
            {
                coordinates.Latitude = child.Value ?? "";
            }
        }, single: true)
        .Add("LONG", "LONG", GedcomVersions.Both, static (coordinates, child, scope) =>
        {
            if (scope.Context.Leaf(child, coordinates, scope))
            {
                coordinates.Longitude = child.Value ?? "";
            }
        }, single: true);

    /// <summary>
    /// The children of <c>PLAC</c>: <c>FORM</c>, the 7.0 <c>LANG</c>, <c>TRAN</c> and <c>EXID</c>, the 5.5.1 <c>FONE</c>
    /// and <c>ROMN</c>, <c>MAP</c> and notes.
    /// </summary>
    internal static readonly StructureMap<Place> PlaceMap = new StructureMap<Place>("PLAC")
        .Add("FORM", "PLAC-FORM", GedcomVersions.Both, static (place, child, scope) =>
        {
            if (scope.Context.Leaf(child, place, scope))
            {
                place.Form = child.Value ?? "";
            }
        }, single: true)
        .Add("LANG", "LANG", GedcomVersions.V70, static (place, child, scope) =>
        {
            if (scope.Context.Leaf(child, place, scope))
            {
                place.Language = child.Value ?? "";
            }
        }, single: true)
        .Add("TRAN", "PLAC-TRAN", GedcomVersions.V70, static (place, child, scope) =>
            place.Translations.Add(scope.Context.Element(
                child, scope, new PlaceVariant { Kind = NameVariantKind.Translation, Name = child.Value }, PlaceVariantMap)))
        .Add("FONE", "g551-PLAC-FONE", GedcomVersions.V551, static (place, child, scope) =>
            place.Translations.Add(scope.Context.Element(
                child, scope, new PlaceVariant { Kind = NameVariantKind.Phonetic, Name = child.Value }, PlaceVariantMap)))
        .Add("ROMN", "g551-PLAC-ROMN", GedcomVersions.V551, static (place, child, scope) =>
            place.Translations.Add(scope.Context.Element(
                child, scope, new PlaceVariant { Kind = NameVariantKind.Romanised, Name = child.Value }, PlaceVariantMap)))
        .Add("MAP", "MAP", GedcomVersions.Both, static (place, child, scope) =>
            place.Coordinates = scope.Context.Element(child, scope, new PlaceCoordinates(), CoordinatesMap), single: true, pointer: PointerShape.Empty)
        .Add("EXID", "EXID", GedcomVersions.V70, static (place, child, scope) =>
            place.ExternalIds.Add(scope.Context.Element(
                child, scope, new Identifier { Kind = IdentifierKind.Exid, Value = child.Value }, CommonMaps.IdentifierMap)))
        .AddNotes();

    private static void MapMethod(PlaceVariant variant, GedcomStructure child, MapScope scope)
    {
        if (scope.Context.Leaf(child, variant, scope))
        {
            variant.Method = child.Value ?? "";
        }
    }
}
