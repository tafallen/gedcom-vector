using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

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
        .AddText("LANG", "LANG", GedcomVersions.V70, static variant => variant.Language, static (variant, value) => variant.Language = value, under: ["PLAC-TRAN"])
        .AddText("TYPE", "g551-FONE-TYPE", GedcomVersions.V551, static variant => variant.Method, static (variant, value) => variant.Method = value, under: ["g551-PLAC-FONE"])
        .AddText("TYPE", "g551-ROMN-TYPE", GedcomVersions.V551, static variant => variant.Method, static (variant, value) => variant.Method = value, under: ["g551-PLAC-ROMN"]);

    /// <summary>The children of <c>MAP</c>: <c>LATI</c> and <c>LONG</c>, both single leaves kept as written.</summary>
    internal static readonly StructureMap<PlaceCoordinates> CoordinatesMap = new StructureMap<PlaceCoordinates>("MAP")
        .AddText("LATI", "LATI", GedcomVersions.Both, static coordinates => coordinates.Latitude, static (coordinates, value) => coordinates.Latitude = value)
        .AddText("LONG", "LONG", GedcomVersions.Both, static coordinates => coordinates.Longitude, static (coordinates, value) => coordinates.Longitude = value);

    /// <summary>
    /// The children of <c>PLAC</c>: <c>FORM</c>, the 7.0 <c>LANG</c>, <c>TRAN</c> and <c>EXID</c>, the 5.5.1 <c>FONE</c>
    /// and <c>ROMN</c>, <c>MAP</c> and notes.
    /// </summary>
    internal static readonly StructureMap<Place> PlaceMap = new StructureMap<Place>("PLAC")
        .AddText("FORM", "PLAC-FORM", GedcomVersions.Both, static place => place.Form, static (place, value) => place.Form = value)
        .AddText("LANG", "LANG", GedcomVersions.V70, static place => place.Language, static (place, value) => place.Language = value)
        .Add("TRAN", "PLAC-TRAN", GedcomVersions.V70, static (place, child, scope) =>
            place.Translations.Add(scope.Context.Element(
                child, scope, new PlaceVariant { Kind = NameVariantKind.Translation, Name = child.Value }, PlaceVariantMap)),
            write: static (place, scope) => WriteVariants(place, scope, NameVariantKind.Translation))
        .Add("FONE", "g551-PLAC-FONE", GedcomVersions.V551, static (place, child, scope) =>
            place.Translations.Add(scope.Context.Element(
                child, scope, new PlaceVariant { Kind = NameVariantKind.Phonetic, Name = child.Value }, PlaceVariantMap)),
            write: static (place, scope) => WriteVariants(place, scope, NameVariantKind.Phonetic))
        .Add("ROMN", "g551-PLAC-ROMN", GedcomVersions.V551, static (place, child, scope) =>
            place.Translations.Add(scope.Context.Element(
                child, scope, new PlaceVariant { Kind = NameVariantKind.Romanised, Name = child.Value }, PlaceVariantMap)),
            write: static (place, scope) => WriteVariants(place, scope, NameVariantKind.Romanised))
        .Add("MAP", "MAP", GedcomVersions.Both, static (place, child, scope) =>
            place.Coordinates = scope.Context.Element(child, scope, new PlaceCoordinates(), CoordinatesMap), single: true, pointer: PointerShape.Empty,
            write: static (place, scope) => scope.Element(place.Coordinates, null, CoordinatesMap))
        .Add("EXID", "EXID", GedcomVersions.V70, static (place, child, scope) =>
            place.ExternalIds.Add(scope.Context.Element(
                child, scope, new Identifier { Kind = IdentifierKind.Exid, Value = child.Value }, CommonMaps.IdentifierMap)),
            write: static (place, scope) => scope.Elements(place.ExternalIdsOrNull, place, nameof(place.ExternalIds), CommonMaps.IdentifierMap, static identifier => identifier.Value))
        .AddNotes();

    // The place's variants share one list; each tag's rule writes the variants of its kind, in list order.
    private static void WriteVariants(Place place, WriteScope scope, NameVariantKind kind)
    {
        if (place.TranslationsOrNull is not { } variants)
        {
            return;
        }

        for (var i = 0; i < variants.Count; i++)
        {
            var variant = scope.Context.Entry(variants, i, place, nameof(place.Translations));
            if (variant.Kind == kind)
            {
                scope.ListElement(variants, i, variant.Name, PlaceVariantMap);
            }
        }
    }
}
