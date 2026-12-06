using System.Globalization;
using Gedcom.Vector.Model;
using Gedcom.Vector.Writing;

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
        .AddText("ADR1", "ADR1", GedcomVersions.Both, static a => a.Line1, static (a, v) => a.Line1 = v)
        .AddText("ADR2", "ADR2", GedcomVersions.Both, static a => a.Line2, static (a, v) => a.Line2 = v)
        .AddText("ADR3", "ADR3", GedcomVersions.Both, static a => a.Line3, static (a, v) => a.Line3 = v)
        .AddText("CITY", "CITY", GedcomVersions.Both, static a => a.City, static (a, v) => a.City = v)
        .AddText("STAE", "STAE", GedcomVersions.Both, static a => a.State, static (a, v) => a.State = v)
        .AddText("POST", "POST", GedcomVersions.Both, static a => a.PostalCode, static (a, v) => a.PostalCode = v)
        .AddText("CTRY", "CTRY", GedcomVersions.Both, static a => a.Country, static (a, v) => a.Country = v);

    /// <summary>
    /// The children of every identifier: <c>REFN.TYPE</c> and the 7.0 <c>EXID.TYPE</c>. <c>UID</c>, <c>RIN</c>,
    /// <c>AFN</c> and <c>RFN</c> have none, so any child they have is an extension of the identifier.
    /// </summary>
    internal static readonly StructureMap<Identifier> IdentifierMap = new StructureMap<Identifier>("REFN", "UID", "EXID", "g551-RIN", "g551-AFN", "g551-RFN")
        .AddText("TYPE", "TYPE", GedcomVersions.Both, static i => i.Type, static (i, v) => i.Type = v, under: ["REFN"])
        .AddText("TYPE", "EXID-TYPE", GedcomVersions.V70, static i => i.Type, static (i, v) => i.Type = v, under: ["EXID"]);

    /// <summary>The children of <c>CHAN</c>: its exact <c>DATE</c> and its notes.</summary>
    internal static readonly StructureMap<ChangeDate> ChangeDateMap = new StructureMap<ChangeDate>("CHAN")
        .Add("DATE", "DATE-exact", GedcomVersions.Both, static (change, child, scope) => change.Date = MapDate(child, change, scope), single: true,
            write: static (change, scope) => WriteDate(scope, change.Date, GedcomVersions.Both, 0))
        .AddNotes();

    /// <summary>The children of the 7.0 <c>CREA</c>: its exact <c>DATE</c>.</summary>
    internal static readonly StructureMap<CreationDate> CreationDateMap = new StructureMap<CreationDate>("CREA")
        .Add("DATE", "DATE-exact", GedcomVersions.V70, static (creation, child, scope) => creation.Date = MapDate(child, creation, scope), single: true,
            write: static (creation, scope) => WriteDate(scope, creation.Date, GedcomVersions.Both, 0));

    /// <summary>
    /// The substructures a date value may carry, read through <see cref="MapContext.Scalar{TParts}"/>. Serves
    /// <c>DATE-exact</c> (<c>TIME</c> in both versions) and <c>DATE</c> (the citation and event date: <c>TIME</c> and
    /// <c>PHRASE</c> in 7.0, none in 5.5.1), <c>SDATE</c> (the 7.0 sort date, the same) and <c>NO-DATE</c> (the 7.0
    /// period of a non-event: <c>PHRASE</c> only) and <c>DATA-EVEN-DATE</c> (the period of a source's recorded events:
    /// <c>PHRASE</c> in 7.0, none in 5.5.1); the header date adds its type id.
    /// </summary>
    internal static readonly StructureMap<DateParts> DatePartsMap = new StructureMap<DateParts>("DATE-exact", "DATE", "HEAD-DATE", "SDATE", "NO-DATE", "DATA-EVEN-DATE")
        .AddPart("TIME", "TIME", GedcomVersions.Both, MapTime, single: true, under: ["DATE-exact", "HEAD-DATE"])
        .AddPart("TIME", "TIME", GedcomVersions.V70, MapTime, single: true, under: ["DATE", "SDATE"])
        .AddPart("PHRASE", "PHRASE", GedcomVersions.V70, static (parts, child, _) => parts.Phrase = child.Value ?? "", single: true, under: ["DATE", "SDATE", "NO-DATE", "DATA-EVEN-DATE"]);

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
        map.Add("ADDR", "ADDR", versions, ContactRules<T>.MapAddress, single: true, under: under, write: ContactRules<T>.WriteAddress)
            .Add("PHON", "PHON", versions, ContactRules<T>.MapPhone, under: under, write: ContactRules<T>.WritePhones)
            .Add("EMAIL", "EMAIL", versions, ContactRules<T>.MapEmail, under: under, write: ContactRules<T>.WriteEmails)
            .Add("FAX", "FAX", versions, ContactRules<T>.MapFax, under: under, write: ContactRules<T>.WriteFaxes)
            .Add("WWW", "WWW", versions, ContactRules<T>.MapWebPage, under: under, write: ContactRules<T>.WriteWebPages);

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

        scope.Context.ParseDate(result);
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

    /// <summary>
    /// Writes <paramref name="date"/> as the rule's line: its <see cref="GedcomDate.Raw"/> text, then its <c>TIME</c> and
    /// <c>PHRASE</c> leaves in <see cref="DatePartsMap"/> order. A leaf the date type or version cannot hold is not
    /// written and raises <see cref="Diagnostics.GedcomDiagnosticCode.NotWrittenInVersion"/> (Ruling 5). A null date writes nothing.
    /// </summary>
    /// <param name="scope">The date rule's scope.</param>
    /// <param name="date">The date, or null.</param>
    /// <param name="timeIn">The versions whose tables give this date type a <c>TIME</c> (see <see cref="DatePartsMap"/>).</param>
    /// <param name="phraseIn">The versions whose tables give this date type a <c>PHRASE</c>.</param>
    internal static void WriteDate(WriteScope scope, GedcomDate? date, GedcomVersions timeIn, GedcomVersions phraseIn)
    {
        if (date is null)
        {
            return;
        }

        var line = scope.Line(date.Raw);
        if (!line.IsWritten)
        {
            return;
        }

        WriteDateLeaves(scope, line, date, timeIn, phraseIn);
    }

    /// <summary>
    /// Writes the <c>TIME</c> and <c>PHRASE</c> leaves of <paramref name="date"/> under its written <paramref name="line"/>,
    /// in <see cref="DatePartsMap"/> order; a leaf the date type or version cannot hold is reported instead (Ruling 5).
    /// </summary>
    internal static void WriteDateLeaves(WriteScope scope, LineScope line, GedcomDate date, GedcomVersions timeIn, GedcomVersions phraseIn)
    {
        var version = scope.Context.Versions;
        if (date.Time is { } time)
        {
            if ((timeIn & version) != 0)
            {
                line.Leaf("TIME", time.Raw);
            }
            else
            {
                line.NotWritten("TIME");
            }
        }

        if (date.Phrase is { } phrase)
        {
            if ((phraseIn & version) != 0)
            {
                line.Leaf("PHRASE", phrase);
            }
            else
            {
                line.NotWritten("PHRASE");
            }
        }
    }

    /// <summary>
    /// Writes a scalar that may carry a 7.0 <c>PHRASE</c> (<c>NAME.TYPE</c>, <c>PEDI</c>, <c>ROLE</c>, <c>AGE</c> and the
    /// like): the line with <paramref name="raw"/>, then the phrase as a leaf. In 5.5.1 a phrase is not written and raises
    /// <see cref="Diagnostics.GedcomDiagnosticCode.NotWrittenInVersion"/> at <c>PHRASE</c> (Ruling 5). A null
    /// <paramref name="raw"/> writes nothing, phrase included: a phrase without its value has no form, so it raises
    /// <see cref="Diagnostics.GedcomDiagnosticCode.ContentNotWritable"/> with <paramref name="phraseMember"/>, the phrase's
    /// model property name (<c>Type.Property</c>).
    /// </summary>
    internal static void WritePhrased(WriteScope scope, string? raw, string? phrase, string phraseMember)
    {
        if (raw is null)
        {
            if (phrase is not null)
            {
                scope.NotWritable(phraseMember);
            }

            return;
        }

        var line = scope.Line(raw);
        WritePhrase(scope, line, phrase);
    }

    /// <summary>Writes <paramref name="phrase"/> as the <c>PHRASE</c> leaf of <paramref name="line"/> in 7.0, or reports it in 5.5.1; nothing when it is null.</summary>
    internal static void WritePhrase(WriteScope scope, LineScope line, string? phrase)
    {
        if (phrase is null)
        {
            return;
        }

        if (scope.Context.Versions == GedcomVersions.V70)
        {
            line.Leaf("PHRASE", phrase);
        }
        else
        {
            line.NotWritten("PHRASE");
        }
    }

    private static void MapTime(DateParts parts, GedcomStructure child, MapScope scope)
    {
        parts.Time = child.Value ?? "";
        parts.TimeAt = child;
    }

    // Generic so that each owner type gets its own cached static delegates, with no casts and no closures.
    private static class ContactRules<T>
        where T : GedcomElement, IContactOwner
    {
        internal static readonly ChildMapper<T> MapAddress = static (owner, child, scope) =>
            owner.Address = scope.Context.Element(child, scope, new Address { Text = child.Value }, AddressMap);

        internal static readonly ChildWriter<T> WriteAddress = static (owner, scope) => scope.Element(owner.Address, owner.Address?.Text, AddressMap);

        internal static readonly ChildWriter<T> WritePhones = static (owner, scope) => scope.Texts(owner.Contact?.PhonesOrNull);

        internal static readonly ChildWriter<T> WriteEmails = static (owner, scope) => scope.Texts(owner.Contact?.EmailsOrNull);

        internal static readonly ChildWriter<T> WriteFaxes = static (owner, scope) => scope.Texts(owner.Contact?.FaxesOrNull);

        internal static readonly ChildWriter<T> WriteWebPages = static (owner, scope) => scope.Texts(owner.Contact?.WebPagesOrNull);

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
