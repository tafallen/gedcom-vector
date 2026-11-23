using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Model;

public class GedcomEnumValueTests
{
    [Fact]
    public void ParseIsCaseInsensitiveAndKeepsRaw()
    {
        var value = GedcomEnumValue.Parse<Sex>("m");
        Assert.True(value.IsKnown);
        Assert.Equal(Sex.Male, value.Known);
        Assert.Equal("m", value.Raw);
        Assert.Equal("m", value.ToString());
    }

    [Fact]
    public void ParseTrimsForMatchingButKeepsRawUntrimmed()
    {
        var value = GedcomEnumValue.Parse<Sex>(" F ");
        Assert.Equal(Sex.Female, value.Known);
        Assert.Equal(" F ", value.Raw);
    }

    [Fact]
    public void UnknownValueKeepsRaw()
    {
        var value = GedcomEnumValue.Parse<Sex>("_NB");
        Assert.False(value.IsKnown);
        Assert.Null(value.Known);
        Assert.Equal("_NB", value.Raw);
        Assert.True(value.HasUnknownToken);
    }

    [Fact]
    public void EmptyValueIsNotAnUnknownToken()
    {
        var value = GedcomEnumValue.Parse<Sex>("");
        Assert.Null(value.Known);
        Assert.False(value.HasUnknownToken);
    }

    [Theory]
    [InlineData("_NB", false)]
    [InlineData(" _NB ", false)]
    [InlineData("Q", true)]
    [InlineData("M", false)]
    [InlineData("", false)]
    public void UnknownStandardTokenSkipsExtensionValues(string raw, bool expected)
    {
        Assert.Equal(expected, GedcomEnumValue.Parse<Sex>(raw).HasUnknownStandardToken);
    }

    [Theory]
    [InlineData("CONFIDENTIAL, _X", false)]
    [InlineData("_X, BOGUS", true)]
    [InlineData("_X", false)]
    [InlineData("LOCKED,, _Y ,PRIVACY", false)]
    [InlineData("LOCKED, BOGUS", true)]
    public void RestrictionUnknownStandardTokenIsCheckedPerToken(string raw, bool expected)
    {
        var value = GedcomEnumValue.Parse<Restriction>(raw);

        Assert.Equal(expected, value.HasUnknownStandardToken);
        // HasUnknownToken still counts extension tokens: every payload here has one.
        Assert.True(value.HasUnknownToken);
    }

    [Fact]
    public void KnownValueHasNoUnknownToken()
    {
        Assert.False(GedcomEnumValue.Parse<Sex>("M").HasUnknownToken);
    }

