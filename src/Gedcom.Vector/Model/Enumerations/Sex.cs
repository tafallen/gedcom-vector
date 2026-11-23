namespace Gedcom.Vector.Model;

/// <summary>The sex of an individual, the payload of the <c>SEX</c> tag (7.0 <c>enumset-sex</c>).</summary>
public enum Sex
{
    /// <summary>Tag <c>M</c>: male.</summary>
    Male,

    /// <summary>Tag <c>F</c>: female.</summary>
    Female,

    /// <summary>Tag <c>X</c>: in GEDCOM 7.0, "does not fit the typical definitions of only male or only female".</summary>
    Other,

    /// <summary>Tag <c>U</c>: unknown or undetermined.</summary>
    Unknown,
}
