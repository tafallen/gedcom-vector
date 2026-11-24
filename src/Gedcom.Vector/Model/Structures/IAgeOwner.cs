namespace Gedcom.Vector.Model;

/// <summary>An event or attribute with an age (<c>AGE</c>): the individual events and attributes. Internal, for the mapper.</summary>
internal interface IAgeOwner
{
    /// <summary>Gets or sets the age of the individual at the event (<c>AGE</c>).</summary>
    GedcomAge? Age { get; set; }
}
