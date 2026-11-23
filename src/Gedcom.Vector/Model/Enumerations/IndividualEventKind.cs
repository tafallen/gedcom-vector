namespace Gedcom.Vector.Model;

/// <summary>The tag of an individual event structure (7.0 <c>INDIVIDUAL_EVENT_STRUCTURE</c>).</summary>
public enum IndividualEventKind
{
    /// <summary>Tag <c>ADOP</c>: adoption.</summary>
    Adoption,

    /// <summary>Tag <c>BAPM</c>: baptism.</summary>
    Baptism,

    /// <summary>Tag <c>BARM</c>: bar mitzvah.</summary>
    BarMitzvah,

    /// <summary>Tag <c>BASM</c>: bas mitzvah.</summary>
    BasMitzvah,

    /// <summary>Tag <c>BIRT</c>: birth.</summary>
    Birth,

    /// <summary>Tag <c>BLES</c>: blessing.</summary>
    Blessing,

    /// <summary>Tag <c>BURI</c>: burial.</summary>
    Burial,

    /// <summary>Tag <c>CENS</c>: census.</summary>
    Census,

    /// <summary>Tag <c>CHR</c>: christening.</summary>
    Christening,

    /// <summary>Tag <c>CHRA</c>: adult christening.</summary>
    AdultChristening,

    /// <summary>Tag <c>CONF</c>: confirmation.</summary>
    Confirmation,

    /// <summary>Tag <c>CREM</c>: cremation.</summary>
    Cremation,

    /// <summary>Tag <c>DEAT</c>: death.</summary>
    Death,

    /// <summary>Tag <c>EMIG</c>: emigration.</summary>
    Emigration,

    /// <summary>Tag <c>FCOM</c>: first communion.</summary>
    FirstCommunion,

    /// <summary>Tag <c>GRAD</c>: graduation.</summary>
    Graduation,

    /// <summary>Tag <c>IMMI</c>: immigration.</summary>
    Immigration,

    /// <summary>Tag <c>NATU</c>: naturalization.</summary>
    Naturalization,

    /// <summary>Tag <c>ORDN</c>: ordination.</summary>
    Ordination,

    /// <summary>Tag <c>PROB</c>: probate.</summary>
    Probate,

    /// <summary>Tag <c>RETI</c>: retirement.</summary>
    Retirement,

    /// <summary>Tag <c>WILL</c>: will.</summary>
    Will,

    /// <summary>Tag <c>EVEN</c>: a generic event, typed by its <c>TYPE</c>.</summary>
    Event,
}