    [Fact]
    public void ParseRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => GedcomEnumValue.Parse<Sex>(null!));
    }

    [Fact]
    public void FromKnownUsesCanonicalTag()
    {
        Assert.Equal("X", GedcomEnumValue.FromKnown(Sex.Other).Raw);
        Assert.Equal("DNS_CAN", GedcomEnumValue.FromKnown(OrdinanceStatus.DnsCan).Raw);
        Assert.Equal("PRE_1970", GedcomEnumValue.FromKnown(OrdinanceStatus.Pre1970).Raw);
        Assert.Equal("CHIL", GedcomEnumValue.FromKnown(AssociationRole.Child).Raw);
        Assert.Equal("3", GedcomEnumValue.FromKnown(DataQuality.Direct).Raw);
    }

    [Fact]
    public void EveryMemberRoundTripsThroughFromKnownAndParse()
    {
        RoundTrip<Sex>();
        RoundTrip<Restriction>();
        RoundTrip<Pedigree>();
        RoundTrip<ChildLinkStatus>();
        RoundTrip<OrdinanceStatus>();
        RoundTrip<NameType>();
        RoundTrip<AssociationRole>();
        RoundTrip<Medium>();
        RoundTrip<DataQuality>();
        RoundTrip<AdoptingParent>();
        RoundTrip<IndividualEventKind>();
        RoundTrip<IndividualAttributeKind>();
        RoundTrip<FamilyEventKind>();
        RoundTrip<FamilyAttributeKind>();
        RoundTrip<EventAttributeType>();
        RoundTrip<NameVariantKind>();
        RoundTrip<IdentifierKind>();
        RoundTrip<LdsOrdinanceKind>();
    }

    private static void RoundTrip<TEnum>()
        where TEnum : struct, Enum
    {
        foreach (var member in Enum.GetValues<TEnum>())
        {
            if (typeof(TEnum) == typeof(Restriction) && EqualityComparer<TEnum>.Default.Equals(member, default))
            {
                continue;
            }

            var made = GedcomEnumValue.FromKnown(member);
            Assert.True(made.IsKnown);
            Assert.False(string.IsNullOrEmpty(made.Raw));
            Assert.Equal(member, made.Known);
            var parsed = GedcomEnumValue.Parse<TEnum>(made.Raw);
            Assert.Equal(member, parsed.Known);
            Assert.Equal(made, parsed);
            Assert.False(parsed.HasUnknownToken);
        }
    }

    [Fact]
    public void EventAttributeTypeCoversEveryEventAndAttributeTag()
    {
        foreach (var member in Enum.GetValues<IndividualEventKind>())
        {
            var tag = GedcomEnumValue.FromKnown(member).Raw;
            Assert.True(GedcomEnumValue.Parse<EventAttributeType>(tag).IsKnown, tag);
        }

        foreach (var member in Enum.GetValues<IndividualAttributeKind>())
        {
            var tag = GedcomEnumValue.FromKnown(member).Raw;
            Assert.True(GedcomEnumValue.Parse<EventAttributeType>(tag).IsKnown, tag);
        }

        foreach (var member in Enum.GetValues<FamilyEventKind>())
        {
            var tag = GedcomEnumValue.FromKnown(member).Raw;
            Assert.True(GedcomEnumValue.Parse<EventAttributeType>(tag).IsKnown, tag);
        }

        foreach (var member in Enum.GetValues<FamilyAttributeKind>())
        {
            var tag = GedcomEnumValue.FromKnown(member).Raw;
            Assert.True(GedcomEnumValue.Parse<EventAttributeType>(tag).IsKnown, tag);
        }
    }

    [Fact]
    public void AliasesParse()
    {
        Assert.Equal(OrdinanceStatus.Pre1970, GedcomEnumValue.Parse<OrdinanceStatus>("PRE-1970").Known);
        Assert.Equal(OrdinanceStatus.Pre1970, GedcomEnumValue.Parse<OrdinanceStatus>("PRE_1970").Known);
        Assert.Equal(OrdinanceStatus.DnsCan, GedcomEnumValue.Parse<OrdinanceStatus>("DNS/CAN").Known);
        Assert.Equal(OrdinanceStatus.DnsCan, GedcomEnumValue.Parse<OrdinanceStatus>("DNS_CAN").Known);
        Assert.Equal("PRE-1970", GedcomEnumValue.Parse<OrdinanceStatus>("PRE-1970").Raw);
    }

    [Fact]
    public void RestrictionCombinesTokens()
    {
        var both = GedcomEnumValue.Parse<Restriction>("CONFIDENTIAL, LOCKED");
        Assert.Equal(Restriction.Confidential | Restriction.Locked, both.Known);
        Assert.Equal("CONFIDENTIAL, LOCKED", both.Raw);
        Assert.False(both.HasUnknownToken);

        var mixed = GedcomEnumValue.Parse<Restriction>("LOCKED, _X");
        Assert.Equal(Restriction.Locked, mixed.Known);
        Assert.Equal("LOCKED, _X", mixed.Raw);
        Assert.True(mixed.HasUnknownToken);

        var none = GedcomEnumValue.Parse<Restriction>("_X");
        Assert.Null(none.Known);
        Assert.True(none.HasUnknownToken);

        var lower = GedcomEnumValue.Parse<Restriction>("privacy");
        Assert.Equal(Restriction.Privacy, lower.Known);

        var empties = GedcomEnumValue.Parse<Restriction>("LOCKED,, ,PRIVACY");
        Assert.Equal(Restriction.Locked | Restriction.Privacy, empties.Known);
        Assert.False(empties.HasUnknownToken);
    }

    [Fact]
    public void RestrictionFromKnownJoinsInDeclarationOrder()
    {
        var all = Restriction.Privacy | Restriction.Confidential | Restriction.Locked;
        Assert.Equal("CONFIDENTIAL, LOCKED, PRIVACY", GedcomEnumValue.FromKnown(all).Raw);
        Assert.Equal("LOCKED", GedcomEnumValue.FromKnown(Restriction.Locked).Raw);
        var none = GedcomEnumValue.FromKnown(Restriction.None);
        Assert.Equal(string.Empty, none.Raw);
        Assert.Equal(Restriction.None, none.Known);
    }

    [Fact]
    public void DefaultValueToStringIsEmpty()
    {
        Assert.Equal(string.Empty, default(GedcomEnumValue<Sex>).ToString());
    }

    [Fact]
    public void NullRawThrows()
    {
        Assert.Throws<ArgumentNullException>(() => new GedcomEnumValue<Sex>(Sex.Male, null!));
    }

    [Fact]
    public void WithNullRawThrows()
    {
        var value = GedcomEnumValue.FromKnown(Sex.Male);
        Assert.Throws<ArgumentNullException>(() => value with { Raw = null! });
        Assert.Equal("x", (value with { Raw = "x" }).Raw);
    }

    [Fact]
    public void EqualityIsRawSensitive()
    {
        var parsed = GedcomEnumValue.Parse<Sex>("m");
        var made = GedcomEnumValue.FromKnown(Sex.Male);
        Assert.NotEqual(made, parsed);
        Assert.Equal(made.Known, parsed.Known);
        Assert.Equal(GedcomEnumValue.Parse<Sex>("M"), made);
    }

    [Fact]
    public void ParseEmptyRestrictionIsUnknownWhileFromKnownNoneIsNone()
    {
        var parsed = GedcomEnumValue.Parse<Restriction>(string.Empty);
        var none = GedcomEnumValue.FromKnown(Restriction.None);
        Assert.Null(parsed.Known);
        Assert.Equal(Restriction.None, none.Known);
        Assert.Equal(parsed.Raw, none.Raw);
        Assert.NotEqual(parsed, none);
    }

    [Fact]
    public void CanonicalTagPerMember()
    {
        AssertTags(
            (Sex.Male, "M"),
            (Sex.Female, "F"),
            (Sex.Other, "X"),
            (Sex.Unknown, "U"));
        AssertTags(
            (Pedigree.Adopted, "ADOPTED"),
            (Pedigree.Birth, "BIRTH"),
            (Pedigree.Foster, "FOSTER"),
            (Pedigree.Sealing, "SEALING"),
            (Pedigree.Other, "OTHER"));
        AssertTags(
            (AssociationRole.Child, "CHIL"),
            (AssociationRole.Clergy, "CLERGY"),
            (AssociationRole.Father, "FATH"),
            (AssociationRole.Friend, "FRIEND"),
            (AssociationRole.Godparent, "GODP"),
            (AssociationRole.Husband, "HUSB"),
            (AssociationRole.Mother, "MOTH"),
            (AssociationRole.Multiple, "MULTIPLE"),
            (AssociationRole.Neighbor, "NGHBR"),
            (AssociationRole.Officiator, "OFFICIATOR"),
            (AssociationRole.Parent, "PARENT"),
            (AssociationRole.Spouse, "SPOU"),
            (AssociationRole.Wife, "WIFE"),
            (AssociationRole.Witness, "WITN"),
            (AssociationRole.Other, "OTHER"));
        AssertTags(
            (DataQuality.Unreliable, "0"),
            (DataQuality.Questionable, "1"),
            (DataQuality.Secondary, "2"),
            (DataQuality.Direct, "3"));
        AssertTags(
            (OrdinanceStatus.Bic, "BIC"),
            (OrdinanceStatus.Canceled, "CANCELED"),
            (OrdinanceStatus.Child, "CHILD"),
            (OrdinanceStatus.Cleared, "CLEARED"),
            (OrdinanceStatus.Completed, "COMPLETED"),
            (OrdinanceStatus.Dns, "DNS"),
            (OrdinanceStatus.DnsCan, "DNS_CAN"),
            (OrdinanceStatus.Excluded, "EXCLUDED"),
            (OrdinanceStatus.Infant, "INFANT"),
            (OrdinanceStatus.Pre1970, "PRE_1970"),
            (OrdinanceStatus.Qualified, "QUALIFIED"),
            (OrdinanceStatus.Stillborn, "STILLBORN"),
            (OrdinanceStatus.Submitted, "SUBMITTED"),
            (OrdinanceStatus.Uncleared, "UNCLEARED"));
        Assert.Equal(4, Enum.GetValues<Sex>().Length);
        Assert.Equal(5, Enum.GetValues<Pedigree>().Length);
        Assert.Equal(15, Enum.GetValues<AssociationRole>().Length);
        Assert.Equal(4, Enum.GetValues<DataQuality>().Length);
        Assert.Equal(14, Enum.GetValues<OrdinanceStatus>().Length);
    }

    private static void AssertTags<TEnum>(params (TEnum Member, string Tag)[] expected)
        where TEnum : struct, Enum
    {
        foreach (var (member, tag) in expected)
        {
            Assert.Equal(tag, GedcomEnumValue.FromKnown(member).Raw);
        }
    }

    [Fact]
    public void UnsupportedEnumThrows()
    {
        Assert.Throws<NotSupportedException>(() => GedcomEnumValue.Parse<DayOfWeek>("MON"));
        Assert.Throws<NotSupportedException>(() => GedcomEnumValue.FromKnown(DayOfWeek.Monday));
    }
}
