using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>
/// A model element that holds an address and its contact details: in the 7.0 grammar <c>ADDR</c> is always followed by
/// <c>PHON</c>, <c>EMAIL</c>, <c>FAX</c> and <c>WWW</c>, so the owners share one set of rules
/// (<see cref="CommonMaps.AddAddressAndContact{T}"/>).
/// </summary>
internal interface IContactOwner
{
    /// <summary>Gets or sets the address (<c>ADDR</c>).</summary>
    Address? Address { get; set; }

    /// <summary>Gets or sets the phones, emails, faxes and web pages, created on the first one.</summary>
    Contact? Contact { get; set; }
}

/// <summary>The substructures of a date while it is read, before the immutable <see cref="GedcomDate"/> is built.</summary>
internal sealed class DateParts
{
    /// <summary>Gets or sets the <c>TIME</c> payload.</summary>
    public string? Time { get; set; }

    /// <summary>Gets or sets the 7.0 <c>PHRASE</c> payload.</summary>
    public string? Phrase { get; set; }
}

/// <summary>
/// The maps of the structures many parents share: addresses and contacts, identifiers, and the change and creation
/// dates with their exact dates.
/// </summary>
internal static class CommonMaps
{
    /// <summary>The children of <c>ADDR</c>: the address lines and parts, all single leaves.</summary>
    internal static readonly StructureMap<Address> AddressMap = new StructureMap<Address>("ADDR")
        .Add("ADR1", "ADR1", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope, []))
            {
                address.Line1 = child.Value;
            }
        }, single: true)
        .Add("ADR2", "ADR2", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope, []))
            {
                address.Line2 = child.Value;
            }
        }, single: true)
        .Add("ADR3", "ADR3", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope, []))
            {
                address.Line3 = child.Value;
            }
        }, single: true)
        .Add("CITY", "CITY", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope, []))
            {
                address.City = child.Value;
            }
        }, single: true)
        .Add("STAE", "STAE", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope, []))
            {
                address.State = child.Value;
            }
        }, single: true)
        .Add("POST", "POST", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope, []))
            {
                address.PostalCode = child.Value;
            }
        }, single: true)
        .Add("CTRY", "CTRY", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope, []))
            {
                address.Country = child.Value;
            }
        }, single: true);

    /// <summary>
    /// The children of every identifier: <c>REFN.TYPE</c> and the 7.0 <c>EXID.TYPE</c>. <c>UID</c>, <c>RIN</c>,
    /// <c>AFN</c> and <c>RFN</c> have none, so any child they have is an extension of the identifier.
    /// </summary>
    internal static readonly StructureMap<Identifier> IdentifierMap = new StructureMap<Identifier>("REFN", "UID", "EXID", "g551-RIN", "g551-AFN", "g551-RFN")
        .Add("TYPE", "TYPE", GedcomVersions.Both, MapIdentifierType, single: true, under: ["REFN"])
        .Add("TYPE", "EXID-TYPE", GedcomVersions.V70, MapIdentifierType, single: true, under: ["EXID"]);

    /// <summary>The children of <c>CHAN</c>: its exact <c>DATE</c>. <c>NOTE</c> and <c>SNOTE</c> arrive with the note maps.</summary>
    internal static readonly StructureMap<ChangeDate> ChangeDateMap = new StructureMap<ChangeDate>("CHAN")
        .Add("DATE", "DATE-exact", GedcomVersions.Both, static (change, child, scope) => change.Date = MapDate(child, change, scope), single: true);

    /// <summary>The children of the 7.0 <c>CREA</c>: its exact <c>DATE</c>.</summary>
    internal static readonly StructureMap<CreationDate> CreationDateMap = new StructureMap<CreationDate>("CREA")
        .Add("DATE", "DATE-exact", GedcomVersions.V70, static (creation, child, scope) => creation.Date = MapDate(child, creation, scope), single: true);

    /// <summary>
    /// The substructures a date value may carry, read through <see cref="MapContext.Scalar{TParts}"/>. Serves
    /// <c>DATE-exact</c> (<c>TIME</c> only); the header and event dates add their type ids and the 7.0 <c>PHRASE</c>.
    /// </summary>
    internal static readonly StructureMap<DateParts> DatePartsMap = new StructureMap<DateParts>("DATE-exact")
        .Add("TIME", "TIME", GedcomVersions.Both, static (parts, child, _) => parts.Time = child.Value ?? "", single: true);

    /// <summary>
    /// Adds the rules for <c>ADDR</c> (single) and the repeatable <c>PHON</c>, <c>EMAIL</c>, <c>FAX</c> and <c>WWW</c>
    /// leaves, which fill <see cref="IContactOwner.Contact"/>, created on the first one, to <paramref name="map"/>.
    /// </summary>
    /// <param name="map">The owner's map.</param>
    /// <param name="under">The owner type ids the rules apply under, or null for every id the map serves.</param>
    /// <returns><paramref name="map"/>.</returns>
    internal static StructureMap<T> AddAddressAndContact<T>(this StructureMap<T> map, string[]? under = null)
        where T : GedcomElement, IContactOwner =>
        map.Add("ADDR", "ADDR", GedcomVersions.Both, ContactRules<T>.MapAddress, single: true, under: under)
            .Add("PHON", "PHON", GedcomVersions.Both, ContactRules<T>.MapPhone, under: under)
            .Add("EMAIL", "EMAIL", GedcomVersions.Both, ContactRules<T>.MapEmail, under: under)
            .Add("FAX", "FAX", GedcomVersions.Both, ContactRules<T>.MapFax, under: under)
            .Add("WWW", "WWW", GedcomVersions.Both, ContactRules<T>.MapWebPage, under: under);

    /// <summary>
    /// Reads a date structure as a <see cref="GedcomDate"/> with its <c>TIME</c> (and <c>PHRASE</c> where the version
    /// and type id allow it). A date with any other substructure is kept whole as an extension of
    /// <paramref name="owner"/> with <see cref="Diagnostics.GedcomDiagnosticCode.UnexpectedSubstructure"/>, and null is
    /// returned (Ruling 3). The rule's type id must be one <see cref="DatePartsMap"/> serves.
    /// </summary>
    internal static GedcomDate? MapDate(GedcomStructure date, GedcomElement owner, MapScope scope)
    {
        if (date.Children.Count == 0)
        {
            scope.Context.Leaf(date, owner, scope, []);
            return new GedcomDate(date.Value ?? "");
        }

        var parts = new DateParts();
        if (!scope.Context.Scalar(date, owner, scope, DatePartsMap, parts))
        {
            return null;
        }

        return new GedcomDate(date.Value ?? "")
        {
            Time = parts.Time is { } time ? new GedcomTime(time) : null,
            Phrase = parts.Phrase,
        };
    }

    private static void MapIdentifierType(Identifier identifier, GedcomStructure child, MapScope scope)
    {
        if (scope.Context.Leaf(child, identifier, scope, []))
        {
            identifier.Type = child.Value;
        }
    }

    // Generic so that each owner type gets its own cached static delegates, with no casts and no closures.
    private static class ContactRules<T>
        where T : GedcomElement, IContactOwner
    {
        internal static readonly ChildMapper<T> MapAddress = static (owner, child, scope) =>
            owner.Address = scope.Context.Element(child, scope, new Address { Text = child.Value }, AddressMap);

        internal static readonly ChildMapper<T> MapPhone = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope, []))
            {
                (owner.Contact ??= new Contact()).Phones.Add(child.Value ?? "");
            }
        };

        internal static readonly ChildMapper<T> MapEmail = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope, []))
            {
                (owner.Contact ??= new Contact()).Emails.Add(child.Value ?? "");
            }
        };

        internal static readonly ChildMapper<T> MapFax = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope, []))
            {
                (owner.Contact ??= new Contact()).Faxes.Add(child.Value ?? "");
            }
        };

        internal static readonly ChildMapper<T> MapWebPage = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope, []))
            {
                (owner.Contact ??= new Contact()).WebPages.Add(child.Value ?? "");
            }
        };
    }
}
