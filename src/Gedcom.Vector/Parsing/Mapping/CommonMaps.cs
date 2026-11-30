using System.Globalization;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Parsing.Mapping;

/// <summary>The substructures of a date while it is read, before the immutable <see cref="GedcomDate"/> is built.</summary>
internal sealed class DateParts
{
    /// <summary>Gets or sets the <c>TIME</c> payload.</summary>
    public string? Time { get; set; }

    /// <summary>Gets or sets the <c>TIME</c> structure, so that a diagnostic points at its line.</summary>
    public GedcomStructure? TimeAt { get; set; }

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
            if (scope.Context.Leaf(child, address, scope))
            {
                address.Line1 = child.Value ?? "";
            }
        }, single: true)
        .Add("ADR2", "ADR2", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope))
            {
                address.Line2 = child.Value ?? "";
            }
        }, single: true)
        .Add("ADR3", "ADR3", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope))
            {
                address.Line3 = child.Value ?? "";
            }
        }, single: true)
        .Add("CITY", "CITY", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope))
            {
                address.City = child.Value ?? "";
            }
        }, single: true)
        .Add("STAE", "STAE", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope))
            {
                address.State = child.Value ?? "";
            }
        }, single: true)
        .Add("POST", "POST", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope))
            {
                address.PostalCode = child.Value ?? "";
            }
        }, single: true)
        .Add("CTRY", "CTRY", GedcomVersions.Both, static (address, child, scope) =>
        {
            if (scope.Context.Leaf(child, address, scope))
            {
                address.Country = child.Value ?? "";
            }
        }, single: true);

    /// <summary>
    /// The children of every identifier: <c>REFN.TYPE</c> and the 7.0 <c>EXID.TYPE</c>. <c>UID</c>, <c>RIN</c>,
    /// <c>AFN</c> and <c>RFN</c> have none, so any child they have is an extension of the identifier.
    /// </summary>
    internal static readonly StructureMap<Identifier> IdentifierMap = new StructureMap<Identifier>("REFN", "UID", "EXID", "g551-RIN", "g551-AFN", "g551-RFN")
        .Add("TYPE", "TYPE", GedcomVersions.Both, MapIdentifierType, single: true, under: ["REFN"])
        .Add("TYPE", "EXID-TYPE", GedcomVersions.V70, MapIdentifierType, single: true, under: ["EXID"]);

    /// <summary>The children of <c>CHAN</c>: its exact <c>DATE</c> and its notes.</summary>
    internal static readonly StructureMap<ChangeDate> ChangeDateMap = new StructureMap<ChangeDate>("CHAN")
        .Add("DATE", "DATE-exact", GedcomVersions.Both, static (change, child, scope) => change.Date = MapDate(child, change, scope), single: true)
        .AddNotes();

    /// <summary>The children of the 7.0 <c>CREA</c>: its exact <c>DATE</c>.</summary>
    internal static readonly StructureMap<CreationDate> CreationDateMap = new StructureMap<CreationDate>("CREA")
        .Add("DATE", "DATE-exact", GedcomVersions.V70, static (creation, child, scope) => creation.Date = MapDate(child, creation, scope), single: true);

    /// <summary>
    /// The substructures a date value may carry, read through <see cref="MapContext.Scalar{TParts}"/>. Serves
    /// <c>DATE-exact</c> (<c>TIME</c> in both versions) and <c>DATE</c> (the citation and event date: <c>TIME</c> and
    /// <c>PHRASE</c> in 7.0, none in 5.5.1), <c>SDATE</c> (the 7.0 sort date, the same) and <c>NO-DATE</c> (the 7.0
    /// period of a non-event: <c>PHRASE</c> only) and <c>DATA-EVEN-DATE</c> (the period of a source's recorded events:
    /// <c>PHRASE</c> in 7.0, none in 5.5.1); the header date adds its type id.
    /// </summary>
    internal static readonly StructureMap<DateParts> DatePartsMap = new StructureMap<DateParts>("DATE-exact", "DATE", "HEAD-DATE", "SDATE", "NO-DATE", "DATA-EVEN-DATE")
        .Add("TIME", "TIME", GedcomVersions.Both, MapTime, single: true, under: ["DATE-exact", "HEAD-DATE"])
        .Add("TIME", "TIME", GedcomVersions.V70, MapTime, single: true, under: ["DATE", "SDATE"])
        .Add("PHRASE", "PHRASE", GedcomVersions.V70, static (parts, child, _) => parts.Phrase = child.Value ?? "", single: true, under: ["DATE", "SDATE", "NO-DATE", "DATA-EVEN-DATE"]);

    /// <summary>
    /// Adds the rules for <c>ADDR</c> (single) and the repeatable <c>PHON</c>, <c>EMAIL</c>, <c>FAX</c> and <c>WWW</c>
    /// leaves, which fill <see cref="IContactOwner.Contact"/>, created on the first one, to <paramref name="map"/>.
    /// </summary>
    /// <param name="map">The owner's map.</param>
    /// <param name="under">The owner type ids the rules apply under, or null for every id the map serves.</param>
    /// <param name="versions">The versions whose tables give the owner these substructures.</param>
    /// <returns><paramref name="map"/>.</returns>
    internal static StructureMap<T> AddAddressAndContact<T>(this StructureMap<T> map, string[]? under = null, GedcomVersions versions = GedcomVersions.Both)
        where T : GedcomElement, IContactOwner =>
        map.Add("ADDR", "ADDR", versions, ContactRules<T>.MapAddress, single: true, under: under)
            .Add("PHON", "PHON", versions, ContactRules<T>.MapPhone, under: under)
            .Add("EMAIL", "EMAIL", versions, ContactRules<T>.MapEmail, under: under)
            .Add("FAX", "FAX", versions, ContactRules<T>.MapFax, under: under)
            .Add("WWW", "WWW", versions, ContactRules<T>.MapWebPage, under: under);

    /// <summary>
    /// Reads a date structure as a <see cref="GedcomDate"/> with its <c>TIME</c> (and <c>PHRASE</c> where the version
    /// and type id allow it). A date with any other substructure is kept whole as an extension of
    /// <paramref name="owner"/> with <see cref="Diagnostics.GedcomDiagnosticCode.UnexpectedSubstructure"/>, and null is
    /// returned (Ruling 3). The rule's type id must be one <see cref="DatePartsMap"/> serves.
    /// </summary>
    internal static GedcomDate? MapDate(GedcomStructure date, GedcomElement owner, MapScope scope)
    {
        if (!scope.Context.Scalar(date, owner, scope, DatePartsMap, out var parts))
        {
            return null;
        }

        var result = new GedcomDate(date.Value ?? "")
        {
            Time = parts?.Time is { } time ? new GedcomTime(time) : null,
            Phrase = parts?.Phrase,
        };

        ValueChecks.CheckDate(result, date, scope.TypeId, scope.Context);
        if (result.Time is { } checkedTime && parts?.TimeAt is { } timeAt)
        {
            scope.Context.PushPath(date.Tag);
            ValueChecks.CheckTime(checkedTime, timeAt, scope.Context);
            scope.Context.PopPath();
        }

        return result;
    }

    /// <summary>
    /// Reads the payload of <paramref name="child"/> as a non-negative integer (digits only). A payload that does not
    /// parse keeps the whole structure as an extension of <paramref name="owner"/> with
    /// <see cref="Diagnostics.GedcomDiagnosticCode.InvalidPayload"/> (Ruling 4), and one with substructures with
    /// <see cref="Diagnostics.GedcomDiagnosticCode.UnexpectedSubstructure"/>; both return null.
    /// </summary>
    internal static int? ReadInteger(GedcomStructure child, GedcomElement owner, MapScope scope)
    {
        if (!int.TryParse(child.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            scope.Context.KeepExtension(child, owner, scope.Index);
            scope.Context.Report(Diagnostics.GedcomDiagnosticCode.InvalidPayload, child);
            return null;
        }

        return scope.Context.Leaf(child, owner, scope) ? value : null;
    }

    private static void MapTime(DateParts parts, GedcomStructure child, MapScope scope)
    {
        parts.Time = child.Value ?? "";
        parts.TimeAt = child;
    }

    private static void MapIdentifierType(Identifier identifier, GedcomStructure child, MapScope scope)
    {
        if (scope.Context.Leaf(child, identifier, scope))
        {
            identifier.Type = child.Value ?? "";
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
            if (scope.Context.Leaf(child, owner, scope))
            {
                (owner.Contact ??= new Contact()).Phones.Add(child.Value ?? "");
            }
        };

        internal static readonly ChildMapper<T> MapEmail = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                (owner.Contact ??= new Contact()).Emails.Add(child.Value ?? "");
            }
        };

        internal static readonly ChildMapper<T> MapFax = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                (owner.Contact ??= new Contact()).Faxes.Add(child.Value ?? "");
            }
        };

        internal static readonly ChildMapper<T> MapWebPage = static (owner, child, scope) =>
        {
            if (scope.Context.Leaf(child, owner, scope))
            {
                (owner.Contact ??= new Contact()).WebPages.Add(child.Value ?? "");
            }
        };
    }
}
