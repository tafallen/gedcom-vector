namespace Gedcom.Vector.Model;

/// <summary>A pointer to an individual, the <c>ALIA</c> substructure (7.0 <c>ALIA</c>, 5.5.1 <c>ALIA</c>): another record for the same person.</summary>
public sealed class IndividualReference : GedcomElement
{
    /// <summary>Gets or sets the individual record, verbatim including the <c>@</c> delimiters (the <c>ALIA</c> payload; <c>@VOID@</c> allowed).</summary>
    public string? Xref { get; set; }

    /// <summary>Gets or sets the free-text description of the individual when no record is available (7.0 <c>ALIA.PHRASE</c>).</summary>
    public string? Phrase { get; set; }
}
