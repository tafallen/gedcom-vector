namespace Gedcom.Vector.Model;

/// <summary>The date a record was last changed, the <c>CHAN</c> structure (7.0 <c>CHAN</c>, 5.5.1 <c>CHANGE_DATE</c>).</summary>
public sealed class ChangeDate : GedcomElement
{
    /// <summary>Gets or sets the date of the change (<c>DATE</c>, 7.0 <c>DATE-exact</c>), with its <c>TIME</c>.</summary>
    public GedcomDate? Date { get; set; }
}
