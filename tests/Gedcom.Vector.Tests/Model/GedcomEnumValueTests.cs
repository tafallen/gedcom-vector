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
    public void UnsupportedEnumThrows()
    {
        Assert.Throws<NotSupportedException>(() => GedcomEnumValue.Parse<DayOfWeek>("MON"));
        Assert.Throws<NotSupportedException>(() => GedcomEnumValue.FromKnown(DayOfWeek.Monday));
    }
}
