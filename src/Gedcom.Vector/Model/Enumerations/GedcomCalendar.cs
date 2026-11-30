namespace Gedcom.Vector.Model;

/// <summary>A calendar a GEDCOM date can be written in (7.0 <c>enumset-calendar</c>, 5.5.1 <c>DATE_CALENDAR_ESCAPE</c>).</summary>
public enum GedcomCalendar
{
    /// <summary>Calendar <c>GREGORIAN</c> (5.5.1 escape <c>@#DGREGORIAN@</c>): the default calendar.</summary>
    Gregorian,

    /// <summary>Calendar <c>JULIAN</c> (5.5.1 escape <c>@#DJULIAN@</c>).</summary>
    Julian,

    /// <summary>Calendar <c>HEBREW</c> (5.5.1 escape <c>@#DHEBREW@</c>).</summary>
    Hebrew,

    /// <summary>Calendar <c>FRENCH_R</c> (5.5.1 escape <c>@#DFRENCH R@</c>): the French Republican calendar.</summary>
    FrenchRepublican,
}
