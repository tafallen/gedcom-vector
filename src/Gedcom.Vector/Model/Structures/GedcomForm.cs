namespace Gedcom.Vector.Model;

/// <summary>
/// The GEDCOM form (5.5.1 <c>HEAD.GEDC.FORM</c>, <c>g551-GEDC-FORM</c>). The 5.5.1 table gives it no substructures, so a
/// <c>VERS</c> written under it by 5.5.5 exporters is one of its <see cref="GedcomElement.Extensions"/>.
/// </summary>
public sealed class GedcomForm : GedcomElement
{
    /// <summary>Gets or sets the form's name (the <c>FORM</c> payload), such as <c>LINEAGE-LINKED</c>.</summary>
    public string? Name { get; set; }
}
