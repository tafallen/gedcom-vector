namespace Gedcom.Vector.Model;

/// <summary>The tag of an individual attribute structure (7.0 <c>INDIVIDUAL_ATTRIBUTE_STRUCTURE</c>).</summary>
public enum IndividualAttributeKind
{
    /// <summary>Tag <c>CAST</c>: caste.</summary>
    Caste,

    /// <summary>Tag <c>DSCR</c>: physical description.</summary>
    PhysicalDescription,

    /// <summary>Tag <c>EDUC</c>: education.</summary>
    Education,

    /// <summary>Tag <c>IDNO</c>: national or other identification number.</summary>
    IdNumber,

    /// <summary>Tag <c>NATI</c>: nationality.</summary>
    Nationality,

    /// <summary>Tag <c>NCHI</c>: count of children.</summary>
    ChildCount,

    /// <summary>Tag <c>NMR</c>: count of marriages.</summary>
    MarriageCount,

    /// <summary>Tag <c>OCCU</c>: occupation.</summary>
    Occupation,

    /// <summary>Tag <c>PROP</c>: possessions.</summary>
    Property,

    /// <summary>Tag <c>RELI</c>: religion.</summary>
    Religion,

    /// <summary>Tag <c>RESI</c>: residence.</summary>
    Residence,

    /// <summary>Tag <c>SSN</c>: social security number.</summary>
    SocialSecurityNumber,

    /// <summary>Tag <c>TITL</c>: title of nobility or other.</summary>
    Title,

    /// <summary>Tag <c>FACT</c>: a generic fact, typed by its <c>TYPE</c>.</summary>
    Fact,
}
