namespace Gedcom.Vector.Model;

/// <summary>The tag of a family event structure (7.0 <c>FAMILY_EVENT_STRUCTURE</c>).</summary>
public enum FamilyEventKind
{
    /// <summary>Tag <c>ANUL</c>: annulment.</summary>
    Annulment,

    /// <summary>Tag <c>CENS</c>: census.</summary>
    Census,

    /// <summary>Tag <c>DIV</c>: divorce.</summary>
    Divorce,

    /// <summary>Tag <c>DIVF</c>: divorce filed.</summary>
    DivorceFiled,

    /// <summary>Tag <c>ENGA</c>: engagement.</summary>
    Engagement,

    /// <summary>Tag <c>MARB</c>: marriage banns.</summary>
    MarriageBanns,

    /// <summary>Tag <c>MARC</c>: marriage contract.</summary>
    MarriageContract,

    /// <summary>Tag <c>MARL</c>: marriage license.</summary>
    MarriageLicense,

    /// <summary>Tag <c>MARR</c>: marriage.</summary>
    Marriage,

    /// <summary>Tag <c>MARS</c>: marriage settlement.</summary>
    MarriageSettlement,

    /// <summary>Tag <c>EVEN</c>: a generic event, typed by its <c>TYPE</c>.</summary>
    Event,
}
