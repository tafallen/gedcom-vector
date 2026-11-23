namespace Gedcom.Vector.Model;

/// <summary>
/// Hand-written tag tables for the model enumerations. No reflection and no <c>Enum.Parse</c>, so the lookups are trim safe.
/// Each table lists the canonical 7.0 tag first for every member, then accepted aliases.
/// </summary>
internal static class GedcomEnumTables
{
    /// <summary>Gets the tag table for <typeparamref name="TEnum"/>.</summary>
    /// <typeparam name="TEnum">A model enumeration.</typeparam>
    /// <returns>The shared table.</returns>
    /// <exception cref="NotSupportedException"><typeparamref name="TEnum"/> is not a model enumeration.</exception>
    internal static EnumTable<TEnum> Get<TEnum>()
        where TEnum : struct, Enum =>
        Cache<TEnum>.Instance
        ?? throw new NotSupportedException($"{typeof(TEnum).Name} is not a Gedcom.Vector model enumeration.");

    private static class Cache<TEnum>
        where TEnum : struct, Enum
    {
        internal static readonly EnumTable<TEnum>? Instance = Create();

        private static EnumTable<TEnum>? Create()
        {
            if (typeof(TEnum) == typeof(Sex))
            {
                return Wrap(new TagTable<Sex>(SexTags));
            }

            if (typeof(TEnum) == typeof(Restriction))
            {
                return Wrap(new RestrictionTable());
            }

            if (typeof(TEnum) == typeof(Pedigree))
            {
                return Wrap(new TagTable<Pedigree>(PedigreeTags));
            }

            if (typeof(TEnum) == typeof(ChildLinkStatus))
            {
                return Wrap(new TagTable<ChildLinkStatus>(ChildLinkStatusTags));
            }

            if (typeof(TEnum) == typeof(OrdinanceStatus))
            {
                return Wrap(new TagTable<OrdinanceStatus>(OrdinanceStatusTags));
            }

            if (typeof(TEnum) == typeof(NameType))
            {
                return Wrap(new TagTable<NameType>(NameTypeTags));
            }

            if (typeof(TEnum) == typeof(AssociationRole))
            {
                return Wrap(new TagTable<AssociationRole>(AssociationRoleTags));
            }

            if (typeof(TEnum) == typeof(Medium))
            {
                return Wrap(new TagTable<Medium>(MediumTags));
            }

            if (typeof(TEnum) == typeof(DataQuality))
            {
                return Wrap(new TagTable<DataQuality>(DataQualityTags));
            }

            if (typeof(TEnum) == typeof(AdoptingParent))
            {
                return Wrap(new TagTable<AdoptingParent>(AdoptingParentTags));
            }

            if (typeof(TEnum) == typeof(IndividualEventKind))
            {
                return Wrap(new TagTable<IndividualEventKind>(IndividualEventKindTags));
            }

            if (typeof(TEnum) == typeof(IndividualAttributeKind))
            {
                return Wrap(new TagTable<IndividualAttributeKind>(IndividualAttributeKindTags));
            }

            if (typeof(TEnum) == typeof(FamilyEventKind))
            {
                return Wrap(new TagTable<FamilyEventKind>(FamilyEventKindTags));
            }

            if (typeof(TEnum) == typeof(FamilyAttributeKind))
            {
                return Wrap(new TagTable<FamilyAttributeKind>(FamilyAttributeKindTags));
            }

            if (typeof(TEnum) == typeof(EventAttributeType))
            {
                return Wrap(new TagTable<EventAttributeType>(EventAttributeTypeTags));
            }

            if (typeof(TEnum) == typeof(NameVariantKind))
            {
                return Wrap(new TagTable<NameVariantKind>(NameVariantKindTags));
            }

            if (typeof(TEnum) == typeof(IdentifierKind))
            {
                return Wrap(new TagTable<IdentifierKind>(IdentifierKindTags));
            }

            if (typeof(TEnum) == typeof(LdsOrdinanceKind))
            {
                return Wrap(new TagTable<LdsOrdinanceKind>(LdsOrdinanceKindTags));
            }

            return null;
        }

        // The type test above proves TEnum is the concrete enumeration, so the cast cannot fail.
        private static EnumTable<TEnum> Wrap(object table) => (EnumTable<TEnum>)table;
    }

