namespace Gedcom.Vector.Model;

/// <summary>The form of a GEDCOM age value (7.0 <c>Age</c>, 5.5.1 <c>AGE_AT_EVENT</c>).</summary>
public enum GedcomAgeKind
{
    /// <summary>An <c>AGE</c> with no payload (7.0 only).</summary>
    Empty,

    /// <summary>A length of time in years, months, weeks and days, optionally bounded: <c>&gt; 10y 3m</c>.</summary>
    Duration,

    /// <summary>The 5.5.1 keyword <c>CHILD</c>: less than 8 years old.</summary>
    Child,

    /// <summary>The 5.5.1 keyword <c>INFANT</c>: less than 1 year old.</summary>
    Infant,

    /// <summary>The 5.5.1 keyword <c>STILLBORN</c>: died just prior to, at, or near birth.</summary>
    Stillborn,

    /// <summary>Text that does not match the age grammar.</summary>
    Unparsed,
}
