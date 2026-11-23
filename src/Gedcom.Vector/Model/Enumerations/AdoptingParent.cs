namespace Gedcom.Vector.Model;

/// <summary>Which parent adopted, the payload of <c>ADOP.FAMC.ADOP</c> (7.0 <c>enumset-adop</c>, 5.5.1 <c>ADOPTED_BY_WHICH_PARENT</c>).</summary>
public enum AdoptingParent
{
    /// <summary>Tag <c>HUSB</c>: the husband adopted.</summary>
    Husband,

    /// <summary>Tag <c>WIFE</c>: the wife adopted.</summary>
    Wife,

    /// <summary>Tag <c>BOTH</c>: both adopted.</summary>
    Both,
}
