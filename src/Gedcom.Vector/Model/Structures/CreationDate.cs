namespace Gedcom.Vector.Model;

/// <summary>The date a record was created, the 7.0 <c>CREA</c> structure (<c>CREA</c>); GEDCOM 5.5.1 has none.</summary>
public sealed class CreationDate : GedcomElement
{
    /// <summary>
    /// Gets or sets the date of creation (<c>DATE</c>, 7.0 <c>DATE-exact</c>), with its <c>TIME</c>. A <c>DATE</c>
    /// line with no payload is read as <see cref="GedcomDate.Raw"/> <c>""</c>, written back as the tag alone.
    /// </summary>
    public GedcomDate? Date { get; set; }
}