    private static readonly (string Tag, Sex Value)[] SexTags =
    [
        ("M", Sex.Male),
        ("F", Sex.Female),
        ("X", Sex.Other),
        ("U", Sex.Unknown),
    ];

    private static readonly (string Tag, Pedigree Value)[] PedigreeTags =
    [
        ("ADOPTED", Pedigree.Adopted),
        ("BIRTH", Pedigree.Birth),
        ("FOSTER", Pedigree.Foster),
        ("SEALING", Pedigree.Sealing),
        ("OTHER", Pedigree.Other),
    ];

    private static readonly (string Tag, ChildLinkStatus Value)[] ChildLinkStatusTags =
    [
        ("CHALLENGED", ChildLinkStatus.Challenged),
        ("DISPROVEN", ChildLinkStatus.Disproven),
        ("PROVEN", ChildLinkStatus.Proven),
    ];

    private static readonly (string Tag, OrdinanceStatus Value)[] OrdinanceStatusTags =
    [
        ("BIC", OrdinanceStatus.Bic),
        ("CANCELED", OrdinanceStatus.Canceled),
        ("CHILD", OrdinanceStatus.Child),
        ("CLEARED", OrdinanceStatus.Cleared),
        ("COMPLETED", OrdinanceStatus.Completed),
        ("DNS", OrdinanceStatus.Dns),
        ("DNS_CAN", OrdinanceStatus.DnsCan),
        ("EXCLUDED", OrdinanceStatus.Excluded),
        ("INFANT", OrdinanceStatus.Infant),
        ("PRE_1970", OrdinanceStatus.Pre1970),
        ("QUALIFIED", OrdinanceStatus.Qualified),
        ("STILLBORN", OrdinanceStatus.Stillborn),
        ("SUBMITTED", OrdinanceStatus.Submitted),
        ("UNCLEARED", OrdinanceStatus.Uncleared),

        // 5.5.1 spellings, accepted on input only.
        ("DNS/CAN", OrdinanceStatus.DnsCan),
        ("PRE-1970", OrdinanceStatus.Pre1970),
    ];

    private static readonly (string Tag, NameType Value)[] NameTypeTags =
    [
        ("AKA", NameType.Aka),
        ("BIRTH", NameType.Birth),
        ("IMMIGRANT", NameType.Immigrant),
        ("MAIDEN", NameType.Maiden),
        ("MARRIED", NameType.Married),
        ("PROFESSIONAL", NameType.Professional),
        ("OTHER", NameType.Other),
    ];

    private static readonly (string Tag, AssociationRole Value)[] AssociationRoleTags =
    [
        ("CHIL", AssociationRole.Child),
        ("CLERGY", AssociationRole.Clergy),
        ("FATH", AssociationRole.Father),
        ("FRIEND", AssociationRole.Friend),
        ("GODP", AssociationRole.Godparent),
        ("HUSB", AssociationRole.Husband),
        ("MOTH", AssociationRole.Mother),
        ("MULTIPLE", AssociationRole.Multiple),
        ("NGHBR", AssociationRole.Neighbor),
        ("OFFICIATOR", AssociationRole.Officiator),
        ("PARENT", AssociationRole.Parent),
        ("SPOU", AssociationRole.Spouse),
        ("WIFE", AssociationRole.Wife),
        ("WITN", AssociationRole.Witness),
        ("OTHER", AssociationRole.Other),
    ];

    private static readonly (string Tag, Medium Value)[] MediumTags =
    [
        ("AUDIO", Medium.Audio),
        ("BOOK", Medium.Book),
        ("CARD", Medium.Card),
        ("ELECTRONIC", Medium.Electronic),
        ("FICHE", Medium.Fiche),
        ("FILM", Medium.Film),
        ("MAGAZINE", Medium.Magazine),
        ("MANUSCRIPT", Medium.Manuscript),
        ("MAP", Medium.Map),
        ("NEWSPAPER", Medium.Newspaper),
        ("PHOTO", Medium.Photo),
        ("TOMBSTONE", Medium.Tombstone),
        ("VIDEO", Medium.Video),
        ("OTHER", Medium.Other),
    ];

