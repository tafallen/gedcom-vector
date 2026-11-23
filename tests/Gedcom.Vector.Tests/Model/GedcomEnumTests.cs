using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Model;

public class GedcomEnumTests
{
    [Fact]
    public void ParseIsCaseInsensitiveAndKeepsRaw()
    {
        var value = GedcomEnum<Sex>.Parse("m");
        Assert.True(value.IsKnown);
        Assert.Equal(Sex.Male, value.Known);
        Assert.Equal("m", value.Raw);
        Assert.Equal("m", value.ToString());
    }

    [Fact]
    public void ParseTrimsForMatchingButKeepsRawUntrimmed()
    {
        var value = GedcomEnum<Sex>.Parse(" F ");
        Assert.Equal(Sex.Female, value.Known);
        Assert.Equal(" F ", value.Raw);
    }

    [Fact]
    public void UnknownValueKeepsRaw()
    {
        var value = GedcomEnum<Sex>.Parse("_NB");
        Assert.False(value.IsKnown);
        Assert.Null(value.Known);
        Assert.Equal("_NB", value.Raw);
        Assert.True(value.HasUnknownToken);
    }

    [Fact]
    public void EmptyValueIsNotAnUnknownToken()
    {
        var value = GedcomEnum<Sex>.Parse("");
        Assert.Null(value.Known);
        Assert.False(value.HasUnknownToken);
    }

    [Fact]
    public void KnownValueHasNoUnknownToken()
    {
        Assert.False(GedcomEnum<Sex>.Parse("M").HasUnknownToken);
    }

    [Fact]
    public void ParseRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => GedcomEnum<Sex>.Parse(null!));
    }

    [Fact]
    public void FromKnownUsesCanonicalTag()
    {
        Assert.Equal("X", GedcomEnum<Sex>.FromKnown(Sex.Other).Raw);
        Assert.Equal("DNS_CAN", GedcomEnum<OrdinanceStatus>.FromKnown(OrdinanceStatus.DnsCan).Raw);
        Assert.Equal("PRE_1970", GedcomEnum<OrdinanceStatus>.FromKnown(OrdinanceStatus.Pre1970).Raw);
        Assert.Equal("CHIL", GedcomEnum<AssociationRole>.FromKnown(AssociationRole.Child).Raw);
        Assert.Equal("3", GedcomEnum<DataQuality>.FromKnown(DataQuality.Direct).Raw);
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

            var made = GedcomEnum<TEnum>.FromKnown(member);
            Assert.True(made.IsKnown);
            Assert.False(string.IsNullOrEmpty(made.Raw));
            Assert.Equal(member, made.Known);
            var parsed = GedcomEnum<TEnum>.Parse(made.Raw);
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
            var tag = GedcomEnum<IndividualEventKind>.FromKnown(member).Raw;
            Assert.True(GedcomEnum<EventAttributeType>.Parse(tag).IsKnown, tag);
        }

        foreach (var member in Enum.GetValues<IndividualAttributeKind>())
        {
            var tag = GedcomEnum<IndividualAttributeKind>.FromKnown(member).Raw;
            Assert.True(GedcomEnum<EventAttributeType>.Parse(tag).IsKnown, tag);
        }

        foreach (var member in Enum.GetValues<FamilyEventKind>())
        {
            var tag = GedcomEnum<FamilyEventKind>.FromKnown(member).Raw;
            Assert.True(GedcomEnum<EventAttributeType>.Parse(tag).IsKnown, tag);
        }

        foreach (var member in Enum.GetValues<FamilyAttributeKind>())
        {
            var tag = GedcomEnum<FamilyAttributeKind>.FromKnown(member).Raw;
            Assert.True(GedcomEnum<EventAttributeType>.Parse(tag).IsKnown, tag);
        }
    }

    [Fact]
    public void AliasesParse()
    {
        Assert.Equal(OrdinanceStatus.Pre1970, GedcomEnum<OrdinanceStatus>.Parse("PRE-1970").Known);
        Assert.Equal(OrdinanceStatus.Pre1970, GedcomEnum<OrdinanceStatus>.Parse("PRE_1970").Known);
        Assert.Equal(OrdinanceStatus.DnsCan, GedcomEnum<OrdinanceStatus>.Parse("DNS/CAN").Known);
        Assert.Equal(OrdinanceStatus.DnsCan, GedcomEnum<OrdinanceStatus>.Parse("DNS_CAN").Known);
        Assert.Equal("PRE-1970", GedcomEnum<OrdinanceStatus>.Parse("PRE-1970").Raw);
    }

    [Fact]
    public void RestrictionCombinesTokens()
    {
        var both = GedcomEnum<Restriction>.Parse("CONFIDENTIAL, LOCKED");
        Assert.Equal(Restriction.Confidential | Restriction.Locked, both.Known);
        Assert.Equal("CONFIDENTIAL, LOCKED", both.Raw);
        Assert.False(both.HasUnknownToken);

        var mixed = GedcomEnum<Restriction>.Parse("LOCKED, _X");
        Assert.Equal(Restriction.Locked, mixed.Known);
        Assert.Equal("LOCKED, _X", mixed.Raw);
        Assert.True(mixed.HasUnknownToken);

        var none = GedcomEnum<Restriction>.Parse("_X");
        Assert.Null(none.Known);
        Assert.True(none.HasUnknownToken);

        var lower = GedcomEnum<Restriction>.Parse("privacy");
        Assert.Equal(Restriction.Privacy, lower.Known);

        var empties = GedcomEnum<Restriction>.Parse("LOCKED,, ,PRIVACY");
        Assert.Equal(Restriction.Locked | Restriction.Privacy, empties.Known);
        Assert.False(empties.HasUnknownToken);
    }

    [Fact]
    public void RestrictionFromKnownJoinsInDeclarationOrder()
    {
        var all = Restriction.Privacy | Restriction.Confidential | Restriction.Locked;
        Assert.Equal("CONFIDENTIAL, LOCKED, PRIVACY", GedcomEnum<Restriction>.FromKnown(all).Raw);
        Assert.Equal("LOCKED", GedcomEnum<Restriction>.FromKnown(Restriction.Locked).Raw);
        var none = GedcomEnum<Restriction>.FromKnown(Restriction.None);
        Assert.Equal(string.Empty, none.Raw);
        Assert.Equal(Restriction.None, none.Known);
    }

    [Fact]
    public void UnsupportedEnumThrows()
    {
        Assert.Throws<NotSupportedException>(() => GedcomEnum<DayOfWeek>.Parse("MON"));
        Assert.Throws<NotSupportedException>(() => GedcomEnum<DayOfWeek>.FromKnown(DayOfWeek.Monday));
    }
}
