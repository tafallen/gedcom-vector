namespace Gedcom.Vector.Model;

/// <summary>The form of a GEDCOM date value (7.0 <c>DateValue</c>, 5.5.1 <c>DATE_VALUE</c>).</summary>
public enum GedcomDateKind
{
    /// <summary>
    /// A <c>DATE</c> with no payload and no <c>PHRASE</c>, read from a file of either version. It is valid in 7.0 only.
    /// </summary>
    Empty,

    /// <summary>A single date with no qualifier (7.0 <c>date</c>, 5.5.1 <c>DATE</c>).</summary>
    Exact,

    /// <summary>Approximated: <c>ABT date</c>.</summary>
    About,

    /// <summary>Calculated from other values: <c>CAL date</c>.</summary>
    Calculated,

    /// <summary>Estimated from an algorithm: <c>EST date</c>.</summary>
    Estimated,

    /// <summary>Before the date: <c>BEF date</c>.</summary>
    Before,

    /// <summary>After the date: <c>AFT date</c>.</summary>
    After,

    /// <summary>Some time between two dates: <c>BET date AND date</c>.</summary>
    Between,

    /// <summary>A period starting at the date: <c>FROM date</c>.</summary>
    From,

    /// <summary>A period ending at the date: <c>TO date</c>.</summary>
    To,

    /// <summary>A period from one date to another: <c>FROM date TO date</c>.</summary>
    FromTo,

    /// <summary>A 5.5.1 date interpreted from a phrase: <c>INT date (phrase)</c>.</summary>
    Interpreted,

    /// <summary>
    /// Only a phrase: the 5.5.1 <c>(phrase)</c> form, or an empty 7.0 payload with a <c>PHRASE</c> substructure.
    /// </summary>
    PhraseOnly,

    /// <summary>Text that does not match the date grammar, or names a day that does not exist in its calendar.</summary>
    Unparsed,
}
