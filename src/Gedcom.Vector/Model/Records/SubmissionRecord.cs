namespace Gedcom.Vector.Model;

/// <summary>A submission, the 5.5.1 <c>SUBN</c> record (<c>g551-record-SUBN</c>, <c>SUBMISSION_RECORD</c>); GEDCOM 7.0 has no submission record.</summary>
public sealed class SubmissionRecord : GedcomRecord
{
    /// <summary>Gets or sets the submitter, verbatim including the <c>@</c> delimiters (<c>SUBM</c>; <c>@VOID@</c> allowed).</summary>
    public string? SubmitterXref { get; set; }

    /// <summary>Gets or sets the name of the family file (<c>FAMF</c>, <c>g551-FAMF</c>).</summary>
    public string? FamilyFileName { get; set; }

    /// <summary>Gets or sets the temple code (<c>TEMP</c>).</summary>
    public string? TempleCode { get; set; }

    /// <summary>Gets or sets the number of ancestor generations (<c>ANCE</c>, <c>g551-ANCE</c>).</summary>
    public int? AncestorGenerations { get; set; }

    /// <summary>Gets or sets the number of descendant generations (<c>DESC</c>, <c>g551-DESC</c>).</summary>
    public int? DescendantGenerations { get; set; }

    /// <summary>Gets or sets the ordinance process flag (<c>ORDI</c>, <c>g551-ORDI</c>), <c>yes</c> or <c>no</c>.</summary>
    public string? OrdinanceProcessFlag { get; set; }
}