    private static readonly (string Tag, DataQuality Value)[] DataQualityTags =
    [
        ("0", DataQuality.Unreliable),
        ("1", DataQuality.Questionable),
        ("2", DataQuality.Secondary),
        ("3", DataQuality.Direct),
    ];

    private static readonly (string Tag, AdoptingParent Value)[] AdoptingParentTags =
    [
        ("HUSB", AdoptingParent.Husband),
        ("WIFE", AdoptingParent.Wife),
        ("BOTH", AdoptingParent.Both),
    ];

    private static readonly (string Tag, IndividualEventKind Value)[] IndividualEventKindTags =
    [
        ("ADOP", IndividualEventKind.Adoption),
        ("BAPM", IndividualEventKind.Baptism),
        ("BARM", IndividualEventKind.BarMitzvah),
        ("BASM", IndividualEventKind.BasMitzvah),
        ("BIRT", IndividualEventKind.Birth),
        ("BLES", IndividualEventKind.Blessing),
        ("BURI", IndividualEventKind.Burial),
        ("CENS", IndividualEventKind.Census),
        ("CHR", IndividualEventKind.Christening),
        ("CHRA", IndividualEventKind.AdultChristening),
        ("CONF", IndividualEventKind.Confirmation),
        ("CREM", IndividualEventKind.Cremation),
        ("DEAT", IndividualEventKind.Death),
        ("EMIG", IndividualEventKind.Emigration),
        ("FCOM", IndividualEventKind.FirstCommunion),
        ("GRAD", IndividualEventKind.Graduation),
        ("IMMI", IndividualEventKind.Immigration),
        ("NATU", IndividualEventKind.Naturalization),
        ("ORDN", IndividualEventKind.Ordination),
        ("PROB", IndividualEventKind.Probate),
        ("RETI", IndividualEventKind.Retirement),
        ("WILL", IndividualEventKind.Will),
        ("EVEN", IndividualEventKind.Event),
    ];

    private static readonly (string Tag, IndividualAttributeKind Value)[] IndividualAttributeKindTags =
    [
        ("CAST", IndividualAttributeKind.Caste),
        ("DSCR", IndividualAttributeKind.PhysicalDescription),
        ("EDUC", IndividualAttributeKind.Education),
        ("IDNO", IndividualAttributeKind.IdNumber),
        ("NATI", IndividualAttributeKind.Nationality),
        ("NCHI", IndividualAttributeKind.ChildCount),
        ("NMR", IndividualAttributeKind.MarriageCount),
        ("OCCU", IndividualAttributeKind.Occupation),
        ("PROP", IndividualAttributeKind.Property),
        ("RELI", IndividualAttributeKind.Religion),
        ("RESI", IndividualAttributeKind.Residence),
        ("SSN", IndividualAttributeKind.SocialSecurityNumber),
        ("TITL", IndividualAttributeKind.Title),
        ("FACT", IndividualAttributeKind.Fact),
    ];

    private static readonly (string Tag, FamilyEventKind Value)[] FamilyEventKindTags =
    [
        ("ANUL", FamilyEventKind.Annulment),
        ("CENS", FamilyEventKind.Census),
        ("DIV", FamilyEventKind.Divorce),
        ("DIVF", FamilyEventKind.DivorceFiled),
        ("ENGA", FamilyEventKind.Engagement),
        ("MARB", FamilyEventKind.MarriageBanns),
        ("MARC", FamilyEventKind.MarriageContract),
        ("MARL", FamilyEventKind.MarriageLicense),
        ("MARR", FamilyEventKind.Marriage),
        ("MARS", FamilyEventKind.MarriageSettlement),
        ("EVEN", FamilyEventKind.Event),
    ];

    private static readonly (string Tag, FamilyAttributeKind Value)[] FamilyAttributeKindTags =
    [
        ("NCHI", FamilyAttributeKind.ChildCount),
        ("RESI", FamilyAttributeKind.Residence),
        ("FACT", FamilyAttributeKind.Fact),
    ];

