namespace Gedcom.Vector.Model;

/// <summary>
/// An event or attribute tag, the union of the individual and family event and attribute tags. Used for <c>DATA.EVEN</c>,
/// <c>SOUR.EVEN</c> and <c>NO</c> payloads (7.0 <c>enumset-event</c>). <c>CENS</c> and <c>EVEN</c> appear once each.
/// </summary>
public enum EventAttributeType
{
    /// <summary>Tag <c>ADOP</c>: adoption.</summary>
    Adoption,

    /// <summary>Tag <c>ANUL</c>: annulment.</summary>
    Annulment,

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

    /// <summary>Tag <c>CAST</c>: caste.</summary>
    Caste,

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

    /// <summary>Tag <c>DIV</c>: divorce.</summary>
    Divorce,

    /// <summary>Tag <c>DIVF</c>: divorce filed.</summary>
    DivorceFiled,

    /// <summary>Tag <c>DSCR</c>: physical description.</summary>
    PhysicalDescription,

    /// <summary>Tag <c>EDUC</c>: education.</summary>
    Education,

    /// <summary>Tag <c>EMIG</c>: emigration.</summary>
    Emigration,

    /// <summary>Tag <c>ENGA</c>: engagement.</summary>
    Engagement,

    /// <summary>Tag <c>EVEN</c>: a generic event.</summary>
    Event,

    /// <summary>Tag <c>FACT</c>: a generic fact.</summary>
    Fact,

    /// <summary>Tag <c>FCOM</c>: first communion.</summary>
    FirstCommunion,

    /// <summary>Tag <c>GRAD</c>: graduation.</summary>
    Graduation,

    /// <summary>Tag <c>IDNO</c>: identification number.</summary>
    IdNumber,

    /// <summary>Tag <c>IMMI</c>: immigration.</summary>
    Immigration,

    /// <summary>Tag <c>MARB</c>: marriage banns.</summary>
    MarriageBanns,

    /// <summary>Tag <c>MARC</c>: marriage contract.</summary>
    MarriageContract,

    /// <summary>Tag <c>MARL</c>: marriage license.</summary>
    MarriageLicense,

    /// <summary>Tag <c>MARR</c>: marriage.</summary>
    Marriage,

    /// <summary>Tag <c>MARS</c>: marriage settlement.</summary>
    MarriageSettlement,

    /// <summary>Tag <c>NATI</c>: nationality.</summary>
    Nationality,

    /// <summary>Tag <c>NATU</c>: naturalization.</summary>
    Naturalization,

    /// <summary>Tag <c>NCHI</c>: count of children.</summary>
    ChildCount,

    /// <summary>Tag <c>NMR</c>: count of marriages.</summary>
    MarriageCount,

    /// <summary>Tag <c>OCCU</c>: occupation.</summary>
    Occupation,

    /// <summary>Tag <c>ORDN</c>: ordination.</summary>
    Ordination,

    /// <summary>Tag <c>PROB</c>: probate.</summary>
    Probate,

    /// <summary>Tag <c>PROP</c>: possessions.</summary>
    Property,

    /// <summary>Tag <c>RELI</c>: religion.</summary>
    Religion,

    /// <summary>Tag <c>RESI</c>: residence.</summary>
    Residence,

    /// <summary>Tag <c>RETI</c>: retirement.</summary>
    Retirement,

    /// <summary>Tag <c>SSN</c>: social security number.</summary>
    SocialSecurityNumber,

    /// <summary>Tag <c>TITL</c>: title.</summary>
    Title,

    /// <summary>Tag <c>WILL</c>: will.</summary>
    Will,
}
