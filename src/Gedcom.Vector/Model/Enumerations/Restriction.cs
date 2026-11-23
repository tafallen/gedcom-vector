namespace Gedcom.Vector.Model;

/// <summary>The access restrictions of a <c>RESN</c> payload (7.0 <c>enumset-resn</c>). Combined as flags when the payload lists several.</summary>
[Flags]
public enum Restriction
{
    /// <summary>No restriction recognised.</summary>
    None = 0,

    /// <summary>Tag <c>CONFIDENTIAL</c>: not to be shared outside the owner's trusted circle.</summary>
    Confidential = 1,

    /// <summary>Tag <c>LOCKED</c>: the structure must not be edited.</summary>
    Locked = 2,

    /// <summary>Tag <c>PRIVACY</c>: the structure should not be shown to the public, usually for living people.</summary>
    Privacy = 4,
}
