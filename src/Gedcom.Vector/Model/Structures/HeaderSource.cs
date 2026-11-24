namespace Gedcom.Vector.Model;

/// <summary>The system that wrote the file (<c>HEAD.SOUR</c>, 7.0 <c>HEAD-SOUR</c>, 5.5.1 <c>APPROVED_SYSTEM_ID</c>).</summary>
public sealed class HeaderSource : GedcomElement
{
    /// <summary>Gets or sets the system's identifier (the <c>SOUR</c> payload).</summary>
    public string? Id { get; set; }

    /// <summary>Gets or sets the system's version (<c>VERS</c>, 7.0 <c>VERS</c>).</summary>
    public string? Version { get; set; }

    /// <summary>Gets or sets the system's name (<c>NAME</c>, 7.0 <c>NAME</c>).</summary>
    public string? Name { get; set; }

    /// <summary>Gets or sets the corporation that makes the system (<c>CORP</c>, 7.0 <c>CORP</c>), or null when absent.</summary>
    public Corporation? Corporation { get; set; }

    /// <summary>Gets or sets the data the system was given (<c>DATA</c>, 7.0 <c>HEAD-SOUR-DATA</c>), or null when absent.</summary>
    public HeaderSourceData? Data { get; set; }
}