    private static readonly (string Tag, EventAttributeType Value)[] EventAttributeTypeTags =
    [
        ("ADOP", EventAttributeType.Adoption),
        ("ANUL", EventAttributeType.Annulment),
        ("BAPM", EventAttributeType.Baptism),
        ("BARM", EventAttributeType.BarMitzvah),
        ("BASM", EventAttributeType.BasMitzvah),
        ("BIRT", EventAttributeType.Birth),
        ("BLES", EventAttributeType.Blessing),
        ("BURI", EventAttributeType.Burial),
        ("CAST", EventAttributeType.Caste),
        ("CENS", EventAttributeType.Census),
        ("CHR", EventAttributeType.Christening),
        ("CHRA", EventAttributeType.AdultChristening),
        ("CONF", EventAttributeType.Confirmation),
        ("CREM", EventAttributeType.Cremation),
        ("DEAT", EventAttributeType.Death),
        ("DIV", EventAttributeType.Divorce),
        ("DIVF", EventAttributeType.DivorceFiled),
        ("DSCR", EventAttributeType.PhysicalDescription),
        ("EDUC", EventAttributeType.Education),
        ("EMIG", EventAttributeType.Emigration),
        ("ENGA", EventAttributeType.Engagement),
        ("EVEN", EventAttributeType.Event),
        ("FACT", EventAttributeType.Fact),
        ("FCOM", EventAttributeType.FirstCommunion),
        ("GRAD", EventAttributeType.Graduation),
        ("IDNO", EventAttributeType.IdNumber),
        ("IMMI", EventAttributeType.Immigration),
        ("MARB", EventAttributeType.MarriageBanns),
        ("MARC", EventAttributeType.MarriageContract),
        ("MARL", EventAttributeType.MarriageLicense),
        ("MARR", EventAttributeType.Marriage),
        ("MARS", EventAttributeType.MarriageSettlement),
        ("NATI", EventAttributeType.Nationality),
        ("NATU", EventAttributeType.Naturalization),
        ("NCHI", EventAttributeType.ChildCount),
        ("NMR", EventAttributeType.MarriageCount),
        ("OCCU", EventAttributeType.Occupation),
        ("ORDN", EventAttributeType.Ordination),
        ("PROB", EventAttributeType.Probate),
        ("PROP", EventAttributeType.Property),
        ("RELI", EventAttributeType.Religion),
        ("RESI", EventAttributeType.Residence),
        ("RETI", EventAttributeType.Retirement),
        ("SSN", EventAttributeType.SocialSecurityNumber),
        ("TITL", EventAttributeType.Title),
        ("WILL", EventAttributeType.Will),
    ];

    private static readonly (string Tag, NameVariantKind Value)[] NameVariantKindTags =
    [
        ("FONE", NameVariantKind.Phonetic),
        ("ROMN", NameVariantKind.Romanised),
        ("TRAN", NameVariantKind.Translation),
    ];

    private static readonly (string Tag, IdentifierKind Value)[] IdentifierKindTags =
    [
        ("REFN", IdentifierKind.Refn),
        ("UID", IdentifierKind.Uid),
        ("EXID", IdentifierKind.Exid),
        ("RIN", IdentifierKind.Rin),
        ("AFN", IdentifierKind.Afn),
        ("RFN", IdentifierKind.Rfn),
    ];

    private static readonly (string Tag, LdsOrdinanceKind Value)[] LdsOrdinanceKindTags =
    [
        ("BAPL", LdsOrdinanceKind.Bapl),
        ("CONL", LdsOrdinanceKind.Conl),
        ("ENDL", LdsOrdinanceKind.Endl),
        ("INIL", LdsOrdinanceKind.Inil),
        ("SLGC", LdsOrdinanceKind.Slgc),
        ("SLGS", LdsOrdinanceKind.Slgs),
    ];

    /// <summary>The parse and format operations for one model enumeration.</summary>
    /// <typeparam name="TEnum">The enumeration.</typeparam>
    internal abstract class EnumTable<TEnum>
        where TEnum : struct, Enum
    {
        /// <summary>Matches the whole trimmed text against the table, ignoring case.</summary>
        /// <param name="raw">The payload text.</param>
        /// <returns>The member, or <see langword="null"/> when nothing is recognised.</returns>
        internal abstract TEnum? Parse(string raw);

        /// <summary>Returns the canonical tag for a member.</summary>
        /// <param name="value">The member.</param>
        /// <returns>The canonical 7.0 tag.</returns>
        internal abstract string Format(TEnum value);

        /// <summary>Tells whether the text holds anything the table does not recognise.</summary>
        /// <param name="raw">The payload text.</param>
        /// <returns><see langword="true"/> when some token is unrecognised.</returns>
        internal abstract bool HasUnknownToken(string raw);

        /// <summary>
        /// Tells whether the text holds an unrecognised token that is not an extension value: tokens starting with an
        /// underscore are skipped, each on its own for a flags enumeration.
        /// </summary>
        /// <param name="raw">The payload text.</param>
        /// <returns><see langword="true"/> when some token is unrecognised and does not start with <c>_</c>.</returns>
        internal abstract bool HasUnknownStandardToken(string raw);
    }

