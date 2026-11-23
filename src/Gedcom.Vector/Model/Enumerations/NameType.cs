namespace Gedcom.Vector.Model;

/// <summary>The kind of a personal name, the payload of <c>NAME.TYPE</c> (7.0 <c>enumset-name-type</c>).</summary>
public enum NameType
{
    /// <summary>Tag <c>AKA</c>: also known as.</summary>
    Aka,

    /// <summary>Tag <c>BIRTH</c>: name given at birth.</summary>
    Birth,

    /// <summary>Tag <c>IMMIGRANT</c>: name adopted on immigration.</summary>
    Immigrant,

    /// <summary>Tag <c>MAIDEN</c>: maiden name.</summary>
    Maiden,

    /// <summary>Tag <c>MARRIED</c>: married name.</summary>
    Married,

    /// <summary>Tag <c>PROFESSIONAL</c>: name used professionally.</summary>
    Professional,

    /// <summary>Tag <c>OTHER</c>: another kind of name.</summary>
    Other,
}
