namespace Gedcom.Vector.Model;

/// <summary>The bound on a GEDCOM age duration (the <c>&lt;</c> or <c>&gt;</c> before it).</summary>
public enum AgeBound
{
    /// <summary>No bound: the age is as written.</summary>
    None,

    /// <summary>The age is less than the duration (<c>&lt;</c>).</summary>
    LessThan,

    /// <summary>The age is greater than the duration (<c>&gt;</c>).</summary>
    GreaterThan,
}