    /// <summary>A table of tags for a plain (non flags) enumeration. The first entry for a member is its canonical tag.</summary>
    private sealed class TagTable<TEnum>((string Tag, TEnum Value)[] entries) : EnumTable<TEnum>
        where TEnum : struct, Enum
    {
        internal override TEnum? Parse(string raw)
        {
            ReadOnlySpan<char> text = raw.AsSpan().Trim();
            if (text.IsEmpty)
            {
                return null;
            }

            foreach (var (tag, value) in entries)
            {
                if (text.Equals(tag, StringComparison.OrdinalIgnoreCase))
                {
                    return value;
                }
            }

            return null;
        }

        internal override string Format(TEnum value)
        {
            foreach (var (tag, member) in entries)
            {
                if (EqualityComparer<TEnum>.Default.Equals(member, value))
                {
                    return tag;
                }
            }

            throw new ArgumentOutOfRangeException(nameof(value), "The value is not a defined member.");
        }

        internal override bool HasUnknownToken(string raw) =>
            !raw.AsSpan().Trim().IsEmpty && Parse(raw) is null;

        internal override bool HasUnknownStandardToken(string raw) =>
            HasUnknownToken(raw) && !raw.AsSpan().Trim().StartsWith('_');
    }

    /// <summary>The table for the <see cref="Restriction"/> flags: tokens are comma separated and combined.</summary>
    private sealed class RestrictionTable : EnumTable<Restriction>
    {
        private static readonly (string Tag, Restriction Value)[] Entries =
        [
            ("CONFIDENTIAL", Restriction.Confidential),
            ("LOCKED", Restriction.Locked),
            ("PRIVACY", Restriction.Privacy),
        ];

        internal override Restriction? Parse(string raw)
        {
            var found = Restriction.None;
            Scan(raw, ref found);
            return found == Restriction.None ? null : found;
        }

        internal override string Format(Restriction value)
        {
            var remaining = value;
            var joined = string.Empty;
            foreach (var (tag, flag) in Entries)
            {
                if ((value & flag) == flag)
                {
                    joined = joined.Length == 0 ? tag : joined + ", " + tag;
                    remaining &= ~flag;
                }
            }

            if (remaining != Restriction.None)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "The value has undefined flags.");
            }

            return joined;
        }

        internal override bool HasUnknownToken(string raw)
        {
            var found = Restriction.None;
            return Scan(raw, ref found);
        }

        internal override bool HasUnknownStandardToken(string raw)
        {
            var found = Restriction.None;
            return Scan(raw, ref found, skipExtensions: true);
        }

        /// <summary>Walks the comma separated tokens, accumulating recognised flags.</summary>
        /// <returns>
        /// <see langword="true"/> when some non-empty token was not recognised; with <paramref name="skipExtensions"/>,
        /// tokens starting with <c>_</c> do not count.
        /// </returns>
        private static bool Scan(string raw, ref Restriction found, bool skipExtensions = false)
        {
            var unknown = false;
            ReadOnlySpan<char> rest = raw;
            while (true)
            {
                var comma = rest.IndexOf(',');
                var token = (comma < 0 ? rest : rest[..comma]).Trim();
                if (!token.IsEmpty)
                {
                    var matched = false;
                    foreach (var (tag, flag) in Entries)
                    {
                        if (token.Equals(tag, StringComparison.OrdinalIgnoreCase))
                        {
                            found |= flag;
                            matched = true;
                            break;
                        }
                    }

                    unknown |= !matched && !(skipExtensions && token[0] == '_');
                }

                if (comma < 0)
                {
                    return unknown;
                }

                rest = rest[(comma + 1)..];
            }
        }
    }
}
