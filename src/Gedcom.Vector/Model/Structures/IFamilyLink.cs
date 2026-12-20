namespace Gedcom.Vector.Model;

/// <summary>A link from an individual to a family: <see cref="SpouseFamilyLink"/> or <see cref="ChildFamilyLink"/>.</summary>
internal interface IFamilyLink
{
    /// <summary>Gets the family record the link names.</summary>
    string? FamilyXref { get; }
}
