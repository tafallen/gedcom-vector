namespace Gedcom.Vector.Model;

/// <summary>The status of an LDS ordinance, the payload of <c>STAT</c> under an ordinance (7.0 <c>enumset-ord-stat</c>, 5.5.1 <c>LDS_*_DATE_STATUS</c>).</summary>
public enum OrdinanceStatus
{
    /// <summary>Tag <c>BIC</c>: born in the covenant.</summary>
    Bic,

    /// <summary>Tag <c>CANCELED</c>: sealing cancelled (divorce).</summary>
    Canceled,

    /// <summary>Tag <c>CHILD</c>: died before eight years old.</summary>
    Child,

    /// <summary>Tag <c>CLEARED</c>: submission cleared (5.5.1).</summary>
    Cleared,

    /// <summary>Tag <c>COMPLETED</c>: completed, the date is the date of completion.</summary>
    Completed,

    /// <summary>Tag <c>DNS</c>: do not submit.</summary>
    Dns,

    /// <summary>Tag <c>DNS_CAN</c> (5.5.1 spelling <c>DNS/CAN</c>): do not submit, sealing cancelled.</summary>
    DnsCan,

    /// <summary>Tag <c>EXCLUDED</c>: excluded from submission.</summary>
    Excluded,

    /// <summary>Tag <c>INFANT</c>: died before one year old.</summary>
    Infant,

    /// <summary>Tag <c>PRE_1970</c> (5.5.1 spelling <c>PRE-1970</c>): ordinance was performed before 1970.</summary>
    Pre1970,

    /// <summary>Tag <c>QUALIFIED</c>: qualified for submission (5.5.1).</summary>
    Qualified,

    /// <summary>Tag <c>STILLBORN</c>: stillborn.</summary>
    Stillborn,

    /// <summary>Tag <c>SUBMITTED</c>: submitted for processing.</summary>
    Submitted,

    /// <summary>Tag <c>UNCLEARED</c>: not cleared for submission.</summary>
    Uncleared,
}
