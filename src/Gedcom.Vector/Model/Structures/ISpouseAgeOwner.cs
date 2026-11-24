namespace Gedcom.Vector.Model;

/// <summary>An event or attribute of a family, which holds the spouses' ages (<c>HUSB.AGE</c>, <c>WIFE.AGE</c>). Internal, for the mapper.</summary>
internal interface ISpouseAgeOwner
{
    /// <summary>Gets or sets the husband's age at the event (<c>HUSB.AGE</c>).</summary>
    GedcomAge? HusbandAge { get; set; }

    /// <summary>Gets or sets the wife's age at the event (<c>WIFE.AGE</c>).</summary>
    GedcomAge? WifeAge { get; set; }
}
