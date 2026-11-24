namespace Gedcom.Vector.Model;

/// <summary>The GEDCOM format a file declares (<c>HEAD.GEDC</c>, 7.0 <c>GEDC</c>, 5.5.1 <c>GEDC</c>).</summary>
public sealed class GedcomFormat : GedcomElement
{
    /// <summary>Gets or sets the version as written (<c>VERS</c>, 7.0 <c>GEDC-VERS</c>), such as <c>7.0</c> or <c>5.5.1</c>.</summary>
    public string? Version { get; set; }

    /// <summary>Gets or sets the 5.5.1 form (<c>FORM</c>, <c>g551-GEDC-FORM</c>), or null when absent (7.0 has none).</summary>
    public GedcomForm? Form { get; set; }
}
